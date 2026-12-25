import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { InsightsApi } from '../../core/api/insights.api';
import { SessionStore } from '../../core/auth/session.store';
import { BarList } from '../../shared/charts/bar-list';
import { ColumnChart } from '../../shared/charts/column-chart';
import { Ribbon } from '../../shared/charts/ribbon';
import { formatMoney, MoneyPipe } from '../../shared/pipes/format.pipes';
import { TaskList } from '../../shared/records/task-list';
import { TimelineList } from '../../shared/records/timeline-list';
import { EmptyState, PageHeader } from '../../shared/ui/bits';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { load } from '../../shared/ui/load';

type Range = 'Today' | 'Week' | 'Month' | 'Quarter' | 'Custom';

const dayFormat = new Intl.DateTimeFormat(undefined, { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });
const monthFormat = new Intl.DateTimeFormat(undefined, { month: 'short', year: '2-digit', timeZone: 'UTC' });

/** `2026-05-01` to `2026-05-31` in words. Dates without a time are read as UTC so that no zone shifts them. */
export function periodText(first: string, last: string): string {
  return first === last ? dayFormat.format(new Date(first)) : dayFormat.formatRange(new Date(first), new Date(last));
}

@Component({
  imports: [RouterLink, BarList, ColumnChart, EmptyState, Icon, MoneyPipe, PageHeader, ResourceView, Ribbon, TaskList, TimelineList],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',
})
export class DashboardPage {
  private readonly api = inject(InsightsApi);
  private readonly session = inject(SessionStore);
  protected readonly seesDeals = this.session.can('ViewOwnDeals', 'ViewAllDeals');
  protected readonly greeting = `Hello, ${this.session.user()?.firstName ?? ''}`;
  protected readonly ranges: { value: Range; label: string }[] = [
    { value: 'Today', label: 'Today' },
    { value: 'Week', label: 'Week' },
    { value: 'Month', label: 'Month' },
    { value: 'Quarter', label: 'Quarter' },
    { value: 'Custom', label: 'Custom' },
  ];
  protected readonly range = signal<Range>('Month');
  protected readonly from = signal('');
  protected readonly to = signal('');
  private fresh = false;

  private readonly query = computed(() => {
    const custom = this.range() === 'Custom';
    // An unfinished custom range keeps showing what is on screen.
    if (custom && !(this.from() && this.to())) return undefined;
    return { range: this.range(), from: custom ? this.from() : null, to: custom ? this.to() : null };
  });
  private lastQuery: { range: Range; from: string | null; to: string | null } = { range: 'Month', from: null, to: null };

  protected readonly data = load({
    params: () => (this.lastQuery = this.query() ?? this.lastQuery),
    stream: ({ params }) => {
      const refresh = this.fresh || null;
      this.fresh = false;
      return this.api.dashboard({ ...params, refresh });
    },
  });

  private readonly value = computed(() => (this.data.hasValue() ? this.data.value() : null));
  protected readonly period = computed(() => {
    const d = this.value();
    return d ? periodText(d.firstDay, d.lastDay) : ' ';
  });
  protected readonly stages = computed(() =>
    (this.value()?.pipeline ?? []).map((s) => ({ label: s.stage, value: s.value, count: s.deals })),
  );
  protected readonly revenue = computed(() =>
    (this.value()?.monthlyRevenue ?? []).map((m) => ({
      label: monthFormat.format(new Date(m.month)),
      value: m.value,
      note: `${m.count} won`,
    })),
  );
  protected readonly people = computed(() =>
    (this.value()?.representatives ?? []).map((r) => ({ label: r.name, value: r.wonValue, note: `${r.wonDeals} won` })),
  );
  protected readonly money = computed(() => {
    const currency = this.value()?.currency ?? this.session.currency();
    return (value: number, compact: boolean) => formatMoney(value, currency, compact);
  });
  protected readonly figures = computed(() => {
    const d = this.value();
    if (!d) return [];
    const t = d.totals;
    const all = [
      {
        label: 'New leads',
        value: String(t.newLeads),
        note: `${t.totalLeads} in total`,
        link: '/leads',
        query: { sort: '-createdAt' },
        show: this.session.can('ViewOwnLeads', 'ViewAllLeads'),
      },
      {
        label: 'Qualified leads',
        value: String(t.qualifiedLeads),
        note: `${t.convertedLeads} converted`,
        link: '/leads',
        query: { status: 'Qualified' },
        show: this.session.can('ViewOwnLeads', 'ViewAllLeads'),
      },
      {
        label: 'Lead conversion',
        value: `${t.leadConversionRate}%`,
        note: 'of leads created in the period',
        link: '/leads',
        query: { status: 'Converted' },
        show: this.session.can('ViewOwnLeads', 'ViewAllLeads'),
      },
      {
        label: 'Won',
        value: formatMoney(t.wonValue, d.currency, true),
        note: `${t.wonDeals} won, ${t.lostDeals} lost`,
        link: '/deals',
        query: { status: 'Won' },
        show: this.session.can('ViewOwnDeals', 'ViewAllDeals'),
      },
      {
        label: 'Win rate',
        value: `${t.winRate}%`,
        note: 'of deals closed in the period',
        link: '/deals',
        query: { status: 'Lost' },
        show: this.session.can('ViewOwnDeals', 'ViewAllDeals'),
      },
      {
        label: 'Customers',
        value: String(t.totalCompanies),
        note: `${t.totalContacts} contacts`,
        link: '/companies',
        query: {},
        show: this.session.can('ViewCustomers'),
      },
    ];
    return all.filter((figure) => figure.show);
  });

  protected refresh(): void {
    this.fresh = true;
    this.data.reload();
  }
}
