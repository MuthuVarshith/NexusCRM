import { Component, computed, input, output } from '@angular/core';
import type { Paged } from '../../core/api/models';
import { Icon } from './icon';

@Component({
  selector: 'app-pager',
  imports: [Icon],
  template: `
    @if (last() > 1) {
      <nav aria-label="Pages">
        <span>{{ from() }} to {{ to() }} of {{ of().totalCount }}</span>
        <button
          type="button"
          class="btn small icon"
          aria-label="Previous page"
          [disabled]="of().page <= 1"
          (click)="page.emit(of().page - 1)"
        >
          <app-icon name="chevron-left" [size]="16" />
        </button>
        <button
          type="button"
          class="btn small icon"
          aria-label="Next page"
          [disabled]="of().page >= last()"
          (click)="page.emit(of().page + 1)"
        >
          <app-icon name="chevron-right" [size]="16" />
        </button>
      </nav>
    }
  `,
  styles: `
    nav {
      display: flex;
      align-items: center;
      justify-content: flex-end;
      gap: 8px;
      padding: 14px 28px 20px;
      color: var(--ink-2);
      font-size: 0.875rem;
    }
    span {
      margin-right: 6px;
    }
  `,
})
export class Pager {
  readonly of = input.required<Paged<unknown>>();
  readonly page = output<number>();
  protected readonly last = computed(() => Math.ceil(this.of().totalCount / this.of().pageSize));
  protected readonly from = computed(() => (this.of().page - 1) * this.of().pageSize + 1);
  protected readonly to = computed(() => Math.min(this.of().page * this.of().pageSize, this.of().totalCount));
}
