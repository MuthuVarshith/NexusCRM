import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, map, of } from 'rxjs';
import { exportUrl } from '../../core/api/http';
import { InsightsApi } from '../../core/api/insights.api';
import type { ReportColumn, ReportKind } from '../../core/api/models';
import { OrganizationApi } from '../../core/api/organization.api';
import { SessionStore } from '../../core/auth/session.store';
import { BarList } from '../../shared/charts/bar-list';
import { ColumnChart } from '../../shared/charts/column-chart';
import { formatMoney } from '../../shared/pipes/format.pipes';
import { EmptyState, PageHeader } from '../../shared/ui/bits';
import { Filter, Option } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { periodText } from '../dashboard/dashboard';
import { load } from '../../shared/ui/load';

const KINDS: { value: ReportKind; label: string }[] = [
  { value: 'Leads', label: 'Lead generation' },
  { value: 'LeadConversion', label: 'Lead conversion' },
  { value: 'Revenue', label: 'Revenue' },
  { value: 'Deals', label: 'Deals' },
  { value: 'Sales', label: 'Sales performance' },
  { value: 'Pipeline', label: 'Pipeline' },
  { value: 'Activities', label: 'Activities' },
  { value: 'Tasks', label: 'Task completion' },
];

/** A cell as people read it. The API sends plain numbers and says what each column means. */
export function cellText(cell: string | number, column: ReportColumn, currency: string): string {
  if (typeof cell === 'string') return cell;
  if (column.type === 'Money') return formatMoney(cell, currency);
  return column.type === 'Percent' ? `${cell}%` : cell.toLocaleString();
}

@Component({
  imports: [BarList, ColumnChart, EmptyState, Filter, Icon, PageHeader, ResourceView],
  templateUrl: './report-page.html',
  styles: `
    .layout {
      display: grid;
      grid-template-columns: 210px minmax(0, 1fr);
    }
    nav {
      display: grid;
      align-content: start;
      gap: 1px;
      padding: 0 8px 0 16px;
    }
    nav button {
      padding: 8px 12px;
      border: 0;
      border-radius: 8px;
      background: none;
      color: var(--ink-2);
      font-size: 0.9063rem;
      text-align: left;
      cursor: pointer;
    }
    nav button:hover {
      color: var(--ink);
    }
    nav button[aria-current] {
      background: var(--brand-soft);
      color: var(--brand-ink);
      font-weight: 600;
    }
    .filters input {
      height: 36px;
      padding: 0 8px;
      border: 1px solid var(--line-strong);
      border-radius: 8px;
      background: var(--sheet);
      font-size: 0.875rem;
    }
    figure {
      max-width: 860px;
      margin-bottom: 30px;
    }
    figcaption {
      margin-bottom: 14px;
      font-weight: 600;
    }
    table.data :is(th, td):first-child {
      padding-left: 0;
    }
    table.data td {
      height: 42px;
    }
    tfoot td {
      border-bottom: 0;
      font-weight: 650;
    }
    @media (max-width: 900px) {
      .layout {
        grid-template-columns: minmax(0, 1fr);
      }
      nav {
        display: flex;
        padding: 0 16px 14px;
        overflow-x: auto;
      }
      nav button {
        white-space: nowrap;
      }
    }
  `,
})
export class ReportPage {
  private readonly api = inject(InsightsApi);
  private readonly session = inject(SessionStore);
  protected readonly text = cellText;
  protected readonly period = periodText;
  protected readonly kinds = KINDS;
  protected readonly perPerson = signal<ReportKind[]>(['Sales', 'Activities', 'Tasks']);
  protected readonly ranges: Option[] = [
    { value: 'Today', label: 'Today' },
    { value: 'Week', label: 'This week' },
    { value: 'Month', label: 'This month' },
    { value: 'Custom', label: 'Choose dates' },
  ];
  protected readonly kind = signal<ReportKind>('Leads');
  protected readonly range = signal('Quarter');
  protected readonly from = signal('');
  protected readonly to = signal('');
  protected readonly team = signal<string | null>(null);
  protected readonly teams = toSignal(
    this.session.can('ManageTeams', 'ManageUsers')
      ? inject(OrganizationApi)
          .teams()
          .pipe(
            map((teams) => teams.map((team) => ({ value: team.id, label: team.name }))),
            catchError(() => of([] as Option[])),
          )
      : of([] as Option[]),
    { initialValue: [] as Option[] },
  );

  private readonly query = computed(() => {
    const team = { teamId: this.perPerson().includes(this.kind()) ? this.team() : null };
    // Until both dates are chosen, the standard period stays.
    if (this.range() !== 'Custom') return { range: this.range(), ...team };
    return this.from() && this.to() ? { range: 'Custom', from: this.from(), to: this.to(), ...team } : { range: 'Quarter', ...team };
  });
  protected readonly report = load({
    params: () => ({ kind: this.kind(), query: this.query() }),
    stream: ({ params }) => this.api.report(params.kind, params.query),
  });
  protected readonly exportHref = computed(() => exportUrl(`reports/${this.kind()}/export`, this.query()));
  protected readonly points = computed(() => {
    if (!this.report.hasValue()) return [];
    const { rows, chartColumn } = this.report.value();
    return rows.map((row) => ({ label: String(row[0]), value: Number(row[chartColumn]) }));
  });
  protected readonly chartFormat = computed(() => {
    const report = this.report.value();
    const column = report?.columns[report.chartColumn];
    return (value: number, compact: boolean) =>
      column?.type === 'Money' ? formatMoney(value, report!.currency, compact) : column ? cellText(value, column, '') : String(value);
  });
}
