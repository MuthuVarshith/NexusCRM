import { Component, computed, input } from '@angular/core';
import type { Tone } from '../pipes/labels';
import { Icon } from './icon';

/** Initials on a tint that always stays the same for the same name. */
@Component({
  selector: 'app-avatar',
  template: `{{ initials() }}`,
  host: { '[style.--hue]': 'hue()', '[style.--size.px]': 'size()', 'aria-hidden': 'true' },
  styles: `
    :host {
      display: inline-grid;
      flex: none;
      place-items: center;
      width: var(--size);
      height: var(--size);
      border-radius: 32%;
      background: hsl(var(--hue) 38% 86%);
      color: hsl(var(--hue) 55% 22%);
      font-size: calc(var(--size) * 0.38);
      font-weight: 600;
      line-height: 1;
    }
    :host-context([data-theme='dark']) {
      background: hsl(var(--hue) 28% 28%);
      color: hsl(var(--hue) 50% 86%);
    }
  `,
})
export class Avatar {
  readonly name = input.required<string>();
  readonly size = input(28);
  protected readonly initials = computed(() => {
    const words = this.name().trim().split(/\s+/);
    return ((words[0]?.[0] ?? '') + (words.length > 1 ? words[words.length - 1][0] : '')).toUpperCase();
  });
  protected readonly hue = computed(() => [...this.name()].reduce((sum, c) => (sum * 31 + c.charCodeAt(0)) % 360, 7));
}

/** A person with their avatar, or a quiet word when there is nobody. */
@Component({
  selector: 'app-person',
  imports: [Avatar],
  template: `
    @if (name(); as name) {
      <app-avatar [name]="name" [size]="24" /> <span>{{ name }}</span>
    } @else {
      <span class="muted">{{ empty() }}</span>
    }
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      white-space: nowrap;
    }
  `,
})
export class PersonLabel {
  readonly name = input.required<string | null | undefined>();
  readonly empty = input('Unassigned');
}

@Component({
  selector: 'app-badge',
  template: `<ng-content />`,
  host: { '[class]': 'tone()' },
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 5px;
      padding: 2px 8px;
      border-radius: 6px;
      background: var(--sunken);
      color: var(--ink-2);
      font-size: 0.8125rem;
      font-weight: 500;
      line-height: 1.4;
      white-space: nowrap;
    }
    :host(.brand) {
      background: var(--brand-soft);
      color: var(--brand-ink);
    }
    :host(.signal) {
      background: var(--signal-soft);
      color: var(--signal-ink);
    }
    :host(.danger) {
      background: var(--danger-soft);
      color: var(--danger-ink);
    }
    :host(.info) {
      background: var(--info-soft);
      color: var(--info-ink);
    }
  `,
})
export class Badge {
  readonly tone = input<Tone>('neutral');
}

@Component({
  selector: 'app-page-header',
  template: `
    <div>
      <h1>{{ title() }}</h1>
      @if (subtitle()) {
        <p>{{ subtitle() }}</p>
      }
      <ng-content select="[under]" />
    </div>
    <div class="actions"><ng-content /></div>
  `,
  styles: `
    :host {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-start;
      justify-content: space-between;
      gap: 12px 24px;
      padding: 24px 28px 18px;
    }
    p {
      margin-top: 4px;
      color: var(--ink-2);
      font-size: 0.875rem;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
    }
    @media (max-width: 720px) {
      :host {
        padding: 18px 16px 14px;
      }
    }
  `,
})
export class PageHeader {
  readonly title = input.required<string>();
  readonly subtitle = input<string | null | undefined>(null);
}

@Component({
  selector: 'app-empty',
  imports: [Icon],
  template: `
    <app-icon [name]="icon()" [size]="26" />
    <h2>{{ title() }}</h2>
    <p>{{ text() }}</p>
    <ng-content />
  `,
  styles: `
    :host {
      display: grid;
      justify-items: center;
      gap: 6px;
      padding: 48px 24px;
      text-align: center;
    }
    :host(.compact) {
      padding: 24px 12px;
    }
    app-icon {
      margin-bottom: 6px;
      color: var(--ink-3);
    }
    p {
      max-width: 44ch;
      margin-bottom: 10px;
      color: var(--ink-2);
    }
  `,
})
export class EmptyState {
  readonly icon = input('search');
  readonly title = input.required<string>();
  readonly text = input('');
}

@Component({
  selector: 'app-skeleton',
  template: `
    @for (row of rows(); track $index) {
      <span [style.width.%]="row"></span>
    }
  `,
  host: { role: 'status', 'aria-label': 'Loading' },
  styles: `
    :host {
      display: grid;
      gap: 22px;
      padding: 20px 28px;
    }
    span {
      height: 14px;
      border-radius: 5px;
      background: linear-gradient(90deg, var(--sunken) 25%, var(--line) 50%, var(--sunken) 75%) 0 0 / 300% 100%;
      animation: sweep 1.6s linear infinite;
    }
    @keyframes sweep {
      from {
        background-position: 100% 0;
      }
      to {
        background-position: -50% 0;
      }
    }
  `,
})
export class Skeleton {
  readonly count = input(8);
  protected readonly rows = computed(() => Array.from({ length: this.count() }, (_, i) => 92 - ((i * 17) % 40)));
}
