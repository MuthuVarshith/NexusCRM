import { Component, computed, input } from '@angular/core';
import type { ChartPoint } from './column-chart';

/** Compares categories. Every bar carries its own name and value. */
@Component({
  selector: 'app-bar-list',
  template: `
    <ul>
      @for (point of points(); track $index) {
        <li [title]="point.note ? point.label + ': ' + point.note : point.label">
          <span class="label">{{ point.label }}</span>
          <span class="track"><span [style.width.%]="(point.value / max()) * 100"></span></span>
          <span class="value">{{ format()(point.value, true) }}</span>
        </li>
      }
    </ul>
  `,
  styles: `
    ul {
      display: grid;
      gap: 12px;
      font-size: 0.875rem;
    }
    li {
      display: grid;
      grid-template-columns: minmax(80px, 170px) minmax(60px, 1fr) minmax(56px, auto);
      gap: 14px;
      align-items: center;
    }
    .label {
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    .track {
      height: 12px;
      border-radius: 0 4px 4px 0;
      background: var(--sunken);
    }
    .track span {
      display: block;
      height: 100%;
      border-radius: 0 4px 4px 0;
      background: var(--series);
    }
    li:hover .track span {
      filter: brightness(1.12);
    }
    .value {
      font-weight: 550;
      text-align: right;
    }
  `,
})
export class BarList {
  readonly points = input.required<ChartPoint[]>();
  readonly format = input<(value: number, compact: boolean) => string>((value) => value.toLocaleString());
  protected readonly max = computed(() => Math.max(1e-9, ...this.points().map((p) => p.value)));
}
