import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, finalize, firstValueFrom, from, shareReplay, throwError } from 'rxjs';
import { Router } from '@angular/router';

interface AuthTokenResponse {
  token: string;
  refreshToken: string;
}

interface AuthConfig {
  allowRegistration: boolean;
}

export type LoginFailureReason = 'invalidCredentials' | 'rateLimited' | 'unreachable' | 'failed';
export type RegisterFailureReason =
  | 'usernameTaken'
  | 'registrationDisabled'
  | 'invalidInput'
  | 'rateLimited'
  | 'unreachable'
  | 'failed';

export type AuthResult<TReason extends string> =
  { success: true } | { success: false; reason: TReason; error?: unknown };

/** Endpoints that must never trigger a token refresh or a forced logout on 401. */
export const AUTH_API_BASE_URL = '/api/v1/auth';
const ANONYMOUS_AUTH_ENDPOINTS = ['login', 'register', 'refresh', 'revoke', 'config'].map(
  (endpoint) => `${AUTH_API_BASE_URL}/${endpoint}`,
);

export function isAnonymousAuthRequest(url: string): boolean {
  return ANONYMOUS_AUTH_ENDPOINTS.some((endpoint) => url.startsWith(endpoint));
}

/**
 * Decodes the payload of a JWT. JWT segments are base64url encoded (RFC 7515):
 * '-' and '_' must be mapped back and padding restored before calling atob.
 */
export function decodeJwtPayload(token: string): { exp?: number } | null {
  const segment = token.split('.')[1];
  if (!segment) return null;

  try {
    const base64 = segment.replace(/-/g, '+').replace(/_/g, '/');
    const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '=');
    const binary = atob(padded);
    const bytes = Uint8Array.from(binary, (char) => char.charCodeAt(0));
    return JSON.parse(new TextDecoder().decode(bytes)) as { exp?: number };
  } catch {
    return null;
  }
}

/** The server explicitly rejected the credentials/refresh token (as opposed to a transient failure). */
export function isSessionRejected(error: unknown): boolean {
  const status = (error as { status?: number } | null)?.status;
  return status === 400 || status === 401 || status === 403;
}

@Injectable({
  providedIn: 'root',
})
export class AuthService {
  private readonly tokenKey = 'auth_token';
  private readonly refreshTokenKey = 'auth_refresh_token';
  private readonly refreshLockName = 'money-tracker-auth-refresh';
  private readonly apiBaseUrl = AUTH_API_BASE_URL;

  /** Single in-flight refresh shared by all concurrent 401s of this tab. */
  private refreshInFlight$: Observable<string> | null = null;

  constructor(
    private readonly httpClient: HttpClient,
    private readonly router: Router,
  ) {}

  async login(username: string, password: string): Promise<AuthResult<LoginFailureReason>> {
    try {
      const response = await firstValueFrom(
        this.httpClient.post<AuthTokenResponse>(`${this.apiBaseUrl}/login`, { username, password }),
      );
      this.storeTokens(response);
      return { success: true };
    } catch (err: unknown) {
      const status = (err as { status?: number })?.status;
      if (status === 400 || status === 401) return { success: false, reason: 'invalidCredentials' };
      if (status === 429) return { success: false, reason: 'rateLimited' };
      if (status === 0) return { success: false, reason: 'unreachable' };
      return { success: false, reason: 'failed', error: err };
    }
  }

  async register(username: string, password: string): Promise<AuthResult<RegisterFailureReason>> {
    try {
      const response = await firstValueFrom(
        this.httpClient.post<AuthTokenResponse>(`${this.apiBaseUrl}/register`, {
          username,
          password,
        }),
      );
      this.storeTokens(response);
      return { success: true };
    } catch (err: unknown) {
      const status = (err as { status?: number })?.status;
      if (status === 409) return { success: false, reason: 'usernameTaken' };
      if (status === 403) return { success: false, reason: 'registrationDisabled' };
      // The validation details (e.g. password rules) are shown to the user when available.
      if (status === 400) return { success: false, reason: 'invalidInput', error: err };
      if (status === 429) return { success: false, reason: 'rateLimited' };
      if (status === 0) return { success: false, reason: 'unreachable' };
      return { success: false, reason: 'failed', error: err };
    }
  }

