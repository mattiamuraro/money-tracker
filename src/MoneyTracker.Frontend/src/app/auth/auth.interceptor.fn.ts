import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService, isAnonymousAuthRequest, isSessionRejected } from './auth.service';

const withBearer = (req: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> =>
  token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);

  // Anonymous auth endpoints: no bearer, and a 401 there (e.g. wrong password, revoked refresh token)
  // must not trigger a refresh loop or a forced logout.
  if (isAnonymousAuthRequest(req.url)) {
    return next(req);
  }

  const tokenUsed = authService.getToken();

  return next(withBearer(req, tokenUsed)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }

      // Another request (or tab) already obtained a fresh token: just retry with it.
      const currentToken = authService.getToken();
      if (currentToken && currentToken !== tokenUsed && authService.hasValidAccessToken()) {
        return next(withBearer(req, currentToken));
      }

      if (!authService.getRefreshToken()) {
        authService.logout();
        return throwError(() => error);
      }

      return authService.refreshAccessToken().pipe(
        catchError((refreshError: unknown) => {
          // Refresh rejected by the server: the session is over.
          // Transient failures (offline, 5xx) keep the session so the user can simply retry.
          if (isSessionRejected(refreshError) || !authService.getRefreshToken()) {
            authService.logout();
          }
          return throwError(() => refreshError);
        }),
        switchMap((newToken) =>
          next(withBearer(req, newToken)).pipe(
            catchError((retryError: unknown) => {
              // Still unauthorized with a brand-new token: give up. Other errors belong to the caller.
              if (retryError instanceof HttpErrorResponse && retryError.status === 401) {
                authService.logout();
              }
              return throwError(() => retryError);
            }),
          ),
        ),
      );
    }),
  );
};
