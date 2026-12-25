import { Component, input, output } from '@angular/core';
import { FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatDialogModule } from '@angular/material/dialog';
import { Icon } from '../ui/icon';

/** The frame every form dialog shares: title, scrolling fields, one error line, cancel and save. */
@Component({
  selector: 'app-form-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, Icon],
  template: `
    <h2 mat-dialog-title>{{ title() }}</h2>
    <form [formGroup]="form()" (ngSubmit)="submit()">
      <mat-dialog-content>
        @if (error(); as error) {
          <p class="form-error" role="alert"><app-icon name="circle-alert" [size]="17" /> {{ error }}</p>
        }
        <ng-content />
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <ng-content select="[extra]" />
        <button type="button" class="btn" mat-dialog-close>Cancel</button>
        <button type="submit" class="btn primary" [disabled]="saving()">{{ saving() ? 'Saving…' : action() }}</button>
      </mat-dialog-actions>
    </form>
  `,
})
export class FormDialog {
  readonly title = input.required<string>();
  readonly form = input.required<FormGroup>();
  readonly action = input('Save');
  readonly saving = input(false);
  readonly error = input<string | null>(null);
  readonly submitted = output<void>();

  protected submit(): void {
    this.form().markAllAsTouched();
    if (this.form().valid && !this.saving()) this.submitted.emit();
  }
}
