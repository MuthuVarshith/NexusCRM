import { Component, inject, input } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { Router, RouterLink } from '@angular/router';
import { AuthApi } from '../../core/api/auth.api';
import { SessionStore } from '../../core/auth/session.store';
import { TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { FormMessage } from './form-message';

@Component({
  imports: [ReactiveFormsModule, MatCheckboxModule, RouterLink, TextField, FormMessage],
  template: `
    <h1>Sign in</h1>
    <p class="lead">Use the email address your organization knows you by.</p>
    @if (expired()) {
      <p class="info" role="status">Your session ended. Sign in to continue where you were.</p>
    }
    <app-form-message [text]="saver.error()" />
    <form [formGroup]="form" (ngSubmit)="submit()">
      <app-text-field label="Email" type="email" autocomplete="username" [control]="form.controls.email" />
      <app-text-field label="Password" type="password" autocomplete="current-password" [control]="form.controls.password" />
      <div class="row">
        <mat-checkbox formControlName="rememberMe">Keep me signed in</mat-checkbox>
        <a routerLink="/forgot-password">Forgot password?</a>
      </div>
      <button type="submit" class="btn primary wide" [disabled]="saver.saving()">{{ saver.saving() ? 'Signing in…' : 'Sign in' }}</button>
    </form>
    <p class="after">New to NexusCRM? <a routerLink="/register">Create an organization</a></p>
  `,
  styleUrl: './_auth.scss',
})
export class Login {
  readonly returnUrl = input<string>();
  readonly expired = input<string>();
  private readonly api = inject(AuthApi);
  private readonly session = inject(SessionStore);
  private readonly router = inject(Router);
  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
    rememberMe: [false],
  });
  protected readonly saver = createSaver(this.form);

  protected async submit(): Promise<void> {
    const { email, password, rememberMe } = this.form.getRawValue();
    if (!(await this.saver.run(this.api.login(email, password, rememberMe)))) return;
    await this.session.refresh();
    await this.router.navigateByUrl(localPath(this.returnUrl()));
  }
}

/** Only paths inside the app, so a crafted link cannot send people elsewhere after signing in. */
export function localPath(url: string | undefined): string {
  return url && /^\/(?![/\\])/.test(url) ? url : '/';
}
