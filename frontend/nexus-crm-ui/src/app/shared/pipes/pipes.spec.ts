import { formatMoney, timeAgo } from './format.pipes';
import { humanize, recordLink } from './labels';

describe('formatting', () => {
  it('writes enum names as words', () => {
    expect(humanize('EmailCampaign')).toBe('Email campaign');
    expect(humanize(null)).toBe('');
  });

  it('formats money in full and compact', () => {
    expect(formatMoney(1_250_000, 'USD')).toBe('$1,250,000');
    expect(formatMoney(1_250_000, 'USD', true)).toBe('$1.3M');
  });

  it('describes distance in time in both directions', () => {
    const now = Date.parse('2026-06-15T12:00:00Z');
    expect(timeAgo('2026-06-15T11:59:40Z', now)).toBe('just now');
    expect(timeAgo('2026-06-14T12:00:00Z', now)).toBe('yesterday');
    expect(timeAgo('2026-06-15T15:00:00Z', now)).toBe('in 3 hours');
  });

  it('links tasks to the list, since they have no page', () => {
    expect(recordLink('Task', '1')).toEqual(['/tasks']);
    expect(recordLink('Deal', '1')).toEqual(['/deals', '1']);
  });
});
