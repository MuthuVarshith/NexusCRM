import type { ConditionOperator, MemberOption, SaveWorkflow, WorkflowAction, WorkflowRecipient } from '../../core/api/models';
import { humanize } from '../../shared/pipes/labels';

export const OPERATOR_LABELS: Record<ConditionOperator, string> = {
  Equals: 'is',
  NotEquals: 'is not',
  Contains: 'contains',
  GreaterThan: 'is more than',
  LessThan: 'is less than',
  IsEmpty: 'is empty',
  IsNotEmpty: 'is filled in',
};

const RECIPIENTS: Record<Exclude<WorkflowRecipient, 'SpecificUser'>, string> = {
  RecordOwner: 'the owner',
  SalesManagers: 'the sales managers',
  LeastBusyRepresentative: 'the least busy representative',
};

export const takesValue = (operator: ConditionOperator) => operator !== 'IsEmpty' && operator !== 'IsNotEmpty';

/** The conditions as one sentence, or null when the workflow always runs. */
export function describeConditions(workflow: Pick<SaveWorkflow, 'conditions'>): string | null {
  if (!workflow.conditions.length) return null;
  return workflow.conditions
    .map(
      (c) =>
        `${humanize(c.field).toLowerCase()} ${OPERATOR_LABELS[c.operator]}${takesValue(c.operator) ? ` ${/^[A-Z][a-z]+[A-Z]/.test(c.value ?? '') ? humanize(c.value) : c.value}` : ''}`,
    )
    .join(' and ');
}

export function describeAction(action: WorkflowAction, members: MemberOption[]): string {
  const who =
    action.recipient === 'SpecificUser'
      ? (members.find((m) => m.id === action.userId)?.name ?? 'a former member')
      : RECIPIENTS[action.recipient];
  switch (action.type) {
    case 'AssignOwner':
      return `Assign it to ${who}`;
    case 'CreateTask':
      return `Give ${who} the task “${action.message}”, due after ${action.dueInHours} ${action.dueInHours === 1 ? 'hour' : 'hours'}`;
    case 'Notify':
      return `Notify ${who}: “${action.message}”`;
  }
}
