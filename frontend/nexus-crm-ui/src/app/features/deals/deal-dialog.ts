import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { DealsApi } from '../../core/api/deals.api';
import type { Deal, Person } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { DirectoryService } from '../../core/services/directory.service';
import { CURRENCIES } from '../../shared/forms/choices';
import { orNull } from '../../shared/forms/errors';
import { MemberField, SelectField, TextField } from '../../shared/forms/fields';
import { FormDialog } from '../../shared/forms/form-dialog';
import { RecordField } from '../../shared/forms/record-field';
import { createSaver } from '../../shared/forms/save';

interface DealDialogData {
  deal?: Deal;
  contact?: Person;
  company?: Person;
  stageId?: string;
}

@Component({
  imports: [FormDialog, MemberField, RecordField, SelectField, TextField],
  template: `
    <app-form-dialog
      [title]="data.deal ? 'Edit deal' : 'New deal'"
      [action]="data.deal ? 'Save changes' : 'Create deal'"
      [form]="form"
      [saving]="saver.saving()"
      [error]="saver.error()"
      (submitted)="save()"
    >
      <div class="form-grid">
        <app-text-field class="full" label="Name" [control]="form.controls.name" />
        @if (session.can('ViewCustomers')) {
          <app-record-field label="Company" type="Company" [control]="form.controls.company" />
          <app-record-field label="Contact" type="Contact" [control]="form.controls.contact" />
        }
        <app-text-field label="Value" type="number" step="0.01" [control]="form.controls.value" />
        <app-select-field label="Currency" [options]="currencies" [control]="form.controls.currency" />
        @if (isForeign()) {
          <app-text-field
            class="full"
            type="number"
            step="any"
            [label]="session.currency() + ' for one ' + form.controls.currency.value"
            hint="The rate you agreed on. Reports use it to add this deal up."
            [control]="form.controls.exchangeRate"
          />
        }
        <app-text-field label="Expected close date" type="date" [control]="form.controls.expectedCloseDate" />
        @if (data.deal) {
          <app-text-field label="Probability in %" type="number" [control]="form.controls.probability" />
        } @else {
          <app-select-field
            label="Stage"
            [options]="stages()"
            [empty]="data.stageId ? null : 'First stage'"
            [control]="form.controls.stageId"
          />
        }
        @if (!data.deal && session.can('AssignDeal')) {
          <app-member-field class="full" [control]="form.controls.ownerId" />
        }
        <app-text-field class="full" label="Description" [rows]="3" [control]="form.controls.description" />
      </div>
    </app-form-dialog>
  `,
})
export class DealDialog {
  protected readonly data = inject<DealDialogData>(MAT_DIALOG_DATA);
  protected readonly session = inject(SessionStore);
  private readonly api = inject(DealsApi);
  private readonly ref = inject<MatDialogRef<DealDialog, Deal>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly currencies = CURRENCIES;
  private readonly pipelines = toSignal(inject(DirectoryService).pipelines(), { initialValue: [] });
  protected readonly stages = computed(() =>
    this.pipelines().flatMap((pipeline, _i, all) =>
      pipeline.stages
        .filter((stage) => stage.kind === 'Open')
        .map((stage) => ({ value: stage.id, label: all.length > 1 ? `${pipeline.name}: ${stage.name}` : stage.name })),
    ),
  );
  protected readonly form = this.builder.group({
    name: [this.data.deal?.name ?? '', [Validators.required, Validators.maxLength(200)]],
    company: this.builder.control<Person | null>(this.data.deal?.company ?? this.data.company ?? null),
    contact: this.builder.control<Person | null>(this.data.deal?.contact ?? this.data.contact ?? null),
    value: this.builder.control<number | null>(this.data.deal?.value ?? null, [Validators.required, Validators.min(0)]),
    currency: [this.data.deal?.currency ?? this.session.currency(), Validators.required],
    exchangeRate: this.builder.control<number | null>(this.data.deal?.exchangeRate ?? null, Validators.min(0.000001)),
    probability: this.builder.control<number | null>(this.data.deal?.probability ?? null, [Validators.min(0), Validators.max(100)]),
    expectedCloseDate: [this.data.deal?.expectedCloseDate ?? ''],
    ownerId: this.builder.control<string | null>(this.data.deal?.owner?.id ?? this.session.user()?.id ?? null),
    stageId: this.builder.control<string | null>(this.data.deal?.stage.id ?? this.data.stageId ?? null),
    description: [this.data.deal?.description ?? '', Validators.maxLength(4000)],
  });
  private readonly currency = toSignal(this.form.controls.currency.valueChanges, { initialValue: this.form.controls.currency.value });
  protected readonly isForeign = computed(() => this.currency() !== this.session.currency());
  protected readonly saver = createSaver(this.form);

  static open(dialog: MatDialog, data: DealDialogData = {}): Promise<Deal | undefined> {
    return firstValueFrom(dialog.open<DealDialog, DealDialogData, Deal>(DealDialog, { data, width: '640px' }).afterClosed());
  }

  protected async save(): Promise<void> {
    const { company, contact, ...value } = this.form.getRawValue();
    const body = {
      ...value,
      value: value.value ?? 0,
      companyId: company?.id ?? null,
      contactId: contact?.id ?? null,
      exchangeRate: this.isForeign() ? value.exchangeRate : null,
      expectedCloseDate: orNull(value.expectedCloseDate),
      description: orNull(value.description),
      version: this.data.deal?.version ?? 0,
    };
    const saved = await this.saver.run(this.data.deal ? this.api.update(this.data.deal.id, body) : this.api.create(body));
    if (saved) this.ref.close(saved.value);
  }
}
