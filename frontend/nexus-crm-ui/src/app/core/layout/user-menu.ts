import { Component, inject } from '@angular/core';
import { MatMenuModule } from '@angular/material/menu';
import { RouterLink } from '@angular/router';
import { Avatar } from '../../shared/ui/bits';
import { Icon } from '../../shared/ui/icon';
import { SessionStore } from '../auth/session.store';
import { ThemeChoice, ThemeService } from '../services/theme.service';
import { ToastService } from '../services/toast.service';

@Component({
  selector: 'app-user-menu',
  imports: [MatMenuModule, RouterLink, Avatar, Icon],
  template: `
    <button type="button" class="trigger" [matMenuTriggerFor]="menu">
      <app-avatar [name]="session.name()" [size]="32" />
      <span class="visually-hidden">Account of {{ session.name() }}</span>
    </button>
    <mat-menu #menu="matMenu" xPosition="before">
      <div class="who">
        <strong>{{ session.name() }}</strong
        ><span>{{ session.user()?.email }}</span>
      </div>
      <a mat-menu-item routerLink="/profile"
        ><span class="option"><app-icon name="user" [size]="16" /> Your profile</span></a
      >
      <div class="themes" role="group" aria-label="Theme">
        @for (option of themes; track option.choice) {
          <button type="button" [attr.aria-pressed]="theme.choice() === option.choice" (click)="pick(option.choice, $event)">
            <app-icon [name]="option.icon" [size]="15" /> {{ option.label }}
          </button>
        }
      </div>
      <button mat-menu-item (click)="signOut()">
        <span class="option"><app-icon name="log-out" [size]="16" /> Sign out</span>
      </button>
    </mat-menu>
  `,
  styles: `
    .trigger {
      display: grid;
      padding: 0;
      border: 0;
      border-radius: 32%;
      background: none;
      cursor: pointer;
    }
    .who {
      display: grid;
      padding: 8px 16px 10px;
      border-bottom: 1px solid var(--line);
      font-size: 0.875rem;
    }
    .who span {
      color: var(--ink-2);
    }
    .option {
      display: flex;
      align-items: center;
      gap: 10px;
      font-size: 0.875rem;
    }
    .themes {
      display: flex;
      margin: 6px 12px;
      padding: 3px;
      border-radius: 9px;
      background: var(--sunken);
    }
    .themes button {
      display: flex;
      flex: 1;
      align-items: center;
      justify-content: center;
      gap: 5px;
      padding: 5px 9px;
      border: 0;
      border-radius: 7px;
      background: none;
      color: var(--ink-2);
      font-size: 0.8125rem;
      cursor: pointer;
    }
    .themes button[aria-pressed='true'] {
      background: var(--sheet);
      color: var(--ink);
      font-weight: 550;
    }
  `,
})
export class UserMenu {
  protected readonly session = inject(SessionStore);
  protected readonly theme = inject(ThemeService);
  private readonly toast = inject(ToastService);
  protected readonly themes: { choice: ThemeChoice; label: string; icon: string }[] = [
    { choice: 'light', label: 'Light', icon: 'sun' },
    { choice: 'dark', label: 'Dark', icon: 'moon' },
    { choice: 'system', label: 'Auto', icon: 'monitor' },
  ];

  protected pick(choice: ThemeChoice, event: Event): void {
    event.stopPropagation();
    this.theme.choose(choice);
  }

  protected signOut(): void {
    this.session.logout().catch((error: unknown) => this.toast.failed(error));
  }
}
