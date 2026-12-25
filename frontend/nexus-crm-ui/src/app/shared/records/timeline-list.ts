import { DatePipe } from '@angular/common';
import { Component, inject, input, output, signal } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ActivitiesApi } from '../../core/api/engagement.api';
import type { Activity, RecordLink } from '../../core/api/models';
import { ToastService } from '../../core/services/toast.service';
import { AgoPipe } from '../pipes/format.pipes';
import { HumanizePipe, recordLink } from '../pipes/labels';
import { ConfirmService } from '../ui/confirm';
import { Icon } from '../ui/icon';
import { ActivityDialog } from './activity-dialog';
import { linkIds, RecordRef } from './links';

const ICONS: Record<Activity['type'], string> = {
  Call: 'phone',
  Meeting: 'users',
  Email: 'mail',
  Interaction: 'activity',
  Note: 'sticky-note',
};

/** Calls, meetings, emails and notes, newest first. */
@Component({
  selector: 'app-timeline-list',
  imports: [DatePipe, MatMenuModule, RouterLink, AgoPipe, HumanizePipe, Icon],
  template: `
    <ol>
      @for (item of items(); track item.id) {
        <li>
          <span class="mark"><app-icon [name]="icons[item.type]" [size]="15" /></span>
          <div class="body">
            <p class="meta">
              <strong>{{ item.createdBy.name }}</strong> {{ verbs[item.type] }}
              <time [attr.datetime]="item.occurredAt" [title]="item.occurredAt | date: 'medium'">{{ item.occurredAt | ago }}</time>&ngsp;
              @if (item.durationMinutes) {
                <span>for {{ item.durationMinutes }} minutes</span>
              }
            </p>
            @if (item.subject) {
              <p class="subject">{{ item.subject }}</p>
            }
            @if (editing() === item.id) {
              <textarea #edit rows="3" aria-label="Note" [value]="item.details ?? ''"></textarea>
              <div class="edit">
                <button type="button" class="btn small primary" (click)="saveNote(item, edit.value)">Save note</button>
                <button type="button" class="btn small" (click)="editing.set(null)">Cancel</button>
              </div>
            } @else if (item.details) {
              <p class="details">{{ item.details }}</p>
            }
            @if (showLinks() && item.links.length) {
              <p class="links">
                @for (link of item.links; track link.id) {
                  <a [routerLink]="path(link)" [title]="link.type | humanize">{{ link.name }}</a>
                }
              </p>
            }
          </div>
          @if (item.canEdit) {
            <button
              type="button"
              class="btn quiet small icon"
              [matMenuTriggerFor]="menu"
              [attr.aria-label]="'Actions for ' + (item.subject ?? 'note')"
            >
              <app-icon name="ellipsis" [size]="16" />
            </button>
            <mat-menu #menu="matMenu">
              <button mat-menu-item (click)="edit(item)">Edit</button>
              <button mat-menu-item (click)="remove(item)">Delete</button>
            </mat-menu>
          }
        </li>
      }
    </ol>
  `,
  styles: `
    li {
      position: relative;
      display: flex;
      gap: 14px;
      padding-bottom: 22px;
    }
    li:not(:last-child)::before {
      content: '';
      position: absolute;
      top: 30px;
      bottom: 0;
      left: 14px;
      border-left: 1px solid var(--line);
    }
    .mark {
      display: grid;
      flex: none;
      place-items: center;
      width: 29px;
      height: 29px;
      border-radius: 32%;
      background: var(--sunken);
      color: var(--ink-2);
    }
    .body {
      flex: 1;
      min-width: 0;
      padding-top: 3px;
    }
    .meta {
      color: var(--ink-2);
      font-size: 0.875rem;
    }
    .meta strong {
      color: var(--ink);
      font-weight: 600;
    }
    .subject {
      margin-top: 3px;
      font-weight: 550;
    }
    .details {
      max-width: 72ch;
      margin-top: 2px;
      overflow-wrap: anywhere;
      white-space: pre-line;
    }
    .links {
      display: flex;
      flex-wrap: wrap;
      gap: 4px 14px;
      margin-top: 4px;
      font-size: 0.875rem;
    }
    textarea {
      width: 100%;
      margin-top: 6px;
      padding: 9px 11px;
      border: 1px solid var(--line-strong);
      border-radius: 8px;
      background: var(--sheet);
    }
    .edit {
      display: flex;
      gap: 8px;
      margin-top: 6px;
    }
  `,
})
export class TimelineList {
  readonly items = input.required<Activity[]>();
  readonly showLinks = input(false);
  readonly changed = output<void>();
  private readonly api = inject(ActivitiesApi);
  private readonly dialog = inject(MatDialog);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  protected readonly icons = ICONS;
  protected readonly verbs: Record<Activity['type'], string> = {
    Call: 'had a call',
    Meeting: 'had a meeting',
    Email: 'exchanged email',
    Interaction: 'had a conversation',
    Note: 'wrote a note',
  };
  protected readonly editing = signal<string | null>(null);

  protected path = (link: RecordLink) => recordLink(link.type, link.id);

  protected async edit(item: Activity): Promise<void> {
    if (item.type === 'Note') this.editing.set(item.id);
    else if (await ActivityDialog.open(this.dialog, { item })) this.changed.emit();
  }

  protected async saveNote(item: Activity, text: string): Promise<void> {
    const links = linkIds(...item.links.map((l) => ({ type: l.type as RecordRef['type'], id: l.id })));
    try {
      await firstValueFrom(this.api.updateNote(item.id, { body: text, ...links }));
      this.editing.set(null);
      this.changed.emit();
    } catch (error) {
      this.toast.failed(error);
    }
  }

  protected async remove(item: Activity): Promise<void> {
    const what = item.type === 'Note' ? 'note' : 'activity';
    if (
      !(await this.confirm.ask({
        title: `Delete this ${what}?`,
        text: 'It disappears from the timeline of every linked record.',
        action: `Delete ${what}`,
        danger: true,
      }))
    )
      return;
    try {
      await firstValueFrom(this.api.remove(item));
      this.changed.emit();
    } catch (error) {
      this.toast.failed(error);
    }
  }
}
