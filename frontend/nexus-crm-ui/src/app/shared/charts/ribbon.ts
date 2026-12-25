import { Component, computed, input, signal } from '@angular/core';
import { MoneyPipe } from '../pipes/format.pipes';

export interface RibbonPart {
  label: string;
  value: number;
  count: number;
}

/**
 * The open pipeline as one band. Each stage is a link in it, exactly as long as its share of the value and darker the
 * closer it is to the deal being won. The list below carries every number, so nothing depends on colour or hovering.
 */
@Component({
  selector: 'app-ribbon',
  imports: [MoneyPipe],
  template: `
    <div class="band" aria-hidden="true">
      @for (part of shown(); track part.label) {
        <span
          [class]="part.tone"
          [class.dim]="active() !== null && active() !== part.label"
          [style.flex-grow]="part.value"
          (mouseenter)="active.set(part.label)"
          (mouseleave)="active.set(null)"
        ></span>
      }
    </div>
    <dl>
      @for (part of tinted(); track part.label) {
        <div
          [class.dim]="active() !== null && active() !== part.label"
          (mouseenter)="active.set(part.label)"
          (mouseleave)="active.set(null)"
        >
          <dt><i [class]="part.tone"></i>{{ part.label }}</dt>
          <dd>
            <strong>{{ part.value | money: currency() : 'compact' }}</strong>
            <small>{{ part.count }} {{ part.count === 1 ? 'deal' : 'deals' }}</small>
          </dd>
        </div>
      }
    </dl>
  `,
  styles: `
    .band {
      display: flex;
      gap: 0;
      height: 46px;
      filter: none;
    }
    .band span {
      --notch: 12px;
      flex: 1 1 0;
      min-width: 26px;
      margin-left: calc(3px - var(--notch));
      background: var(--fill);
      clip-path: polygon(0 0, calc(100% - var(--notch)) 0, 100% 50%, calc(100% - var(--notch)) 100%, 0 100%, var(--notch) 50%);
      transition: opacity 120ms;
    }
    .band span:first-child {
      margin-left: 0;
      border-radius: 8px 0 0 8px;
      clip-path: polygon(0 0, calc(100% - var(--notch)) 0, 100% 50%, calc(100% - var(--notch)) 100%, 0 100%);
    }
    .s1 {
      --fill: var(--stage-1);
    }
    .s2 {
      --fill: var(--stage-2);
    }
    .s3 {
      --fill: var(--stage-3);
    }
    .s4 {
      --fill: var(--stage-4);
    }
    .s5 {
      --fill: var(--stage-5);
    }
    dl {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(130px, 1fr));
      gap: 14px 20px;
      margin-top: 14px;
    }
    dt {
      display: flex;
      align-items: center;
      gap: 7px;
      color: var(--ink-2);
      font-size: 0.875rem;
    }
    i {
      width: 10px;
      height: 10px;
      border-radius: 3px;
      background: var(--fill);
    }
    dd {
      display: flex;
      align-items: baseline;
      gap: 8px;
    }
    strong {
      font-size: 1.125rem;
      font-weight: 600;
      letter-spacing: -0.01em;
    }
    small {
      color: var(--ink-3);
      font-size: 0.8125rem;
    }
    .dim {
      opacity: 0.35;
    }
    dl div {
      transition: opacity 120ms;
    }
  `,
})
export class Ribbon {
  readonly parts = input.required<RibbonPart[]>();
  readonly currency = input<string | null>(null);
  protected readonly active = signal<string | null>(null);
  protected readonly tinted = computed(() => this.parts().map((part, i, all) => ({ ...part, tone: stageTone(i, all.length) })));
  protected readonly shown = computed(() => this.tinted().filter((part) => part.value > 0));
}

/** Spreads the five steps of the ramp over however many open stages a pipeline has. */
export function stageTone(index: number, count: number): string {
  return `s${count <= 1 ? 3 : Math.round((index / (count - 1)) * 4) + 1}`;
}
