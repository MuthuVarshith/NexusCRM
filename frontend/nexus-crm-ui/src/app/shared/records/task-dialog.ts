import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { TasksApi } from '../../core/api/engagement.api';
import type { Person, Task, TaskPriority } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { orNull } from '../forms/errors';
import { MemberField, SelectField, TextField } from '../forms/fields';
import { FormDialog } from '../forms/form-dialog';
import { RecordField } from '../forms/record-field';
import { createSaver } from '../forms/save';
import { enumOptions } from '../ui/filters';
import { fromLocalInput, linkIds, RecordRef, toLocalInput } from './links';

interface TaskDialogData {
  task?: Task;
  record?: RecordRef;
}

@Component({
  imports: [FormDialog, TextField, SelectField, MemberField, RecordField],
  template: `
    <app-form-dialog
      [title]="data.task ? 'Edit task' : 'New task'"
      [action]="data.task ? 'Save changes' : 'Create task'"
      [form]="form"
      [saving]="saver.saving()"
      [error]="saver.error()"
      (submitted)="save()"
    >
      <div class="form-grid">
        <app-text-field class="full" label="What needs to be done" [control]="form.controls.title" />
        <app-text-field label="Due" type="datetime-local" [control]="form.controls.dueAt" />
        <app-text-field label="Remind me at" type="datetime-local" [control]="form.controls.reminderAt" />
        <app-select-field label="Priority" [options]="priorities" [control]="form.controls.priority" />
        <app-member-field label="Assigned to" [control]="form.controls.assigneeId" />
        @if (data.record) {
          <p class="full muted">Linked to {{ data.record.name }}</p>
        } @else {
          @if (canSeeDeals) {
            <app-record-field label="Deal" type="Deal" [control]="form.controls.deal" />
          }
          @if (canSeeLeads) {
            <app-record-field label="Lead" type="Lead" [control]="form.controls.lead" />
          }
          @if (canSeeCustomers) {
            <app-record-field label="Contact" type="Contact" [control]="form.controls.contact" />
            <app-record-field label="Company" type="Company" [control]="form.controls.company" />
          }
        }
        <app-text-field class="full" label="Details" [rows]="3" [control]="form.controls.description" />
      </div>
    </app-form-dialog>
  `,
})
export class TaskDialog {
  protected readonly data = inject<TaskDialogData>(MAT_DIALOG_DATA);
  private readonly api = inject(TasksApi);
  private readonly session = inject(SessionStore);
  private readonly ref = inject<MatDialogRef<TaskDialog, Task>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly priorities = enumOptions(['Low', 'Medium', 'High', 'Urgent']);
  protected readonly canSeeDeals = this.session.can('ViewOwnDeals', 'ViewAllDeals');
  protected readonly canSeeLeads = this.session.can('ViewOwnLeads', 'ViewAllLeads');
  protected readonly canSeeCustomers = this.session.can('ViewCustomers');
  protected readonly form = this.builder.group({
    title: [this.data.task?.title ?? '', [Validators.required, Validators.maxLength(300)]],
    description: [this.data.task?.description ?? '', Validators.maxLength(4000)],
    priority: this.builder.control<TaskPriority>(this.data.task?.priority ?? 'Medium'),
    dueAt: [toLocalInput(this.data.task?.dueAt ?? null)],
    reminderAt: [toLocalInput(this.data.task?.reminderAt ?? null)],
    assigneeId: this.builder.control<string | null>(
      this.data.task ? (this.data.task.assignee?.id ?? null) : (this.session.user()?.id ?? null),
    ),
    lead: this.linked('Lead'),
    contact: this.linked('Contact'),
    company: this.linked('Company'),
    deal: this.linked('Deal'),
  });
  protected readonly saver = createSaver(this.form);

  static open(dialog: MatDialog, data: TaskDialogData = {}): Promise<Task | undefined> {
    return firstValueFrom(dialog.open<TaskDialog, TaskDialogData, Task>(TaskDialog, { data, width: '620px' }).afterClosed());
  }

  protected async save(): Promise<void> {
    const { lead, contact, company, deal, ...value } = this.form.getRawValue();
    const link = (type: RecordRef['type'], person: Person | null) => (person ? { type, id: person.id } : null);
    const body = {
      ...value,
      description: orNull(value.description),
      dueAt: fromLocalInput(value.dueAt),
      reminderAt: fromLocalInput(value.reminderAt),
      ...linkIds(this.data.record, link('Lead', lead), link('Contact', contact), link('Company', company), link('Deal', deal)),
      version: this.data.task?.version ?? 0,
    };
    const saved = await this.saver.run(this.data.task ? this.api.update(this.data.task.id, body) : this.api.create(body));
    if (saved) this.ref.close(saved.value);
  }

  private linked(type: RecordRef['type']) {
    const link = this.data.task?.links.find((l) => l.type === type);
    return this.builder.control<Person | null>(link ? { id: link.id, name: link.name } : null);
  }
}
