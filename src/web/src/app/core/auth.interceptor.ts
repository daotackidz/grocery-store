import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

const PUBLIC = [
  '/api/auth/login',
  '/api/auth/setup',
  '/api/auth/setup-status',
  '/api/auth/refresh',
  '/api/auth/forgot-password',
  '/api/auth/reset-password',
];

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api')) return next(req);
  const auth = inject(AuthService);
  const isPublic = PUBLIC.some((p) => req.url.startsWith(p));

  const withHeaders = (r: HttpRequest<unknown>, token: string | null) =>
    r.clone({ setHeaders: { 'X-Client': 'Web', ...(token && !isPublic ? { Authorization: `Bearer ${token}` } : {}) } });

  return next(withHeaders(req, auth.accessToken())).pipe(
    catchError((err: HttpErrorResponse) => {
      if (err.status === 403 && err.error?.code === 'PASSWORD_CHANGE_REQUIRED') auth.requirePasswordChange();
      if (err.status !== 401 || isPublic) return throwError(() => err);
      // Phiên bị vô hiệu (khóa, đổi mật khẩu, chuyển cửa hàng): refresh cũng vô ích
      if (err.error?.code === 'TOKEN_VERSION_MISMATCH' || !auth.refreshToken()) {
        auth.expire();
        return throwError(() => err);
      }
      return auth.refresh().pipe(
        switchMap((token) => next(withHeaders(req, token))),
        catchError((e) => {
          auth.expire();
          return throwError(() => e);
        }),
      );
    }),
  );
};
