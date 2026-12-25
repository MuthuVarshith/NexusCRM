import { Component, inject, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatMenuModule, MatMenuTrigger } from '@angular/material/menu';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
import { NotificationList } from '../../shared/records/notification-list';
import { recordLink } from '../../shared/pipes/labels';
import { EmptyState } from '../../shared/ui/bits';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { NotificationsApi } from '../api/engagement.api';
import type { Notification } from '../api/models';
import { NotificationStore } from '../services/notification.store';
import { load } from '../../shared/ui/load';

@Component({
  selector: 'app-notification-menu',
  imports: [MatMenuModule, RouterLink, NotificationList, EmptyState, Icon, ResourceView],
  template: `
    <button
      type="button"
      class="btn quiet icon"
      [matMenuTriggerFor]="menu"
      (menuOpened)="recent.reload()"
      [attr.aria-label]="store.unread() ? 'Notifications, ' + store.unread() + ' unread' : 'Notifications'"
    >
      <app-icon name="bell" [size]="19" />
      @if (store.unread()) {
        <span class="count">{{ store.unread() > 99 ? '99+' : store.unread() }}</span>
      }
    </button>
    <mat-menu #menu="matMenu" xPosition="before" class="notification-panel">
      <!-- Not a control: keeps clicks inside from closing the menu. -->
      <!-- eslint-disable-next-line @angular-eslint/template/click-events-have-key-events, @angular-eslint/template/interactive-supports-focus -->
      <header (click)="$event.stopPropagation()">
        <h2>Notifications</h2>
        @if (store.unread()) {
          <button type="button" class="btn quiet small" (click)="readAll()">Mark all as read</button>
        }
      </header>
      <app-resource [of]="recent" [rows]="4">
        @if (recent.value()?.items?.length) {
          <app-notification-list [items]="recent.value()!.items" (opened)="open($event)" />
        } @else {
          <app-empty
            class="compact"
            icon="bell"
            title="You are up to date"
            text="Assignments, reminders and automation messages appear here."
          />
        }
      </app-resource>
      <footer><a routerLink="/notifications" (click)="trigger().closeMenu()">See all notifications</a></footer>
    </mat-menu>
  `,
  styles: `
    :host > button {
      position: relative;
    }
    .count {
      position: absolute;
      top: 1px;
      right: 0;
      min-width: 17px;
      padding: 0 4px;
      border-radius: 9px;
      background: var(--signal);
      color: #2a1b00;
      font-size: 0.6875rem;
      font-weight: 650;
      line-height: 17px;
    }
    header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: 6px 14px;
    }
    footer {
      padding: 10px 14px 6px;
      border-top: 1px solid var(--line);
      font-size: 0.875rem;
    }
  `,
})
export class NotificationMenu {
  protected readonly store = inject(NotificationStore);
  private readonly api = inject(NotificationsApi);
  private readonly router = inject(Router);
  protected readonly trigger = viewChild.required(MatMenuTrigger);
  protected readonly recent = load({ stream: () => this.api.list({ pageSize: 8 }) });

  constructor() {
    const bar = inject(MatSnackBar);
    this.store.arrived$.pipe(takeUntilDestroyed()).subscribe((notification) => {
      const link = notification.recordId !== null && notification.recordType !== null;
      const shown = bar.open(notification.title, link ? 'Open' : undefined, { duration: 6000 });
      if (link) shown.onAction().subscribe(() => void this.open(notification));
    });
  }

  protected async open(notification: Notification): Promise<void> {
    this.trigger().closeMenu();
    if (!notification.readAt) await this.store.markRead(notification.id).catch(() => undefined);
    if (notification.recordType && notification.recordId) {
      await this.router.navigate(recordLink(notification.recordType, notification.recordId));
    }
  }

  protected async readAll(): Promise<void> {
    await this.store.markAllRead();
    this.recent.reload();
  }
}
