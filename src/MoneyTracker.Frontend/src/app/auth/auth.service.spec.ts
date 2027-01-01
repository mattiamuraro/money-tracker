import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { vi } from 'vitest';
import { AuthService, decodeJwtPayload, isAnonymousAuthRequest } from './auth.service';
import { authInterceptor } from './auth.interceptor.fn';

const base64Url = (value: string): string =>
  btoa(value).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');

const buildJwt = (payload: Record<string, unknown>): string =>
  `${base64Url('{"alg":"HS256","typ":"JWT"}')}.${base64Url(JSON.stringify(payload))}.signature`;

const futureExp = () => Math.floor(Date.now() / 1000) + 3600;
const pastExp = () => Math.floor(Date.now() / 1000) - 60;

describe('decodeJwtPayload', () => {
  it('decodes base64url payloads containing "-" and "_" characters', () => {
    // '?>' and '?~' encode to base64 containing '/' and '+', i.e. '_' and '-' in base64url.
    const payload = { exp: 123, sub: '?>?~?>?~' };
    const token = buildJwt(payload);
    expect(token.split('.')[1]).toMatch(/[-_]/);

    expect(decodeJwtPayload(token)).toEqual(payload);
  });

  it('decodes UTF-8 payloads', () => {
    const json = JSON.stringify({ exp: 1, name: 'Mattìa €' });
    const utf8Binary = String.fromCharCode(...new TextEncoder().encode(json));
    const token = `x.${btoa(utf8Binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')}.y`;

    expect(decodeJwtPayload(token)).toEqual({ exp: 1, name: 'Mattìa €' });
  });

  it('returns null for malformed tokens', () => {
    expect(decodeJwtPayload('not-a-jwt')).toBeNull();
    expect(decodeJwtPayload('a.%%%.c')).toBeNull();
  });
});

describe('isAnonymousAuthRequest', () => {
  it('recognizes anonymous auth endpoints only', () => {
    expect(isAnonymousAuthRequest('/api/v1/auth/login')).toBe(true);
    expect(isAnonymousAuthRequest('/api/v1/auth/refresh')).toBe(true);
    expect(isAnonymousAuthRequest('/api/v1/auth/change-password')).toBe(false);
    expect(isAnonymousAuthRequest('/api/v1/payments')).toBe(false);
  });
});

