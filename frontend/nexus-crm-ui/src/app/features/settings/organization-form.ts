import { Component, effect, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { OrganizationApi } from '../../core/api/organization.api';
import { SessionStore } from '../../core/auth/session.store';
import { ToastService } from '../../core/services/toast.service';
import { CURRENCIES, timeZones } from '../../shared/forms/choices';
import { orNull, urlValidator } from '../../shared/forms/errors';
import { SelectField, TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { load } from '../../shared/ui/load';

@Component({
  selector: 'app-organization-form',
  imports: [ReactiveFormsModule, Icon, ResourceView, SelectField, TextField],
  template: `
    <app-resource [of]="organization" [rows]="5">
      <form [formGroup]="form" (ngSubmit)="save()">
        @if (saver.error()) {
          <p class="form-error" role="alert"><app-icon name="circle-alert" [size]="17" /> {{ saver.error() }}</p>
        }
        <app-text-field label="Name" [control]="form.controls.name" />
        <app-text-field label="Industry" [control]="form.controls.industry" />
        <app-text-field label="Website" type="url" [control]="form.controls.website" />
        <app-select-field
          label="Reporting currency"
          [options]="currencies"
          [control]="form.controls.currency"
          hint="It cannot change once deals exist."
        />
        <app-select-field
          label="Time zone"
          [options]="zones"
          [control]="form.controls.timeZone"
          hint="Decides when a day starts in reports and for due dates."
        />
        <button type="submit" class="btn primary" [disabled]="saver.saving()">Save changes</button>
      </form>
    </app-resource>
  `,
  styles: `
    form {
      max-width: 480px;
    }
    button {
      margin-top: 8px;
    }
  `,
})
export class OrganizationForm {
  private readonly api = inject(OrganizationApi);
  private readonly session = inject(SessionStore);
  private readonly toast = inject(ToastService);
  protected readonly currencies = CURRENCIES;
  protected readonly zones = timeZones(this.session.user()?.timeZone ?? undefined);
  protected readonly organization = load({ stream: () => this.api.current() });
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    industry: ['', Validators.maxLength(100)],
    website: ['', urlValidator],
    currency: ['', Validators.required],
    timeZone: ['', Validators.required],
  });
  protected readonly saver = createSaver(this.form);

  constructor() {
    effect(() => {
      if (!this.organization.hasValue()) return;
      const current = this.organization.value();
      this.form.reset({ ...current, industry: current.industry ?? '', website: current.website ?? '' });
    });
  }

  protected async save(): Promise<void> {
    const value = this.form.getRawValue();
    const version = this.organization.value()?.version ?? 0;
    const saved = await this.saver.run(
      this.api.update({ ...value, industry: orNull(value.industry), website: orNull(value.website), version }),
    );
    if (!saved) return;
    this.organization.set(saved.value);
    await this.session.refresh();
    this.toast.done('Settings saved.');
  }
}
