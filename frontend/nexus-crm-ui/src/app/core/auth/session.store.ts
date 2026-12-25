import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthApi } from '../api/auth.api';
import type { CurrentUser, Permission } from '../api/models';

/** Who is signed in, in which organization, and what they may do there. The API enforces all of it again. */
@Injectable({ providedIn: 'root' })
export class SessionStore {
  private readonly api = inject(AuthApi);
  private readonly current = signal<CurrentUser | null>(null);

  readonly user = this.current.asReadonly();
  readonly organization = computed(() => this.current()?.organization ?? null);
  readonly currency = computed(() => this.current()?.currency ?? 'USD');
  readonly name = computed(() => {
    const user = this.current();
    return user ? `${user.firstName} ${user.lastName}` : '';
  });
  private readonly permissions = computed(() => new Set(this.current()?.permissions ?? []));

  async refresh(): Promise<void> {
    this.current.set((await firstValueFrom(this.api.session())).user);
  }

  /** True when the user has at least one of the permissions. */
  can(...any: Permission[]): boolean {
    return any.some((permission) => this.permissions().has(permission));
  }

  clear(): void {
    this.current.set(null);
  }

  async logout(): Promise<void> {
    await firstValueFrom(this.api.logout());
    this.startOver('/login');
  }

  async switchOrganization(id: string): Promise<void> {
    await firstValueFrom(this.api.switchOrganization(id));
    this.startOver('/');
  }

  /** Loads the page again so that nothing of the previous organization or user stays in memory. */
  startOver(url: string): void {
    location.assign(url);
  }
}
