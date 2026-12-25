import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import type { AuditEntry } from '../../core/api/models';
import { HumanizePipe } from '../pipes/labels';
import { AgoPipe } from '../pipes/format.pipes';

/** Who changed what, from the audit log. */
@Component({
  selector: 'app-change-list',
  imports: [DatePipe, AgoPipe, HumanizePipe],
  template: `
    <ol>
      @for (entry of entries(); track entry.id) {
        <li>
          <p>
            <strong>{{ entry.userName ?? 'Automation' }}</strong> {{ entry.action | humanize }}
            <time [attr.datetime]="entry.occurredAt" [title]="entry.occurredAt | date: 'medium'">{{ entry.occurredAt | ago }}</time>
          </p>
          @if (entry.changes.length && entry.action !== 'Created') {
            <dl>
              @for (change of entry.changes; track change.field) {
                <div>
                  <dt>{{ change.field.replace('Id', '') | humanize }}</dt>
                  <dd>
                    <span class="from">{{ change.from ?? 'empty' }}</span> to <span>{{ change.to ?? 'empty' }}</span>
                  </dd>
                </div>
              }
            </dl>
          }
        </li>
      } @empty {
        <li class="muted">No changes recorded.</li>
      }
    </ol>
  `,
  styles: `
    li {
      padding: 12px 0;
      border-bottom: 1px solid var(--line);
      font-size: 0.875rem;
    }
    time {
      color: var(--ink-3);
    }
    dl div {
      display: flex;
      gap: 12px;
      margin-top: 4px;
    }
    dt {
      flex: 0 0 130px;
      color: var(--ink-3);
    }
    dd {
      min-width: 0;
      overflow-wrap: anywhere;
    }
    .from {
      color: var(--ink-3);
    }
  `,
})
export class ChangeList {
  readonly entries = input.required<AuditEntry[]>();
}
