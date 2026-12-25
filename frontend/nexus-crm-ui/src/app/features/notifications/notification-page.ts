import { Component, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { NotificationsApi } from '../../core/api/engagement.api';
import type { Notification } from '../../core/api/models';
import { NotificationStore } from '../../core/services/notification.store';
import { ToastService } from '../../core/services/toast.service';
import { recordLink } from '../../shared/pipes/labels';
import { NotificationList } from '../../shared/records/notification-list';
import { EmptyState, PageHeader } from '../../shared/ui/bits';
import { Icon } from '../../shared/ui/icon';
import { Pager } from '../../shared/ui/pager';
import { injectQueryList } from '../../shared/ui/query-list';
import { ResourceView } from '../../shared/ui/resource-view';

@Component({
  imports: [EmptyState, Icon, NotificationList, PageHeader, Pager, ResourceView],
  template: `
    <app-page-header title="Notifications" [subtitle]="store.unread() ? store.unread() + ' unread' : 'All read'">
      <button
        type="button"
        class="btn"
        [attr.aria-pressed]="list.text('unreadOnly') === 'true'"
        (click)="list.patch({ unreadOnly: list.text('unreadOnly') === 'true' ? null : 'true' })"
      >
        {{ list.text('unreadOnly') === 'true' ? 'Show all' : 'Show unread only' }}
      </button>
      <button type="button" class="btn" [disabled]="!store.unread()" (click)="readAll()">
        <app-icon name="check-check" [size]="16" /> Mark all as read
      </button>
    </app-page-header>
    <app-resource [of]="list.resource">
      @if (list.items().length) {
        <app-notification-list [items]="list.items()" (opened)="open($event)" />
      } @else {
        <app-empty icon="bell" title="You are up to date" text="Assignments, reminders and automation messages appear here." />
      }
    </app-resource>
    @if (list.page(); as page) {
      <app-pager [of]="page" (page)="list.patch({ page: $event })" />
    }
  `,
  styles: `
    app-notification-list {
      display: block;
      max-width: 820px;
      padding: 0 14px 20px;
    }
  `,
})
export class NotificationPage {
  protected readonly store = inject(NotificationStore);
  private readonly api = inject(NotificationsApi);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  protected readonly list = injectQueryList((query) => this.api.list(query));

  constructor() {
    this.store.arrived$.pipe(takeUntilDestroyed()).subscribe(() => this.list.reload());
  }

  protected async open(notification: Notification): Promise<void> {
    if (!notification.readAt) await this.store.markRead(notification.id).catch((error: unknown) => this.toast.failed(error));
    if (notification.recordType && notification.recordId) {
      await this.router.navigate(recordLink(notification.recordType, notification.recordId));
    } else {
      this.list.reload();
    }
  }

  protected async readAll(): Promise<void> {
    await this.store.markAllRead().catch((error: unknown) => this.toast.failed(error));
    this.list.reload();
  }
}
