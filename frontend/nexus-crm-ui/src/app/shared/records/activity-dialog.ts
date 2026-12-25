import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { firstValueFrom, Observable } from 'rxjs';
import { ActivitiesApi } from '../../core/api/engagement.api';
import type { Activity, ActivityType, Person } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { orNull } from '../forms/errors';
import { SelectField, TextField } from '../forms/fields';
import { FormDialog } from '../forms/form-dialog';
import { RecordField } from '../forms/record-field';
import { createSaver } from '../forms/save';
import { enumOptions } from '../ui/filters';
import { fromLocalInput, linkIds, RecordRef, toLocalInput } from './links';

interface ActivityDialogData {
  item?: Activity;
  record?: RecordRef;
  type?: ActivityType;
}

/** Logs or edits a call, meeting, email or other conversation. Notes are written directly in the timeline. */
@Component({
  imports: [FormDialog, TextField, SelectField, RecordField],
  template: `
    <app-form-dialog
      [title]="data.item ? 'Edit activity' : 'Log activity'"
      [action]="data.item ? 'Save changes' : 'Log activity'"
      [form]="form"
      [saving]="saver.saving()"
      [error]="saver.error()"
      (submitted)="save()"
    >
      <div class="form-grid">
        <app-select-field label="Type" [options]="types" [control]="form.controls.type" />
        <app-text-field label="When" type="datetime-local" [control]="form.controls.occurredAt" />
        <app-text-field class="full" label="Subject" [control]="form.controls.subject" />
        <app-text-field class="full" label="What was said or decided" [rows]="4" [control]="form.controls.details" />
        <app-text-field label="Duration in minutes" type="number" [control]="form.controls.durationMinutes" />
        @if (data.record) {
          <p class="muted">Linked to {{ data.record.name }}</p>
        } @else if (!data.item) {
          <app-select-field label="About a" [options]="kinds" [control]="form.controls.kind" />
          <app-record-field class="full" label="Record" [type]="form.controls.kind.value" [control]="form.controls.target" />
        }
      </div>
    </app-form-dialog>
  `,
})
export class ActivityDialog {
  protected readonly data = inject<ActivityDialogData>(MAT_DIALOG_DATA);
  private readonly api = inject(ActivitiesApi);
  private readonly session = inject(SessionStore);
  private readonly ref = inject<MatDialogRef<ActivityDialog, boolean>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly types = enumOptions(['Call', 'Meeting', 'Email', 'Interaction']);
  protected readonly kinds = enumOptions([
    ...(this.session.can('ViewOwnDeals', 'ViewAllDeals') ? ['Deal'] : []),
    ...(this.session.can('ViewOwnLeads', 'ViewAllLeads') ? ['Lead'] : []),
    ...(this.session.can('ViewCustomers') ? ['Contact', 'Company'] : []),
  ]);
  protected readonly form = this.builder.group({
    type: this.builder.control<ActivityType>((this.data.item?.type as ActivityType | undefined) ?? this.data.type ?? 'Call'),
    subject: [this.data.item?.subject ?? '', [Validators.required, Validators.maxLength(300)]],
    details: [this.data.item?.details ?? '', Validators.maxLength(8000)],
    occurredAt: [toLocalInput(this.data.item?.occurredAt ?? new Date()), Validators.required],
    durationMinutes: this.builder.control<number | null>(this.data.item?.durationMinutes ?? null, [
      Validators.min(1),
      Validators.max(1440),
    ]),
    kind: this.builder.control<RecordRef['type']>((this.kinds[0]?.value as RecordRef['type'] | undefined) ?? 'Contact'),
    target: this.builder.control<Person | null>(null),
  });
  protected readonly saver = createSaver(this.form);

  static open(dialog: MatDialog, data: ActivityDialogData = {}): Promise<boolean | undefined> {
    return firstValueFrom(dialog.open<ActivityDialog, ActivityDialogData, boolean>(ActivityDialog, { data, width: '580px' }).afterClosed());
  }

  constructor() {
    this.form.controls.kind.valueChanges.subscribe(() => this.form.controls.target.setValue(null));
  }

  protected async save(): Promise<void> {
    const { kind, target, ...value } = this.form.getRawValue();
    const links = this.data.item
      ? linkIds(...this.data.item.links.map((l) => ({ type: l.type as RecordRef['type'], id: l.id })))
      : linkIds(this.data.record ?? (target ? { type: kind, id: target.id } : null));
    const body = { ...value, details: orNull(value.details), occurredAt: fromLocalInput(value.occurredAt)!, ...links };
    const request: Observable<unknown> = this.data.item ? this.api.update(this.data.item.id, body) : this.api.create(body);
    if (await this.saver.run(request)) this.ref.close(true);
  }
}
