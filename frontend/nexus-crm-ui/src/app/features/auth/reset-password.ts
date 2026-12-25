import { Component, inject, input } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthApi } from '../../core/api/auth.api';
import { SessionStore } from '../../core/auth/session.store';
import { ToastService } from '../../core/services/toast.service';
import { TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { FormMessage } from './form-message';

@Component({
  imports: [ReactiveFormsModule, RouterLink, TextField, FormMessage],
  template: `
    <h1>Choose a new password</h1>
    @if (email() && token()) {
      <p class="lead">For {{ email() }}. You will be signed out on all devices.</p>
      <app-form-message [text]="saver.error()" />
      <form [formGroup]="form" (ngSubmit)="submit()">
        <app-text-field
          label="New password"
          type="password"
          autocomplete="new-password"
          hint="At least 10 characters"
          [control]="form.controls.newPassword"
        />
        <button type="submit" class="btn primary wide" [disabled]="saver.saving()">Save password</button>
      </form>
    } @else {
      <p class="lead">This link is incomplete. Open the newest link from your email, or ask for another one.</p>
      <a class="btn wide" routerLink="/forgot-password">Send a new link</a>
    }
  `,
  styleUrl: './_auth.scss',
})
export class ResetPassword {
  readonly email = input<string>();
  readonly token = input<string>();
  private readonly api = inject(AuthApi);
  private readonly session = inject(SessionStore);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  protected readonly form = inject(NonNullableFormBuilder).group({
    newPassword: ['', [Validators.required, Validators.minLength(10)]],
  });
  protected readonly saver = createSaver(this.form);

  protected async submit(): Promise<void> {
    if (!(await this.saver.run(this.api.resetPassword(this.email()!, this.token()!, this.form.getRawValue().newPassword)))) return;
    this.session.clear();
    this.toast.done('Password saved. Sign in with the new one.');
    await this.router.navigateByUrl('/login');
  }
}
