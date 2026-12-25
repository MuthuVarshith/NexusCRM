import type { RecordType } from '../../core/api/models';

/** The record a timeline, task or note belongs to. */
export interface RecordRef {
  type: Exclude<RecordType, 'Task'>;
  id: string;
  name: string;
}

export interface LinkIds {
  leadId: string | null;
  contactId: string | null;
  companyId: string | null;
  dealId: string | null;
}

export function linkIds(...records: (Pick<RecordRef, 'type' | 'id'> | null | undefined)[]): LinkIds {
  const idOf = (type: RecordRef['type']) => records.find((record) => record?.type === type)?.id ?? null;
  return { leadId: idOf('Lead'), contactId: idOf('Contact'), companyId: idOf('Company'), dealId: idOf('Deal') };
}

/** The API filter for everything linked to a record, for example `{ leadId: '…' }`. */
export function linkQuery(record: Pick<RecordRef, 'type' | 'id'>): Record<string, string> {
  return { [`${record.type.toLowerCase()}Id`]: record.id };
}

/** `datetime-local` inputs speak local time without a zone; the API speaks UTC. */
export function toLocalInput(value: string | Date | null): string {
  if (!value) return '';
  const date = new Date(value);
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
}

export function fromLocalInput(value: string | null): string | null {
  return value ? new Date(value).toISOString() : null;
}
