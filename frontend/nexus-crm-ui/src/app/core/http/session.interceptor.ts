import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { SessionStore } from '../auth/session.store';

/** Reacts to a session that ended or changed on the server while the page was open. */
export const sessionInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(SessionStore);
  const router = inject(Router);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || !session.user()) return throwError(() => error);
      if (error.status === 401 && !request.url.endsWith('/auth/password')) {
        session.clear();
        void router.navigate(['/login'], { queryParams: { returnUrl: router.url, expired: true } });
      }
      if (error.status === 403) {
        // Permissions may have changed since the page loaded; the menus should follow.
        return from(session.refresh()).pipe(switchMap(() => throwError(() => error)));
      }
      return throwError(() => error);
    }),
  );
};
