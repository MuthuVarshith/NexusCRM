import { Component, computed, input, output } from '@angular/core';
import { Icon } from '../ui/icon';

export interface PathStep {
  id: string;
  label: string;
}

/** Where a lead or deal stands. Choosing another step asks the parent to move it there. */
@Component({
  selector: 'app-stage-path',
  imports: [Icon],
  template: `
    <ol>
      @for (step of steps(); track step.id; let i = $index) {
        <li>
          <button
            type="button"
            [class.done]="i < position()"
            [class.current]="i === position()"
            [class.lost]="lost() && i === position()"
            [attr.aria-current]="i === position() ? 'step' : null"
            [disabled]="disabled() || i === position()"
            (click)="picked.emit(step.id)"
          >
            @if (i < position()) {
              <app-icon name="check" [size]="14" />
            }
            <span>{{ step.label }}</span>
          </button>
        </li>
      }
    </ol>
  `,
  styles: `
    ol {
      display: flex;
      overflow-x: auto;
      scrollbar-width: none;
    }
    li {
      flex: 1 0 auto;
    }
    li + li {
      margin-left: -8px;
    }
    button {
      --notch: 11px;
      display: flex;
      align-items: center;
      justify-content: center;
      gap: 6px;
      width: 100%;
      height: 38px;
      padding: 0 22px 0 26px;
      border: 0;
      background: var(--sunken);
      clip-path: polygon(0 0, calc(100% - var(--notch)) 0, 100% 50%, calc(100% - var(--notch)) 100%, 0 100%, var(--notch) 50%);
      color: var(--ink-2);
      font-size: 0.875rem;
      font-weight: 500;
      white-space: nowrap;
      cursor: pointer;
    }
    li:first-child button {
      border-radius: 9px 0 0 9px;
      clip-path: polygon(0 0, calc(100% - var(--notch)) 0, 100% 50%, calc(100% - var(--notch)) 100%, 0 100%);
    }
    button:disabled {
      cursor: default;
    }
    button:hover:not(:disabled),
    button:focus-visible {
      background: var(--line);
      color: var(--ink);
    }
    button:focus-visible span {
      text-decoration: underline;
      text-decoration-thickness: 2px;
      text-underline-offset: 4px;
    }
    .done {
      background: var(--brand-soft);
      color: var(--brand-ink);
    }
    .current {
      background: var(--brand);
      color: var(--on-brand);
      font-weight: 600;
    }
    .current.lost {
      background: var(--danger);
      color: var(--sheet);
    }
  `,
})
export class StagePath {
  readonly steps = input.required<PathStep[]>();
  readonly current = input.required<string>();
  readonly lost = input(false);
  readonly disabled = input(false);
  readonly picked = output<string>();
  protected readonly position = computed(() => this.steps().findIndex((step) => step.id === this.current()));
}
