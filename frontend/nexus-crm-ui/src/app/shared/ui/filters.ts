import { Component, DestroyRef, effect, ElementRef, inject, input, output, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DirectoryService } from '../../core/services/directory.service';
import { humanize } from '../pipes/labels';
import { Icon } from './icon';

@Component({
  selector: 'app-search-box',
  imports: [Icon],
  template: `
    <app-icon name="search" [size]="16" />
    <input #box type="search" [value]="value() ?? ''" [placeholder]="label()" [attr.aria-label]="label()" (input)="typed(box.value)" />
  `,
  styles: `
    :host {
      position: relative;
      flex: 0 1 260px;
      min-width: 180px;
    }
    app-icon {
      position: absolute;
      top: 10px;
      left: 11px;
      color: var(--ink-3);
      pointer-events: none;
    }
    input {
      width: 100%;
      height: 36px;
      padding: 0 10px 0 34px;
      border: 1px solid var(--line-strong);
      border-radius: 8px;
      background: var(--sheet);
      font-size: 0.875rem;
    }
    input::placeholder {
      color: var(--ink-3);
    }
  `,
})
export class SearchBox {
  readonly value = input<string | null>(null);
  readonly label = input('Search');
  readonly searched = output<string>();
  private timer = 0;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected typed(text: string): void {
    clearTimeout(this.timer);
    this.timer = window.setTimeout(() => this.searched.emit(text.trim()), 300);
  }
}

export interface Option {
  value: string;
  label: string;
}

export const enumOptions = (values: readonly string[]): Option[] => values.map((value) => ({ value, label: humanize(value) }));

/** A compact native select. It reads "Status" until something is chosen. */
@Component({
  selector: 'app-filter',
  template: `
    <select #select [attr.aria-label]="label()" [class.on]="!!value()" (change)="picked.emit(select.value)">
      <option value="">{{ any() ?? label() }}</option>
      @for (option of options(); track option.value) {
        <option [value]="option.value" [selected]="option.value === value()">{{ option.label }}</option>
      }
    </select>
  `,
  styles: `
    select {
      height: 36px;
      max-width: 200px;
      padding: 0 30px 0 12px;
      border: 1px solid var(--line-strong);
      border-radius: 8px;
      appearance: none;
      background:
        linear-gradient(45deg, transparent 50%, var(--ink-3) 50%) calc(100% - 17px) 15px / 5px 5px no-repeat,
        linear-gradient(-45deg, transparent 50%, var(--ink-3) 50%) calc(100% - 12px) 15px / 5px 5px no-repeat,
        var(--sheet);
      color: var(--ink-2);
      font-size: 0.875rem;
      cursor: pointer;
    }
    select.on {
      border-color: var(--brand);
      color: var(--ink);
      font-weight: 550;
    }
  `,
})
export class Filter {
  readonly label = input.required<string>();
  readonly any = input<string | null>(null);
  readonly options = input.required<Option[]>();
  readonly value = input<string | null>(null);
  readonly picked = output<string>();
  private readonly select = viewChild.required<ElementRef<HTMLSelectElement>>('select');

  constructor() {
    // Clearing filters elsewhere must reset the native control too.
    effect(() => {
      const value = this.value() ?? '';
      this.options();
      queueMicrotask(() => (this.select().nativeElement.value = value));
    });
  }
}

@Component({
  selector: 'app-member-filter',
  imports: [Filter],
  template: `<app-filter [label]="label()" [any]="any()" [options]="options()" [value]="value()" (picked)="picked.emit($event)" />`,
})
export class MemberFilter {
  readonly label = input('Owner');
  /** What an empty choice is called; the label when left out. */
  readonly any = input<string | null>(null);
  readonly value = input<string | null>(null);
  readonly picked = output<string>();
  private readonly members = toSignal(inject(DirectoryService).members(), { initialValue: [] });
  protected readonly options = () => this.members().map((m) => ({ value: m.id, label: m.name }));
}
