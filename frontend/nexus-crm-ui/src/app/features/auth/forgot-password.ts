import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthApi } from '../../core/api/auth.api';
import { TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { FormMessage } from './form-message';

@Component({
  imports: [ReactiveFormsModule, RouterLink, TextField, FormMessage],
  template: `
    @if (sentTo(); as email) {
      <h1>Check your inbox</h1>
      <p class="lead">If {{ email }} has an account, a link to choose a new password is on its way.</p>
      <a class="btn wide" routerLink="/login">Back to sign in</a>
    } @else {
      <h1>Reset your password</h1>
      <p class="lead">We will email you a link to choose a new one.</p>
      <app-form-message [text]="saver.error()" />
      <form [formGroup]="form" (ngSubmit)="submit()">
        <app-text-field label="Email" type="email" autocomplete="username" [control]="form.controls.email" />
        <button type="submit" class="btn primary wide" [disabled]="saver.saving()">Send link</button>
      </form>
      <p class="after"><a routerLink="/login">Back to sign in</a></p>
    }
  `,
  styleUrl: './_auth.scss',
})
export class ForgotPassword {
  private readonly api = inject(AuthApi);
  protected readonly sentTo = signal<string | null>(null);
  protected readonly form = inject(NonNullableFormBuilder).group({ email: ['', [Validators.required, Validators.email]] });
  protected readonly saver = createSaver(this.form);

  protected async submit(): Promise<void> {
    const { email } = this.form.getRawValue();
    if (await this.saver.run(this.api.forgotPassword(email))) this.sentTo.set(email);
  }
}
