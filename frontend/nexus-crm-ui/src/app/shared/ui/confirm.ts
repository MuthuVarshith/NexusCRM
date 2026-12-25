import { Component, inject, Injectable } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

export interface Confirmation {
  title: string;
  text: string;
  /** Says what happens, e.g. "Archive lead". */
  action: string;
  danger?: boolean;
}

@Component({
  imports: [MatDialogModule],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>{{ data.text }}</mat-dialog-content>
    <mat-dialog-actions align="end">
      <button type="button" class="btn" mat-dialog-close>Cancel</button>
      <button type="button" class="btn" [class.danger]="data.danger" [class.primary]="!data.danger" [mat-dialog-close]="true">
        {{ data.action }}
      </button>
    </mat-dialog-actions>
  `,
})
class ConfirmDialog {
  protected readonly data = inject<Confirmation>(MAT_DIALOG_DATA);
}

@Injectable({ providedIn: 'root' })
export class ConfirmService {
  private readonly dialog = inject(MatDialog);

  async ask(data: Confirmation): Promise<boolean> {
    const ref = this.dialog.open<ConfirmDialog, Confirmation, boolean>(ConfirmDialog, { data, width: '440px', role: 'alertdialog' });
    return (await firstValueFrom(ref.afterClosed())) === true;
  }
}
