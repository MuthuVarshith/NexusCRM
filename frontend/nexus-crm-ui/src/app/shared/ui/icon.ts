import { Component, input } from '@angular/core';
import { LucideDynamicIcon } from '@lucide/angular';

/** Decorative by default. The control around it carries the accessible name. */
@Component({
  selector: 'app-icon',
  imports: [LucideDynamicIcon],
  template: `<svg [lucideIcon]="name()" [size]="size()" strokeWidth="1.75" aria-hidden="true"></svg>`,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
    }
  `,
})
export class Icon {
  readonly name = input.required<string>();
  readonly size = input(18);
}
