import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, Validators } from '@angular/forms';
import { MatDialog, MatDialogRef } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import type { TenantRole } from '../../core/api/models';
import { OrganizationApi } from '../../core/api/organization.api';
import { SessionStore } from '../../core/auth/session.store';
import { SelectField, TextField } from '../../shared/forms/fields';
import { FormDialog } from '../../shared/forms/form-dialog';
import { createSaver } from '../../shared/forms/save';
import { enumOptions } from '../../shared/ui/filters';
import { assignableRoles } from './roles';

@Component({
  imports: [FormDialog, SelectField, TextField],
  template: `
    <app-form-dialog
      title="Invite a colleague"
      action="Send invitation"
      [form]="form"
      [saving]="saver.saving()"
      [error]="saver.error()"
      (submitted)="send()"
    >
      <p>They get an email with a link that works for seven days.</p>
      <app-text-field label="Email" type="email" [control]="form.controls.email" />
      <app-select-field label="Role" [options]="roles" [control]="form.controls.role" />
    </app-form-dialog>
  `,
  styles: `
    p {
      margin-bottom: 16px;
    }
  `,
})
export class InviteDialog {
  private readonly api = inject(OrganizationApi);
  private readonly ref = inject<MatDialogRef<InviteDialog, string>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly roles = enumOptions(assignableRoles(inject(SessionStore).organization()!.role));
  protected readonly form = this.builder.group({
    email: ['', [Validators.required, Validators.email]],
    role: this.builder.control<TenantRole>('SalesRepresentative'),
  });
  protected readonly saver = createSaver(this.form);

  static open(dialog: MatDialog): Promise<string | undefined> {
    return firstValueFrom(dialog.open<InviteDialog, void, string>(InviteDialog, { width: '460px' }).afterClosed());
  }

  protected async send(): Promise<void> {
    const { email, role } = this.form.getRawValue();
    if (await this.saver.run(this.api.invite(email, role))) this.ref.close(email);
  }
}
