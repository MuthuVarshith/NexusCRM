import { inject, provideAppInitializer } from '@angular/core';
import { of } from 'rxjs';
import { AuthApi } from '../app/core/api/auth.api';
import type { CurrentUser, Permission } from '../app/core/api/models';
import { SessionStore } from '../app/core/auth/session.store';

/** Signs in a user with the given permissions, or nobody when `user` is null. */
export function provideSession(permissions: Permission[] = [], user: Partial<CurrentUser> | null = {}) {
  const signedIn =
    user &&
    ({
      id: 'user-1',
      firstName: 'Maya',
      lastName: 'Okafor',
      email: 'maya@example.com',
      currency: 'USD',
      organization: { id: 'org-1', name: 'Larkspur' },
      permissions,
      ...user,
    } as CurrentUser);
  return [
    { provide: AuthApi, useValue: { session: () => of({ user: signedIn }) } },
    provideAppInitializer(() => inject(SessionStore).refresh()),
  ];
}
