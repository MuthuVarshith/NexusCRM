import { Component, computed, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { DirectoryService } from '../../core/services/directory.service';
import type { Option } from '../ui/filters';
import { controlError } from './errors';

const FIELD_MODULES = [ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatSelectModule];

@Component({
  selector: 'app-text-field',
  imports: FIELD_MODULES,
  template: `
    <mat-form-field>
      <mat-label>{{ label() }}</mat-label>
      @if (rows()) {
        <textarea matInput [formControl]="control()" [rows]="rows()"></textarea>
      } @else if (type() === 'number') {
        <!-- Written out because Angular only reads numbers from inputs whose type is fixed in the template. -->
        <input matInput type="number" [formControl]="control()" [attr.step]="step()" />
      } @else {
        <input matInput [formControl]="control()" [type]="type()" [attr.autocomplete]="autocomplete()" />
      }
      @if (hint()) {
        <mat-hint>{{ hint() }}</mat-hint>
      }
      <mat-error>{{ error() }}</mat-error>
    </mat-form-field>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: 14px;
    }
  `,
})
export class TextField {
  // Text, number and date inputs share this component; the form keeps the precise type.
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  readonly control = input.required<FormControl<any>>();
  readonly label = input.required<string>();
  readonly type = input<'text' | 'email' | 'password' | 'tel' | 'url' | 'number' | 'date' | 'datetime-local'>('text');
  readonly autocomplete = input('off');
  readonly step = input<string | null>(null);
  readonly rows = input(0);
  readonly hint = input<string | null>(null);
  protected readonly error = controlError(this.control);
}

@Component({
  selector: 'app-select-field',
  imports: FIELD_MODULES,
  template: `
    <mat-form-field>
      <mat-label>{{ label() }}</mat-label>
      <mat-select [formControl]="control()">
        @if (empty()) {
          <mat-option [value]="null">{{ empty() }}</mat-option>
        }
        @for (option of options(); track option.value) {
          <mat-option [value]="option.value">{{ option.label }}</mat-option>
        }
      </mat-select>
      @if (hint()) {
        <mat-hint>{{ hint() }}</mat-hint>
      }
      <mat-error>{{ error() }}</mat-error>
    </mat-form-field>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: 14px;
    }
  `,
})
export class SelectField {
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  readonly control = input.required<FormControl<any>>();
  readonly label = input.required<string>();
  readonly options = input.required<Option[]>();
  readonly empty = input<string | null>(null);
  readonly hint = input<string | null>(null);
  protected readonly error = controlError(this.control);
}

/** Chooses a colleague. */
@Component({
  selector: 'app-member-field',
  imports: [SelectField],
  template: `<app-select-field [control]="control()" [label]="label()" [options]="options()" [empty]="required() ? null : empty()" />`,
})
export class MemberField {
  readonly control = input.required<FormControl<string | null>>();
  readonly label = input('Owner');
  readonly empty = input('Nobody');
  private readonly members = toSignal(inject(DirectoryService).members(), { initialValue: [] });
  protected readonly options = computed(() => this.members().map((m) => ({ value: m.id, label: m.name })));
  protected readonly required = computed(() => this.control().hasValidator(Validators.required));
}
