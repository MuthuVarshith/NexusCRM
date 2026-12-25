import { inject, Pipe, PipeTransform } from '@angular/core';
import { SessionStore } from '../../core/auth/session.store';

const formatters = new Map<string, Intl.NumberFormat>();

export function formatMoney(value: number, currency: string, compact = false): string {
  const key = `${currency}/${compact}`;
  let formatter = formatters.get(key);
  if (!formatter) {
    formatter = new Intl.NumberFormat(undefined, {
      style: 'currency',
      currency,
      maximumFractionDigits: compact ? 1 : 0,
      notation: compact ? 'compact' : 'standard',
    });
    formatters.set(key, formatter);
  }
  return formatter.format(value);
}

/** Uses the organization's currency unless another one is given. */
@Pipe({ name: 'money' })
export class MoneyPipe implements PipeTransform {
  private readonly session = inject(SessionStore);

  transform(value: number | null | undefined, currency?: string | null, style?: 'compact'): string {
    return value === null || value === undefined ? '' : formatMoney(value, currency ?? this.session.currency(), style === 'compact');
  }
}

const relative = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' });
const UNITS: [Intl.RelativeTimeFormatUnit, number][] = [
  ['year', 31_536_000],
  ['month', 2_592_000],
  ['week', 604_800],
  ['day', 86_400],
  ['hour', 3600],
  ['minute', 60],
];

export function timeAgo(value: string | Date, now = Date.now()): string {
  const seconds = (new Date(value).getTime() - now) / 1000;
  for (const [unit, size] of UNITS) {
    if (Math.abs(seconds) >= size) return relative.format(Math.round(seconds / size), unit);
  }
  return 'just now';
}

@Pipe({ name: 'ago' })
export class AgoPipe implements PipeTransform {
  transform = (value: string | null | undefined) => (value ? timeAgo(value) : '');
}
