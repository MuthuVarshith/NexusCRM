import { Pipe, PipeTransform } from '@angular/core';
import type { CrmEvent, LeadStatus, RecordType, TaskPriority } from '../../core/api/models';

/** `ColdCall` becomes `Cold call`. The API's enum names are chosen to read well this way. */
export function humanize(value: string | null | undefined): string {
  if (!value) return '';
  const words = value.replace(/([a-z0-9])([A-Z])/g, '$1 $2').toLowerCase();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

@Pipe({ name: 'humanize' })
export class HumanizePipe implements PipeTransform {
  transform = humanize;
}

export const EVENT_LABELS: Record<CrmEvent, string> = {
  LeadCreated: 'A lead is created',
  LeadAssigned: 'A lead is assigned',
  LeadStatusChanged: 'A lead changes status',
  DealCreated: 'A deal is created',
  DealStageChanged: 'A deal moves to another stage',
  DealWon: 'A deal is won',
  DealLost: 'A deal is lost',
  TaskOverdue: 'A task becomes overdue',
  TaskCompleted: 'A task is completed',
};

export type Tone = 'neutral' | 'brand' | 'signal' | 'danger' | 'info';

export const LEAD_STATUS_TONES: Record<LeadStatus, Tone> = {
  New: 'info',
  Contacted: 'signal',
  Qualified: 'brand',
  Unqualified: 'neutral',
  Converted: 'brand',
};

export const PRIORITY_TONES: Record<TaskPriority, Tone> = {
  Low: 'neutral',
  Medium: 'info',
  High: 'signal',
  Urgent: 'danger',
};

const RECORD_PATHS: Record<RecordType, string> = {
  Lead: '/leads',
  Contact: '/contacts',
  Company: '/companies',
  Deal: '/deals',
  Task: '/tasks',
};

/** Where to see a record. Tasks have no page of their own and open on the task list. */
export function recordLink(type: RecordType, id: string): string[] {
  return type === 'Task' ? ['/tasks'] : [RECORD_PATHS[type], id];
}
