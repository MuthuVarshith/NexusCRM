import { Component, input, output } from '@angular/core';
import type { DuplicateMatch } from '../../core/api/models';

/** Shown when the API recognizes a person. Saving anyway stays possible, because two people can share an address. */
@Component({
  selector: 'app-duplicate-notice',
  template: `
    @if (matches(); as matches) {
      <div role="alert">
        <p><strong>This person may already exist.</strong></p>
        <ul>
          @for (match of matches; track match.id) {
            <li>{{ match.name }}{{ match.email ? ', ' + match.email : '' }} (same {{ match.matchedOn.toLowerCase() }})</li>
          }
        </ul>
        <button type="button" class="btn small" (click)="accepted.emit()">Save as a separate record</button>
      </div>
    }
  `,
  styles: `
    div {
      margin-bottom: 14px;
      padding: 12px 14px;
      border-radius: 8px;
      background: var(--signal-soft);
      color: var(--signal-ink);
      font-size: 0.875rem;
    }
    ul {
      margin: 4px 0 10px;
    }
    .btn {
      color: var(--ink);
    }
  `,
})
export class DuplicateNotice {
  readonly matches = input<DuplicateMatch[] | null>(null);
  readonly accepted = output<void>();
}
