import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { LeadsApi } from '../../core/api/leads.api';
import type { ConvertLeadResult, Lead, Person } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { orNull } from '../../shared/forms/errors';
import { TextField } from '../../shared/forms/fields';
import { FormDialog } from '../../shared/forms/form-dialog';
import { RecordField } from '../../shared/forms/record-field';
import { createSaver } from '../../shared/forms/save';

@Component({
  imports: [ReactiveFormsModule, MatCheckboxModule, FormDialog, RecordField, TextField],
  template: `
    <app-form-dialog
      title="Convert lead"
      action="Convert lead"
      [form]="form"
      [saving]="saver.saving()"
      [error]="saver.error()"
      (submitted)="save()"
    >
      <div [formGroup]="form">
        <p class="intro" tabindex="-1" cdkFocusInitial>
          {{ lead.firstName }} {{ lead.lastName }} becomes a contact. Notes, activities and open tasks move along.
        </p>
        <app-record-field label="Use an existing contact instead (optional)" type="Contact" [control]="form.controls.contact" />
        <app-record-field label="Existing company (optional)" type="Company" [control]="form.controls.company" />
        @if (lead.companyName && !form.controls.company.value) {
          <mat-checkbox formControlName="createCompany">Create the company “{{ lead.companyName }}”</mat-checkbox>
        }
        @if (canCreateDeal) {
          <mat-checkbox formControlName="createDeal">Create a deal</mat-checkbox>
          @if (value().createDeal) {
            <div class="form-grid">
              <app-text-field class="full" label="Deal name" [control]="form.controls.dealName" />
              <app-text-field [label]="'Value in ' + session.currency()" type="number" [control]="form.controls.dealValue" />
              <app-text-field label="Expected close date" type="date" [control]="form.controls.expectedCloseDate" />
            </div>
          }
        }
      </div>
    </app-form-dialog>
  `,
  styles: `
    .intro {
      outline: none;
      margin-bottom: 16px;
    }
    mat-checkbox {
      display: block;
    }
  `,
})
export class ConvertDialog {
  protected readonly lead = inject<Lead>(MAT_DIALOG_DATA);
  protected readonly session = inject(SessionStore);
  private readonly api = inject(LeadsApi);
  private readonly ref = inject<MatDialogRef<ConvertDialog, ConvertLeadResult>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly canCreateDeal = this.session.can('CreateDeal');
  protected readonly form = this.builder.group({
    contact: this.builder.control<Person | null>(null),
    company: this.builder.control<Person | null>(null),
    createCompany: [!!this.lead.companyName],
    createDeal: [this.canCreateDeal],
    dealName: [`${this.lead.companyName ?? `${this.lead.firstName} ${this.lead.lastName}`} deal`, Validators.maxLength(200)],
    dealValue: [0, Validators.min(0)],
    expectedCloseDate: [''],
  });
  protected readonly value = toSignal(this.form.valueChanges, { initialValue: this.form.value });
  protected readonly saver = createSaver(this.form);

  protected async save(): Promise<void> {
    const { contact, company, ...value } = this.form.getRawValue();
    const result = await this.saver.run(
      this.api.convert(this.lead.id, {
        existingContactId: contact?.id ?? null,
        existingCompanyId: company?.id ?? null,
        createCompany: value.createCompany && !company && !!this.lead.companyName,
        createDeal: value.createDeal,
        dealName: value.createDeal ? orNull(value.dealName) : null,
        dealValue: value.dealValue ?? 0,
        expectedCloseDate: orNull(value.expectedCloseDate),
        version: this.lead.version,
      }),
    );
    if (result) this.ref.close(result.value);
  }
}
