import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { TextField } from '../../shared/forms/fields';
import { FormDialog } from '../../shared/forms/form-dialog';

/** Asks why a deal was lost. Closing it without an answer cancels the move. */
@Component({
  imports: [FormDialog, TextField],
  template: `
    <app-form-dialog title="Mark as lost" action="Mark as lost" [form]="form" (submitted)="ref.close(form.getRawValue().reason.trim())">
      <p>What decided it for “{{ name }}”? Your answer shows up in the deal's history.</p>
      <app-text-field label="Reason" [rows]="3" [control]="form.controls.reason" />
    </app-form-dialog>
  `,
  styles: `
    p {
      margin-bottom: 16px;
    }
  `,
})
export class LostDialog {
  protected readonly name = inject<string>(MAT_DIALOG_DATA);
  protected readonly ref = inject<MatDialogRef<LostDialog, string>>(MatDialogRef);
  protected readonly form = inject(NonNullableFormBuilder).group({ reason: ['', [Validators.required, Validators.maxLength(500)]] });

  static ask(dialog: MatDialog, dealName: string): Promise<string | undefined> {
    return firstValueFrom(dialog.open<LostDialog, string, string>(LostDialog, { data: dealName, width: '480px' }).afterClosed());
  }
}
