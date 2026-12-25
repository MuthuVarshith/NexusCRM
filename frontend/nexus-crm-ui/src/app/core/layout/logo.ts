import { Component, input } from '@angular/core';

@Component({
  selector: 'app-logo',
  template: `
    <svg viewBox="0 0 32 32" width="26" height="26" aria-hidden="true">
      <path fill="var(--brand)" d="M3 6h9l6 10-6 10H3l6-10z" />
      <path fill="var(--signal)" d="M16 6h7l6 10-6 10h-7l6-10z" />
    </svg>
    @if (withName()) {
      <span>NexusCRM</span>
    }
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 9px;
      color: var(--ink);
      font-size: 1.125rem;
      font-weight: 650;
      letter-spacing: -0.02em;
    }
  `,
})
export class Logo {
  readonly withName = input(true);
}
