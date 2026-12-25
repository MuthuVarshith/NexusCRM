import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import type { Permission } from '../api/models';
import { SessionStore } from './session.store';

/** For screens that need a signed-in user with an organization. */
export const memberGuard: CanActivateFn = (_route, state) => {
  const session = inject(SessionStore);
  const router = inject(Router);
  if (!session.user()) {
    return router.createUrlTree(['/login'], { queryParams: state.url === '/' ? {} : { returnUrl: state.url } });
  }
  return session.organization() ? true : router.createUrlTree(['/onboarding']);
};

export const signedInGuard: CanActivateFn = () =>
  inject(SessionStore).user() ? true : inject(Router).createUrlTree(['/login']);

/** Keeps signed-in users away from the sign-in and registration screens. */
export const guestGuard: CanActivateFn = () =>
  inject(SessionStore).user() ? inject(Router).createUrlTree(['/']) : true;

export const permissionGuard =
  (...any: Permission[]): CanActivateFn =>
  () =>
    inject(SessionStore).can(...any) ? true : inject(Router).createUrlTree(['/no-access']);
