import { Component, computed, input, signal } from '@angular/core';

export interface ChartPoint {
  label: string;
  value: number;
  /** Shown under the value in the tooltip. */
  note?: string;
}

/** Rounds up to 1, 2, 2.5 or 5 times a power of ten, so axis labels are numbers people like. */
export function niceMax(value: number): number {
  if (value <= 0) return 1;
  const power = 10 ** Math.floor(Math.log10(value));
  return ([1, 2, 2.5, 5, 10].find((step) => step * power >= value) ?? 10) * power;
}

/** One measure over time. Columns are reachable by mouse and keyboard, and the same numbers exist as a table. */
@Component({
  selector: 'app-column-chart',
  template: `
    <figure>
      <div class="plot">
        @for (tick of ticks(); track tick) {
          <div class="tick" [style.bottom.%]="(tick / max()) * 100">
            <span>{{ format()(tick, true) }}</span>
          </div>
        }
        <div class="columns" (mouseleave)="active.set(null)">
          @for (point of points(); track point.label; let i = $index) {
            <div
              class="slot"
              role="img"
              tabindex="0"
              [attr.aria-label]="point.label + ': ' + format()(point.value, false) + (point.note ? ', ' + point.note : '')"
              (mouseenter)="active.set(i)"
              (focus)="active.set(i)"
              (blur)="active.set(null)"
            >
              <div class="column" [class.dim]="active() !== null && active() !== i" [style.height.%]="(point.value / max()) * 100"></div>
              @if (active() === i) {
                <div class="tip" [class.left]="i > points().length / 2" [style.bottom.%]="Math.min((point.value / max()) * 100, 70)">
                  <strong>{{ format()(point.value, false) }}</strong>
                  <span>{{ point.label }}</span>
                  @if (point.note) {
                    <span>{{ point.note }}</span>
                  }
                </div>
              }
            </div>
          }
        </div>
      </div>
      <div class="labels" aria-hidden="true">
        @for (point of points(); track point.label; let i = $index) {
          <span>{{ i % every() === 0 ? point.label : '' }}</span>
        }
      </div>
    </figure>
  `,
  styles: `
    figure {
      --gutter: 52px;
    }
    .plot {
      position: relative;
      height: 200px;
      margin-top: 10px;
    }
    .tick {
      position: absolute;
      right: 0;
      left: var(--gutter);
      border-top: 1px solid var(--line);
    }
    .tick span {
      position: absolute;
      right: 100%;
      margin-right: 8px;
      color: var(--ink-3);
      font-size: 0.75rem;
      white-space: nowrap;
      transform: translateY(-50%);
    }
    .columns {
      position: absolute;
      inset: 0 0 0 var(--gutter);
      display: flex;
    }
    .slot {
      position: relative;
      display: flex;
      flex: 1;
      align-items: flex-end;
      justify-content: center;
      outline-offset: -2px;
    }
    .column {
      width: min(62%, 30px);
      border-radius: 4px 4px 0 0;
      background: var(--series);
      transition: opacity 120ms;
    }
    .column.dim {
      opacity: 0.4;
    }
    .tip {
      position: absolute;
      left: 60%;
      z-index: 2;
      display: grid;
      padding: 8px 11px;
      border: 1px solid var(--line);
      border-radius: 8px;
      background: var(--raised);
      box-shadow: var(--shadow);
      color: var(--ink-2);
      font-size: 0.8125rem;
      white-space: nowrap;
      pointer-events: none;
    }
    .tip.left {
      right: 60%;
      left: auto;
    }
    .tip strong {
      color: var(--ink);
      font-size: 0.9375rem;
    }
    .labels {
      display: flex;
      padding: 8px 0 0 var(--gutter);
      color: var(--ink-3);
      font-size: 0.75rem;
    }
    .labels span {
      flex: 1 0 0;
      width: 0;
      text-align: center;
      white-space: nowrap;
    }
  `,
})
export class ColumnChart {
  readonly points = input.required<ChartPoint[]>();
  readonly format = input<(value: number, compact: boolean) => string>((value) => value.toLocaleString());
  protected readonly Math = Math;
  protected readonly active = signal<number | null>(null);
  protected readonly max = computed(() => niceMax(Math.max(0, ...this.points().map((p) => p.value))));
  protected readonly ticks = computed(() => [0, 0.5, 1].map((part) => part * this.max()));
  protected readonly every = computed(() => Math.ceil(this.points().length / 12));
}
