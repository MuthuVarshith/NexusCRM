import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthApi } from '../../core/api/auth.api';
import { SessionStore } from '../../core/auth/session.store';
import { CURRENCIES, timeZones } from '../../shared/forms/choices';
import { orNull } from '../../shared/forms/errors';
import { SelectField, TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { FormMessage } from './form-message';

@Component({
  imports: [ReactiveFormsModule, RouterLink, TextField, SelectField, FormMessage],
  template: `
    <h1>Set up an organization</h1>
    <p class="lead">
      @if (session.organization()) {
        Its data stays completely separate from {{ session.organization()!.name }}.
      } @else {
        You do not belong to an active organization yet. Start your own, or ask a colleague for an invitation.
      }
    </p>
    <app-form-message [text]="saver.error()" />
    <form [formGroup]="form" (ngSubmit)="submit()">
      <app-text-field label="Organization name" autocomplete="organization" [control]="form.controls.name" />
      <app-text-field label="Industry (optional)" [control]="form.controls.industry" />
      <app-select-field
        label="Reporting currency"
        [options]="currencies"
        [control]="form.controls.currency"
        hint="Totals and reports use it. It cannot change once you have deals."
      />
      <app-select-field label="Time zone" [options]="zones" [control]="form.controls.timeZone" />
      <button type="submit" class="btn primary wide" [disabled]="saver.saving()">Create organization</button>
    </form>
    <p class="after">
      @if (session.organization()) {
        <a routerLink="/">Back to {{ session.organization()!.name }}</a>
      } @else {
        <button type="button" class="btn quiet small" (click)="session.logout()">Sign out</button>
      }
    </p>
  `,
  styleUrl: './_auth.scss',
})
export class Onboarding {
  private readonly api = inject(AuthApi);
  protected readonly session = inject(SessionStore);
  protected readonly currencies = CURRENCIES;
  protected readonly zones = timeZones();
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    industry: ['', Validators.maxLength(100)],
    currency: ['USD', Validators.required],
    timeZone: [this.zones[0].value, Validators.required],
  });
  protected readonly saver = createSaver(this.form);

  protected async submit(): Promise<void> {
    const value = this.form.getRawValue();
    const created = await this.saver.run(this.api.createOrganization({ ...value, industry: orNull(value.industry) }));
    if (created) this.session.startOver('/');
  }
}
