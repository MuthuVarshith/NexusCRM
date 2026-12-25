import type { Option } from '../ui/filters';

const currencyNames = new Intl.DisplayNames(undefined, { type: 'currency' });

export const CURRENCIES: Option[] = Intl.supportedValuesOf('currency').map((code) => ({
  value: code,
  label: `${code}, ${currencyNames.of(code) ?? code}`,
}));

/** The browser's own zone first, because it is nearly always the right answer. */
export function timeZones(current?: string): Option[] {
  const own = Intl.DateTimeFormat().resolvedOptions().timeZone;
  return [...new Set([...(current ? [current] : []), own, 'UTC', ...Intl.supportedValuesOf('timeZone')])].map((zone) => ({
    value: zone,
    label: zone.replaceAll('_', ' '),
  }));
}
