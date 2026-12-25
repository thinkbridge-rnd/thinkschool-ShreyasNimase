import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, of, switchMap, throwError } from 'rxjs';

import { Auth } from '../auth/auth';

function withToken(req: HttpRequest<unknown>, token: string): HttpRequest<unknown> {
  // Static Web Apps replaces Authorization, so the Function reads X-User-Token; local dev uses Authorization.
  return req.clone({
    setHeaders: { Authorization: `Bearer ${token}`, 'X-User-Token': token },
  });
}

// Only our own /api/ calls get the token, never another origin.
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(Auth);
  const token = auth.token();
  if (token === '' || !req.url.startsWith('/api/') || req.url.startsWith('/api/auth/')) {
    return next(req);
  }

  return next(withToken(req, token)).pipe(
    catchError((error: unknown) => {
      const current = auth.token();
      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || current === '') {
        return throwError(() => error);
      }
      const fresh =
        current !== token
          ? of(current)
          : auth.refresh().pipe(catchError(() => throwError(() => error)));
      return fresh.pipe(switchMap((newToken) => next(withToken(req, newToken))));
    }),
  );
};
