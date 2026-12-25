import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthApi } from '../../core/api/auth.api';
import { ToastService } from '../../core/services/toast.service';
import { TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { FormMessage } from '../auth/form-message';

@Component({
  selector: 'app-password-form',
  imports: [ReactiveFormsModule, FormMessage, TextField],
  template: `
    <app-form-message [text]="saver.error()" />
    <form [formGroup]="form" (ngSubmit)="save()">
      <app-text-field label="Current password" type="password" autocomplete="current-password" [control]="form.controls.currentPassword" />
      <app-text-field
        label="New password"
        type="password"
        autocomplete="new-password"
        hint="At least 10 characters. Other devices are signed out."
        [control]="form.controls.newPassword"
      />
      <button type="submit" class="btn primary" [disabled]="saver.saving()">Change password</button>
    </form>
  `,
})
export class PasswordForm {
  private readonly api = inject(AuthApi);
  private readonly toast = inject(ToastService);
  protected readonly form = inject(NonNullableFormBuilder).group({
    currentPassword: ['', Validators.required],
    newPassword: ['', [Validators.required, Validators.minLength(10)]],
  });
  protected readonly saver = createSaver(this.form);

  protected async save(): Promise<void> {
    const { currentPassword, newPassword } = this.form.getRawValue();
    if (!(await this.saver.run(this.api.changePassword(currentPassword, newPassword)))) return;
    this.form.reset();
    this.toast.done('Password changed.');
  }
}
