import { Component, computed, input, output } from '@angular/core';
import { Icon } from './icon';

/** Put on a `<th>`: `<th appSort="value" [current]="sort" (sorted)="...">Value</th>`. */
@Component({
  // eslint-disable-next-line @angular-eslint/component-selector -- a table header has to stay a <th>
  selector: 'th[appSort]',
  imports: [Icon],
  template: `
    <button type="button" (click)="sorted.emit(next())">
      <ng-content />
      @if (direction()) {
        <app-icon [name]="direction() === 'ascending' ? 'arrow-up' : 'arrow-down'" [size]="13" />
      }
    </button>
  `,
  host: { '[attr.aria-sort]': 'direction()' },
  styles: `
    button {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      padding: 0;
      border: 0;
      background: none;
      color: inherit;
      cursor: pointer;
    }
    button:hover,
    :host([aria-sort]) button {
      color: var(--ink);
    }
  `,
})
export class SortHeader {
  readonly appSort = input.required<string>();
  readonly current = input<string | null>(null);
  readonly sorted = output<string>();
  protected readonly direction = computed(() =>
    this.current() === this.appSort() ? 'ascending' : this.current() === `-${this.appSort()}` ? 'descending' : null,
  );
  protected readonly next = computed(() => (this.direction() === 'descending' ? this.appSort() : `-${this.appSort()}`));
}
