import { Component, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AuthApi } from '../../core/api/auth.api';
import type { Session } from '../../core/api/models';
import { ToastService } from '../../core/services/toast.service';
import { AgoPipe } from '../../shared/pipes/format.pipes';
import { Badge } from '../../shared/ui/bits';
import { ResourceView } from '../../shared/ui/resource-view';
import { load } from '../../shared/ui/load';

/** "Chrome on Windows" from a user agent, which is as much as people can use to recognize a device. */
export function deviceName(userAgent: string | null): string {
  if (!userAgent) return 'Unknown device';
  const browser = [
    ['Edg/', 'Edge'],
    ['OPR/', 'Opera'],
    ['Firefox/', 'Firefox'],
    ['Chrome/', 'Chrome'],
    ['Safari/', 'Safari'],
  ].find(([key]) => userAgent.includes(key));
  const system = [
    ['iPhone', 'iPhone'],
    ['iPad', 'iPad'],
    ['Android', 'Android'],
    ['Windows', 'Windows'],
    ['Mac OS', 'Mac'],
    ['Linux', 'Linux'],
  ].find(([key]) => userAgent.includes(key));
  return [browser?.[1] ?? 'Browser', system?.[1]].filter(Boolean).join(' on ');
}

@Component({
  selector: 'app-session-list',
  imports: [AgoPipe, Badge, ResourceView],
  template: `
    <app-resource [of]="sessions" [rows]="2">
      <ul>
        @for (session of sessions.value(); track session.id) {
          <li>
            <span
              >{{ name(session.userAgent) }}<small>{{ session.ipAddress }}, active {{ session.lastSeenAt | ago }}</small></span
            >
            @if (session.isCurrent) {
              <app-badge tone="brand">This device</app-badge>
            } @else {
              <button type="button" class="btn small" (click)="revoke(session)">Sign out</button>
            }
          </li>
        }
      </ul>
    </app-resource>
  `,
  styles: `
    li {
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: 8px 0;
    }
    small {
      display: block;
      color: var(--ink-3);
      font-size: 0.8125rem;
    }
  `,
})
export class SessionList {
  private readonly api = inject(AuthApi);
  private readonly toast = inject(ToastService);
  protected readonly name = deviceName;
  protected readonly sessions = load({ stream: () => this.api.sessions() });

  protected async revoke(session: Session): Promise<void> {
    try {
      await firstValueFrom(this.api.revokeSession(session.id));
      this.toast.done('That device is signed out.');
    } catch (error) {
      this.toast.failed(error);
    }
    this.sessions.reload();
  }
}
