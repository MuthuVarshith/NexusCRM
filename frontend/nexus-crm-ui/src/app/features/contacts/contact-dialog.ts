import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { ContactsApi } from '../../core/api/customers.api';
import type { Contact, DuplicateMatch, Person } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { addressGroup, addressValue } from '../../shared/forms/address';
import { orNull, phoneValidator } from '../../shared/forms/errors';
import { MemberField, TextField } from '../../shared/forms/fields';
import { FormDialog } from '../../shared/forms/form-dialog';
import { RecordField } from '../../shared/forms/record-field';
import { createSaver } from '../../shared/forms/save';
import { DuplicateNotice } from '../../shared/records/duplicate-notice';

interface ContactDialogData {
  contact?: Contact;
  company?: Person;
}

@Component({
  imports: [DuplicateNotice, FormDialog, MemberField, RecordField, TextField],
  template: `
    <app-form-dialog
      [title]="data.contact ? 'Edit contact' : 'New contact'"
      [action]="data.contact ? 'Save changes' : 'Create contact'"
      [form]="form"
      [saving]="saver.saving()"
      [error]="saver.error()"
      (submitted)="save(false)"
    >
      <app-duplicate-notice [matches]="duplicates()" (accepted)="save(true)" />
      <div class="form-grid">
        <app-text-field label="First name" [control]="form.controls.firstName" />
        <app-text-field label="Last name" [control]="form.controls.lastName" />
        <app-text-field label="Email" type="email" [control]="form.controls.email" />
        <app-text-field label="Phone" type="tel" [control]="form.controls.phone" />
        <app-record-field label="Company" type="Company" [control]="form.controls.company" />
        <app-text-field label="Job title" [control]="form.controls.jobTitle" />
        <app-member-field [control]="form.controls.ownerId" />
        <app-text-field label="Tags" hint="Separate with commas" [control]="form.controls.tags" />
        <app-text-field class="full" label="Street" [control]="form.controls.address.controls.street" />
        <app-text-field label="City" [control]="form.controls.address.controls.city" />
        <app-text-field label="State or region" [control]="form.controls.address.controls.state" />
        <app-text-field label="Postal code" [control]="form.controls.address.controls.postalCode" />
        <app-text-field label="Country" [control]="form.controls.address.controls.country" />
      </div>
    </app-form-dialog>
  `,
})
export class ContactDialog {
  protected readonly data = inject<ContactDialogData>(MAT_DIALOG_DATA);
  private readonly api = inject(ContactsApi);
  private readonly ref = inject<MatDialogRef<ContactDialog, Contact>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly duplicates = signal<DuplicateMatch[] | null>(null);
  protected readonly form = this.builder.group({
    firstName: [this.data.contact?.firstName ?? '', [Validators.required, Validators.maxLength(100)]],
    lastName: [this.data.contact?.lastName ?? '', [Validators.required, Validators.maxLength(100)]],
    email: [this.data.contact?.email ?? '', [Validators.email, Validators.maxLength(256)]],
    phone: [this.data.contact?.phone ?? '', phoneValidator],
    jobTitle: [this.data.contact?.jobTitle ?? '', Validators.maxLength(150)],
    company: this.builder.control<Person | null>(this.data.contact?.company ?? this.data.company ?? null),
    ownerId: this.builder.control<string | null>(
      this.data.contact ? (this.data.contact.owner?.id ?? null) : (inject(SessionStore).user()?.id ?? null),
    ),
    tags: [this.data.contact?.tags.join(', ') ?? ''],
    address: addressGroup(this.builder, this.data.contact?.address),
  });
  protected readonly saver = createSaver(this.form);

  static open(dialog: MatDialog, data: ContactDialogData = {}): Promise<Contact | undefined> {
    return firstValueFrom(dialog.open<ContactDialog, ContactDialogData, Contact>(ContactDialog, { data, width: '640px' }).afterClosed());
  }

  protected async save(allowDuplicate: boolean): Promise<void> {
    const { company, tags, address, ...value } = this.form.getRawValue();
    const body = {
      ...value,
      email: orNull(value.email),
      phone: orNull(value.phone),
      jobTitle: orNull(value.jobTitle),
      companyId: company?.id ?? null,
      address: addressValue(address),
      tags: tags
        .split(',')
        .map((tag) => tag.trim())
        .filter(Boolean),
      allowDuplicate,
      version: this.data.contact?.version ?? 0,
    };
    this.duplicates.set(null);
    const saved = await this.saver.run(
      this.data.contact ? this.api.update(this.data.contact.id, body) : this.api.create(body),
      (problem) => {
        if (problem.code !== 'duplicate' || !Array.isArray(problem.details)) return false;
        this.duplicates.set(problem.details as DuplicateMatch[]);
        return true;
      },
    );
    if (saved) this.ref.close(saved.value);
  }
}
