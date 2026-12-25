import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { CompaniesApi } from '../../core/api/customers.api';
import type { Company } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { addressGroup, addressValue } from '../../shared/forms/address';
import { orNull, phoneValidator, urlValidator } from '../../shared/forms/errors';
import { MemberField, TextField } from '../../shared/forms/fields';
import { FormDialog } from '../../shared/forms/form-dialog';
import { createSaver } from '../../shared/forms/save';

interface CompanyDialogData {
  company?: Company;
}

@Component({
  imports: [FormDialog, MemberField, TextField],
  template: `
    <app-form-dialog
      [title]="data.company ? 'Edit company' : 'New company'"
      [action]="data.company ? 'Save changes' : 'Create company'"
      [form]="form"
      [saving]="saver.saving()"
      [error]="saver.error()"
      (submitted)="save()"
    >
      <div class="form-grid">
        <app-text-field class="full" label="Name" [control]="form.controls.name" />
        <app-text-field label="Website" type="url" [control]="form.controls.website" />
        <app-text-field label="Industry" [control]="form.controls.industry" />
        <app-text-field label="Employees" type="number" [control]="form.controls.employeeCount" />
        <app-text-field [label]="'Annual revenue in ' + session.currency()" type="number" [control]="form.controls.annualRevenue" />
        <app-text-field label="Email" type="email" [control]="form.controls.email" />
        <app-text-field label="Phone" type="tel" [control]="form.controls.phone" />
        <app-member-field class="full" [control]="form.controls.ownerId" />
        <app-text-field class="full" label="Street" [control]="form.controls.address.controls.street" />
        <app-text-field label="City" [control]="form.controls.address.controls.city" />
        <app-text-field label="State or region" [control]="form.controls.address.controls.state" />
        <app-text-field label="Postal code" [control]="form.controls.address.controls.postalCode" />
        <app-text-field label="Country" [control]="form.controls.address.controls.country" />
        <app-text-field class="full" label="About" [rows]="3" [control]="form.controls.description" />
      </div>
    </app-form-dialog>
  `,
})
export class CompanyDialog {
  protected readonly data = inject<CompanyDialogData>(MAT_DIALOG_DATA);
  protected readonly session = inject(SessionStore);
  private readonly api = inject(CompaniesApi);
  private readonly ref = inject<MatDialogRef<CompanyDialog, Company>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly form = this.builder.group({
    name: [this.data.company?.name ?? '', [Validators.required, Validators.maxLength(200)]],
    website: [this.data.company?.website ?? '', urlValidator],
    industry: [this.data.company?.industry ?? '', Validators.maxLength(100)],
    employeeCount: this.builder.control<number | null>(this.data.company?.employeeCount ?? null, Validators.min(0)),
    annualRevenue: this.builder.control<number | null>(this.data.company?.annualRevenue ?? null, Validators.min(0)),
    email: [this.data.company?.email ?? '', Validators.email],
    phone: [this.data.company?.phone ?? '', phoneValidator],
    ownerId: this.builder.control<string | null>(
      this.data.company ? (this.data.company.owner?.id ?? null) : (this.session.user()?.id ?? null),
    ),
    description: [this.data.company?.description ?? '', Validators.maxLength(4000)],
    address: addressGroup(this.builder, this.data.company?.address),
  });
  protected readonly saver = createSaver(this.form);

  static open(dialog: MatDialog, data: CompanyDialogData = {}): Promise<Company | undefined> {
    return firstValueFrom(dialog.open<CompanyDialog, CompanyDialogData, Company>(CompanyDialog, { data, width: '640px' }).afterClosed());
  }

  protected async save(): Promise<void> {
    const value = this.form.getRawValue();
    const body = {
      ...value,
      website: orNull(value.website),
      industry: orNull(value.industry),
      email: orNull(value.email),
      phone: orNull(value.phone),
      description: orNull(value.description),
      address: addressValue(value.address),
      version: this.data.company?.version ?? 0,
    };
    const saved = await this.saver.run(this.data.company ? this.api.update(this.data.company.id, body) : this.api.create(body));
    if (saved) this.ref.close(saved.value);
  }
}
