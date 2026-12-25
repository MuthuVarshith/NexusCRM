import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthApi } from '../../core/api/auth.api';
import { SessionStore } from '../../core/auth/session.store';
import { TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { FormMessage } from './form-message';

@Component({
  imports: [ReactiveFormsModule, RouterLink, TextField, FormMessage],
  template: `
    <h1>Create your organization</h1>
    <p class="lead">You become its owner and can invite colleagues afterwards.</p>
    <app-form-message [text]="saver.error()" />
    <form [formGroup]="form" (ngSubmit)="submit()">
      <app-text-field label="Organization name" autocomplete="organization" [control]="form.controls.organizationName" />
      <div class="pair">
        <app-text-field label="First name" autocomplete="given-name" [control]="form.controls.firstName" />
        <app-text-field label="Last name" autocomplete="family-name" [control]="form.controls.lastName" />
      </div>
      <app-text-field label="Work email" type="email" autocomplete="username" [control]="form.controls.email" />
      <app-text-field
        label="Password"
        type="password"
        autocomplete="new-password"
        hint="At least 10 characters"
        [control]="form.controls.password"
      />
      <button type="submit" class="btn primary wide" [disabled]="saver.saving()">
        {{ saver.saving() ? 'Creating…' : 'Create organization' }}
      </button>
    </form>
    <p class="after">Already have an account? <a routerLink="/login">Sign in</a></p>
  `,
  styleUrl: './_auth.scss',
})
export class RegisterPage {
  private readonly api = inject(AuthApi);
  private readonly session = inject(SessionStore);
  private readonly router = inject(Router);
  protected readonly form = inject(NonNullableFormBuilder).group({
    organizationName: ['', [Validators.required, Validators.maxLength(200)]],
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(10)]],
  });
  protected readonly saver = createSaver(this.form);

  protected async submit(): Promise<void> {
    const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;
    if (!(await this.saver.run(this.api.register({ ...this.form.getRawValue(), timeZone })))) return;
    await this.session.refresh();
    await this.router.navigateByUrl('/');
  }
}
