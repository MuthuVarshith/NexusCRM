import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthApi } from '../../core/api/auth.api';
import { SessionStore } from '../../core/auth/session.store';
import { ToastService } from '../../core/services/toast.service';
import { orNull, phoneValidator } from '../../shared/forms/errors';
import { TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { FormMessage } from '../auth/form-message';

@Component({
  selector: 'app-profile-form',
  imports: [ReactiveFormsModule, FormMessage, TextField],
  template: `
    <app-form-message [text]="saver.error()" />
    <form [formGroup]="form" (ngSubmit)="save()">
      <div class="form-grid">
        <app-text-field label="First name" autocomplete="given-name" [control]="form.controls.firstName" />
        <app-text-field label="Last name" autocomplete="family-name" [control]="form.controls.lastName" />
        <app-text-field label="Job title" autocomplete="organization-title" [control]="form.controls.jobTitle" />
        <app-text-field label="Phone" type="tel" autocomplete="tel" [control]="form.controls.phoneNumber" />
      </div>
      <button type="submit" class="btn primary" [disabled]="saver.saving()">Save profile</button>
    </form>
  `,
})
export class ProfileForm {
  private readonly api = inject(AuthApi);
  private readonly session = inject(SessionStore);
  private readonly toast = inject(ToastService);
  private readonly user = this.session.user();
  protected readonly form = inject(NonNullableFormBuilder).group({
    firstName: [this.user?.firstName ?? '', [Validators.required, Validators.maxLength(100)]],
    lastName: [this.user?.lastName ?? '', [Validators.required, Validators.maxLength(100)]],
    jobTitle: [this.user?.jobTitle ?? '', Validators.maxLength(150)],
    phoneNumber: [this.user?.phoneNumber ?? '', phoneValidator],
  });
  protected readonly saver = createSaver(this.form);

  protected async save(): Promise<void> {
    const value = this.form.getRawValue();
    const body = { ...value, jobTitle: orNull(value.jobTitle), phoneNumber: orNull(value.phoneNumber) };
    if (!(await this.saver.run(this.api.updateProfile(body)))) return;
    await this.session.refresh();
    this.toast.done('Profile saved.');
  }
}