describe('AuthService and authInterceptor', () => {
  let service: AuthService;
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let navigate: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    localStorage.clear();
    navigate = vi.fn().mockResolvedValue(true);

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: Router, useValue: { navigate } },
      ],
    });

    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('stores both access and refresh token on login', async () => {
    const loginPromise = service.login('user', 'pwd');
    httpMock
      .expectOne('/api/v1/auth/login')
      .flush({ token: 'access-1', refreshToken: 'refresh-1' });

    await expect(loginPromise).resolves.toEqual({ success: true });
    expect(service.getToken()).toBe('access-1');
    expect(service.getRefreshToken()).toBe('refresh-1');
  });

  it('considers the session alive with an expired access token but a refresh token', () => {
    localStorage.setItem('auth_token', buildJwt({ exp: pastExp() }));
    localStorage.setItem('auth_refresh_token', 'refresh-1');

    expect(service.hasValidAccessToken()).toBe(false);
    expect(service.isAuthenticated()).toBe(true);
  });

  it('maps registration errors returned by the API', async () => {
    const conflict = service.register('taken', 'pwd');
    httpMock.expectOne('/api/v1/auth/register').flush({}, { status: 409, statusText: 'Conflict' });
    await expect(conflict).resolves.toEqual({ success: false, reason: 'usernameTaken' });

    const forbidden = service.register('user', 'pwd');
    httpMock.expectOne('/api/v1/auth/register').flush({}, { status: 403, statusText: 'Forbidden' });
    await expect(forbidden).resolves.toEqual({ success: false, reason: 'registrationDisabled' });

    const invalid = service.register('user', 'x');
    httpMock
      .expectOne('/api/v1/auth/register')
      .flush({ errors: { Password: ['Too short.'] } }, { status: 400, statusText: 'Bad Request' });
    await expect(invalid).resolves.toMatchObject({ success: false, reason: 'invalidInput' });
    expect(navigate).not.toHaveBeenCalled();
  });

  it('refreshes the token once and retries concurrent requests after a 401', async () => {
    const expired = buildJwt({ exp: pastExp() });
    const fresh = buildJwt({ exp: futureExp(), n: 2 });
    localStorage.setItem('auth_token', expired);
    localStorage.setItem('auth_refresh_token', 'refresh-1');

    const first = firstValueFrom(http.get('/api/v1/payments'));
    const second = firstValueFrom(http.get('/api/v1/incomes'));

    httpMock.expectOne('/api/v1/payments').flush({}, { status: 401, statusText: 'Unauthorized' });
    httpMock.expectOne('/api/v1/incomes').flush({}, { status: 401, statusText: 'Unauthorized' });

    await vi
      .waitFor(() => httpMock.expectOne('/api/v1/auth/refresh'), { timeout: 1000 })
      .then((refresh) => {
        expect(refresh.request.body).toEqual({ refreshToken: 'refresh-1' });
        expect(refresh.request.headers.has('Authorization')).toBe(false);
        refresh.flush({ token: fresh, refreshToken: 'refresh-2' });
      });

    await vi.waitFor(() => {
      const retried = httpMock.match(
        (req) => req.url === '/api/v1/payments' || req.url === '/api/v1/incomes',
      );
      expect(retried.length).toBe(2);
      for (const req of retried) {
        expect(req.request.headers.get('Authorization')).toBe(`Bearer ${fresh}`);
        req.flush({ ok: true });
      }
    });

    await expect(first).resolves.toEqual({ ok: true });
    await expect(second).resolves.toEqual({ ok: true });
    expect(service.getRefreshToken()).toBe('refresh-2');
    httpMock.expectNone('/api/v1/auth/refresh');
  });

  it('logs out and revokes nothing when the refresh token is rejected', async () => {
    localStorage.setItem('auth_token', buildJwt({ exp: pastExp() }));
    localStorage.setItem('auth_refresh_token', 'refresh-1');

    const request = firstValueFrom(http.get('/api/v1/payments'));
    httpMock.expectOne('/api/v1/payments').flush({}, { status: 401, statusText: 'Unauthorized' });

    const refresh = await vi.waitFor(() => httpMock.expectOne('/api/v1/auth/refresh'), {
      timeout: 1000,
    });
    refresh.flush({}, { status: 401, statusText: 'Unauthorized' });

    await expect(request).rejects.toBeTruthy();
    expect(service.getToken()).toBeNull();
    expect(service.getRefreshToken()).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login']);
    httpMock.expectNone('/api/v1/auth/revoke');
  });

  it('keeps the session when the refresh fails for a transient error', async () => {
    localStorage.setItem('auth_token', buildJwt({ exp: pastExp() }));
    localStorage.setItem('auth_refresh_token', 'refresh-1');

    const request = firstValueFrom(http.get('/api/v1/payments'));
    httpMock.expectOne('/api/v1/payments').flush({}, { status: 401, statusText: 'Unauthorized' });

    const refresh = await vi.waitFor(() => httpMock.expectOne('/api/v1/auth/refresh'), {
      timeout: 1000,
    });
    refresh.flush({}, { status: 503, statusText: 'Service Unavailable' });

    await expect(request).rejects.toBeTruthy();
    expect(service.getRefreshToken()).toBe('refresh-1');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('does not log out when a retried request fails with a non-auth error', async () => {
    localStorage.setItem('auth_token', buildJwt({ exp: pastExp() }));
    localStorage.setItem('auth_refresh_token', 'refresh-1');

    const request = firstValueFrom(http.post('/api/v1/payments', {}));
    httpMock.expectOne('/api/v1/payments').flush({}, { status: 401, statusText: 'Unauthorized' });
    const refresh = await vi.waitFor(() => httpMock.expectOne('/api/v1/auth/refresh'), {
      timeout: 1000,
    });
    refresh.flush({ token: buildJwt({ exp: futureExp() }), refreshToken: 'refresh-2' });

    const retried = await vi.waitFor(() => httpMock.expectOne('/api/v1/payments'), {
      timeout: 1000,
    });
    retried.flush({}, { status: 400, statusText: 'Bad Request' });

    await expect(request).rejects.toBeTruthy();
    expect(navigate).not.toHaveBeenCalled();
    expect(service.getRefreshToken()).toBe('refresh-2');
  });

  it('does not try to refresh on a failed login', async () => {
    localStorage.setItem('auth_refresh_token', 'refresh-1');

    const loginPromise = service.login('user', 'wrong');
    httpMock.expectOne('/api/v1/auth/login').flush({}, { status: 401, statusText: 'Unauthorized' });

    await expect(loginPromise).resolves.toEqual({ success: false, reason: 'invalidCredentials' });
    httpMock.expectNone('/api/v1/auth/refresh');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('revokes the refresh token server-side on logout', () => {
    localStorage.setItem('auth_token', 'access-1');
    localStorage.setItem('auth_refresh_token', 'refresh-1');

    service.logout();

    const revoke = httpMock.expectOne('/api/v1/auth/revoke');
    expect(revoke.request.body).toEqual({ refreshToken: 'refresh-1' });
    revoke.flush({});
    expect(service.getToken()).toBeNull();
    expect(service.getRefreshToken()).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });

  describe('remember me', () => {
    const signedInWithoutRememberMe = () => {
      localStorage.setItem('auth_token', 'access-1');
      localStorage.setItem('auth_refresh_token', 'refresh-1');
      localStorage.setItem('auth_persistent', '0');
    };

    beforeEach(() => sessionStorage.clear());
    afterEach(() => sessionStorage.clear());

    it('marks a session opened without "Remember me" as ending with the browser', async () => {
      const loginPromise = service.login('user', 'pwd', false);
      const request = httpMock.expectOne('/api/v1/auth/login');
      // The server gives a not remembered session a short sliding expiry.
      expect(request.request.body).toEqual({
        username: 'user',
        password: 'pwd',
        rememberMe: false,
      });
      request.flush({ token: 'access-1', refreshToken: 'refresh-1' });
      await loginPromise;

      // Tokens stay in localStorage: the cross-tab refresh lock relies on a single shared copy.
      expect(localStorage.getItem('auth_refresh_token')).toBe('refresh-1');
      expect(service.isPersistent()).toBe(false);
      expect(sessionStorage.getItem('auth_session_alive')).toBe('1');
    });

    it('keeps a remembered session across browser restarts', async () => {
      const loginPromise = service.login('user', 'pwd', true);
      const request = httpMock.expectOne('/api/v1/auth/login');
      expect(request.request.body).toEqual({ username: 'user', password: 'pwd', rememberMe: true });
      request.flush({ token: 'access-1', refreshToken: 'refresh-1' });
      await loginPromise;
      sessionStorage.clear(); // browser closed and reopened

      await service.restoreSession();

      expect(service.isPersistent()).toBe(true);
      expect(service.getRefreshToken()).toBe('refresh-1');
    });

    it('ends a not remembered session after a browser restart and revokes it', async () => {
      signedInWithoutRememberMe();

      await service.restoreSession();

      const revoke = httpMock.expectOne('/api/v1/auth/revoke');
      expect(revoke.request.body).toEqual({ refreshToken: 'refresh-1' });
      revoke.flush({});
      expect(service.isAuthenticated()).toBe(false);
      expect(localStorage.getItem('auth_persistent')).toBeNull();
      expect(navigate).not.toHaveBeenCalled();
    });

    it('keeps a not remembered session on reload (the tab marker survives)', async () => {
      signedInWithoutRememberMe();
      sessionStorage.setItem('auth_session_alive', '1');

      await service.restoreSession();

      expect(service.getRefreshToken()).toBe('refresh-1');
    });

    it('keeps a not remembered session in a new tab while another tab is open', async () => {
      signedInWithoutRememberMe();
      const otherTab = new BroadcastChannel('money-tracker-auth-session');
      otherTab.onmessage = (event: MessageEvent) => {
        if (event.data === 'ping') otherTab.postMessage('pong');
      };

      try {
        await service.restoreSession();
      } finally {
        otherTab.close();
      }

      expect(service.getRefreshToken()).toBe('refresh-1');
      expect(sessionStorage.getItem('auth_session_alive')).toBe('1');
    });
  });
});
