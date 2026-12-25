import { Component, computed, inject } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { firstValueFrom, Observable } from 'rxjs';
import { WorkflowsApi } from '../../core/api/insights.api';
import type {
  ConditionOperator,
  CrmEvent,
  TaskPriority,
  Workflow,
  WorkflowAction,
  WorkflowActionType,
  WorkflowCondition,
  WorkflowRecipient,
} from '../../core/api/models';
import { DirectoryService } from '../../core/services/directory.service';
import { orNull } from '../../shared/forms/errors';
import { MemberField, SelectField, TextField } from '../../shared/forms/fields';
import { FormDialog } from '../../shared/forms/form-dialog';
import { createSaver } from '../../shared/forms/save';
import { EVENT_LABELS } from '../../shared/pipes/labels';
import { enumOptions, Option } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { LEAD_SOURCES, LEAD_STATUSES } from '../leads/lead-choices';
import { OPERATOR_LABELS, takesValue } from './workflow-text';
import { load } from '../../shared/ui/load';

@Component({
  imports: [ReactiveFormsModule, FormDialog, Icon, MemberField, SelectField, TextField],
  templateUrl: './workflow-dialog.html',
  styles: `
    h3 {
      margin: 18px 0 8px;
      color: var(--brand);
    }
    .line {
      display: grid;
      grid-template-columns: 1fr 1fr 1fr auto;
      gap: 8px;
      align-items: start;
    }
    .line button {
      margin-top: 3px;
    }
    .action {
      padding-bottom: 6px;
    }
    .action + .action {
      padding-top: 14px;
      border-top: 1px solid var(--line);
    }
    .muted {
      margin-bottom: 8px;
      font-size: 0.875rem;
    }
    @media (max-width: 600px) {
      .line {
        grid-template-columns: 1fr;
      }
    }
  `,
})
export class WorkflowDialog {
  protected readonly existing = inject<Workflow | null>(MAT_DIALOG_DATA);
  private readonly api = inject(WorkflowsApi);
  private readonly ref = inject<MatDialogRef<WorkflowDialog, boolean>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  private readonly pipelines = toSignal(inject(DirectoryService).pipelines(), { initialValue: [] });

  protected readonly triggers: Option[] = Object.entries(EVENT_LABELS).map(([value, label]) => ({ value, label }));
  protected readonly operators: Option[] = Object.entries(OPERATOR_LABELS).map(([value, label]) => ({ value, label }));
  protected readonly priorities = enumOptions(['Low', 'Medium', 'High', 'Urgent']);
  protected readonly needsValue = takesValue;
  protected readonly actionTypes: Option[] = [
    { value: 'AssignOwner', label: 'Assign an owner' },
    { value: 'CreateTask', label: 'Create a task' },
    { value: 'Notify', label: 'Send a notification' },
  ];

  protected readonly form = this.builder.group({
    name: [this.existing?.name ?? '', [Validators.required, Validators.maxLength(150)]],
    description: [this.existing?.description ?? '', Validators.maxLength(500)],
    trigger: this.builder.control<CrmEvent>(this.existing?.trigger ?? 'LeadCreated'),
    conditions: this.builder.array((this.existing?.conditions ?? []).map((condition) => this.conditionGroup(condition))),
    actions: this.builder.array((this.existing?.actions ?? [undefined]).map((action) => this.actionGroup(action))),
  });
  protected readonly saver = createSaver(this.form);

  private readonly trigger = toSignal(this.form.controls.trigger.valueChanges, { initialValue: this.form.controls.trigger.value });
  private readonly available = load({ stream: () => this.api.triggers(), defaultValue: [] });
  protected readonly fields = computed(() => {
    const triggers = this.available.hasValue() ? this.available.value() : [];
    return enumOptions(triggers.find((t) => t.trigger === this.trigger())?.fields ?? []);
  });

  static open(dialog: MatDialog, workflow?: Workflow): Promise<boolean | undefined> {
    const data = workflow ?? null;
    return firstValueFrom(dialog.open<WorkflowDialog, Workflow | null, boolean>(WorkflowDialog, { data, width: '720px' }).afterClosed());
  }

  constructor() {
    // Conditions name fields of the triggering record, so they do not survive a change of trigger.
    this.form.controls.trigger.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.conditions.clear());
  }

  protected get conditions() {
    return this.form.controls.conditions;
  }

  protected get actions() {
    return this.form.controls.actions;
  }

  protected addCondition(): void {
    this.conditions.push(this.conditionGroup());
  }

  protected addAction(): void {
    this.actions.push(this.actionGroup());
  }

  protected recipients(type: WorkflowActionType): Option[] {
    const all: Option[] = [
      { value: 'RecordOwner', label: 'The owner' },
      { value: 'SalesManagers', label: 'All sales managers' },
      { value: 'LeastBusyRepresentative', label: 'The least busy representative' },
      { value: 'SpecificUser', label: 'A specific person' },
    ];
    return type === 'AssignOwner' ? all.slice(2) : all;
  }

  /** Fields with fixed values offer them; the rest take free text. */
  protected choices(field: string): Option[] | null {
    const isLead = this.trigger().startsWith('Lead');
    if (field === 'Status') return enumOptions(isLead ? LEAD_STATUSES : ['Open', 'Won', 'Lost']);
    if (field === 'Source') return enumOptions(LEAD_SOURCES);
    if (field === 'Priority') return this.priorities;
    if (field === 'Stage') {
      const names = new Set(this.pipelines().flatMap((pipeline) => pipeline.stages.map((stage) => stage.name)));
      return [...names].map((name) => ({ value: name, label: name }));
    }
    return null;
  }

  protected async save(): Promise<void> {
    const value = this.form.getRawValue();
    const body = {
      ...value,
      description: orNull(value.description),
      conditions: value.conditions.map((c) => ({ ...c, value: takesValue(c.operator) ? c.value : null })),
      actions: value.actions.map((a) => ({
        ...a,
        message: a.type === 'AssignOwner' ? null : orNull(a.message),
        userId: a.recipient === 'SpecificUser' ? a.userId : null,
      })),
      isActive: this.existing?.isActive ?? true,
    };
    const request: Observable<unknown> = this.existing ? this.api.update(this.existing.id, body) : this.api.create(body);
    if (await this.saver.run(request)) this.ref.close(true);
  }

  private conditionGroup(condition?: WorkflowCondition) {
    return this.builder.group({
      field: [condition?.field ?? '', Validators.required],
      operator: this.builder.control<ConditionOperator>(condition?.operator ?? 'Equals'),
      value: [condition?.value ?? ''],
    });
  }

  private actionGroup(action?: WorkflowAction) {
    const group = this.builder.group({
      type: this.builder.control<WorkflowActionType>(action?.type ?? 'CreateTask'),
      recipient: this.builder.control<WorkflowRecipient>(action?.recipient ?? 'RecordOwner'),
      userId: this.builder.control<string | null>(action?.userId ?? null),
      message: [action?.message ?? '', Validators.maxLength(150)],
      priority: this.builder.control<TaskPriority>(action?.priority ?? 'Medium'),
      dueInHours: [action?.dueInHours ?? 24, [Validators.required, Validators.min(1), Validators.max(8760)]],
    });
    group.controls.type.valueChanges.subscribe((type) => {
      if (!this.recipients(type).some((option) => option.value === group.controls.recipient.value)) {
        group.controls.recipient.setValue('LeastBusyRepresentative');
      }
    });
    return group;
  }
}
