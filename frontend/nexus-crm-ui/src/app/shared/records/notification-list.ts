import { Component, input, output } from '@angular/core';
import type { Notification, NotificationType } from '../../core/api/models';
import { AgoPipe } from '../pipes/format.pipes';
import { Icon } from '../ui/icon';

const ICONS: Record<NotificationType, string> = {
  LeadAssigned: 'target',
  DealAssigned: 'handshake',
  DealUpdated: 'handshake',
  DealWon: 'trophy',
  TaskAssigned: 'square-check',
  TaskReminder: 'calendar-clock',
  TaskOverdue: 'circle-alert',
  Workflow: 'workflow',
  MemberJoined: 'user-plus',
};

@Component({
  selector: 'app-notification-list',
  imports: [AgoPipe, Icon],
  template: `
    <ul>
      @for (item of items(); track item.id) {
        <li>
          <button type="button" [class.unread]="!item.readAt" (click)="opened.emit(item)">
            <app-icon [name]="icons[item.type]" [size]="17" />
            <span class="text">
              <span class="title">{{ item.title }}</span>
              @if (item.body) {
                <span class="body">{{ item.body }}</span>
              }
              <time [attr.datetime]="item.createdAt">{{ item.createdAt | ago }}</time>
            </span>
            @if (!item.readAt) {
              <span class="dot"><span class="visually-hidden">Unread</span></span>
            }
          </button>
        </li>
      }
    </ul>
  `,
  styles: `
    button {
      display: flex;
      gap: 12px;
      width: 100%;
      padding: 10px 14px;
      border: 0;
      background: none;
      font-size: 0.875rem;
      line-height: 1.4;
      text-align: left;
      cursor: pointer;
    }
    button:hover {
      background: var(--sunken);
    }
    app-icon {
      margin-top: 2px;
      color: var(--ink-3);
    }
    .unread app-icon {
      color: var(--brand);
    }
    .text {
      flex: 1;
      min-width: 0;
    }
    .title,
    .body,
    time {
      display: block;
    }
    .unread .title {
      font-weight: 600;
    }
    .body {
      color: var(--ink-2);
    }
    time {
      color: var(--ink-3);
      font-size: 0.8125rem;
    }
    .dot {
      flex: none;
      width: 8px;
      height: 8px;
      margin-top: 7px;
      border-radius: 50%;
      background: var(--signal);
    }
  `,
})
export class NotificationList {
  readonly items = input.required<Notification[]>();
  readonly opened = output<Notification>();
  protected readonly icons = ICONS;
}