  async getConfig(): Promise<AuthConfig> {
    try {
      return await firstValueFrom(this.httpClient.get<AuthConfig>(`${this.apiBaseUrl}/config`));
    } catch {
      return { allowRegistration: false };
    }
  }

  logout(): void {
    const refreshToken = this.getRefreshToken();
    this.clearTokens();

    if (refreshToken) {
      // Best effort: revoke the session server-side; the local logout must not depend on it.
      this.httpClient
        .post(`${this.apiBaseUrl}/revoke`, { refreshToken })
        .subscribe({ error: () => undefined });
    }

    void this.router.navigate(['/login']);
  }

  getToken(): string | null {
    return localStorage.getItem(this.tokenKey);
  }

  getRefreshToken(): string | null {
    return localStorage.getItem(this.refreshTokenKey);
  }

  /** True when the access token exists and is not expired. */
  hasValidAccessToken(): boolean {
    const token = this.getToken();
    if (!token) return false;

    const payload = decodeJwtPayload(token);
    return typeof payload?.exp === 'number' && payload.exp * 1000 > Date.now();
  }

  /** True when the user has a usable session (valid access token, or a refresh token to obtain one). */
  isAuthenticated(): boolean {
    return this.hasValidAccessToken() || this.getRefreshToken() !== null;
  }

  /**
   * Exchanges the refresh token for a new token pair and returns the new access token.
   * Concurrent calls in the same tab share one request; across tabs the Web Locks API serializes
   * refreshes, because the server rotates refresh tokens and treats the reuse of a rotated one as theft.
   */
  refreshAccessToken(): Observable<string> {
    if (!this.getRefreshToken()) {
      return throwError(() => new Error('No refresh token available.'));
    }

    if (!this.refreshInFlight$) {
      const tokenBefore = this.getToken();
      this.refreshInFlight$ = from(
        this.withCrossTabLock(() => this.refreshUnderLock(tokenBefore)),
      ).pipe(
        finalize(() => (this.refreshInFlight$ = null)),
        shareReplay({ bufferSize: 1, refCount: false }),
      );
    }

    return this.refreshInFlight$;
  }

  private async refreshUnderLock(tokenBefore: string | null): Promise<string> {
    // Another tab may have refreshed while we were waiting for the lock.
    const currentToken = this.getToken();
    if (currentToken && currentToken !== tokenBefore && this.hasValidAccessToken()) {
      return currentToken;
    }

    const refreshToken = this.getRefreshToken();
    if (!refreshToken) {
      throw new Error('No refresh token available.');
    }

    try {
      const response = await firstValueFrom(
        this.httpClient.post<AuthTokenResponse>(`${this.apiBaseUrl}/refresh`, { refreshToken }),
      );
      this.storeTokens(response);
      return response.token;
    } catch (err: unknown) {
      // Only a rejection by the server invalidates the session; network/server errors are transient.
      if (isSessionRejected(err)) {
        this.clearTokens();
      }
      throw err;
    }
  }

  private withCrossTabLock<T>(callback: () => Promise<T>): Promise<T> {
    const locks = typeof navigator !== 'undefined' ? navigator.locks : undefined;
    return locks ? (locks.request(this.refreshLockName, callback) as Promise<T>) : callback();
  }

  private storeTokens(response: AuthTokenResponse): void {
    localStorage.setItem(this.tokenKey, response.token);
    if (response.refreshToken) {
      localStorage.setItem(this.refreshTokenKey, response.refreshToken);
    }
  }

  private clearTokens(): void {
    localStorage.removeItem(this.tokenKey);
    localStorage.removeItem(this.refreshTokenKey);
  }
}
