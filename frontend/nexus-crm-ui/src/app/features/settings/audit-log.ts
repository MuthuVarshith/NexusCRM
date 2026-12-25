import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { InsightsApi } from '../../core/api/insights.api';
import { humanize, HumanizePipe } from '../../shared/pipes/labels';
import { EmptyState, PersonLabel } from '../../shared/ui/bits';
import { enumOptions, Filter, MemberFilter } from '../../shared/ui/filters';
import { Pager } from '../../shared/ui/pager';
import { ResourceView } from '../../shared/ui/resource-view';
import { load } from '../../shared/ui/load';

const RECORDS = ['Lead', 'Contact', 'Company', 'Deal', 'CrmTask', 'Pipeline', 'Workflow', 'Tenant', 'TenantMembership', 'Team'];

@Component({
  selector: 'app-audit-log',
  imports: [DatePipe, EmptyState, Filter, HumanizePipe, MemberFilter, Pager, PersonLabel, ResourceView],
  template: `
    <div class="filters">
      <app-filter label="Record" [options]="records" [value]="entity()" (picked)="entity.set($event || null); page.set(1)" />
      <app-member-filter label="Anyone" [value]="user()" (picked)="user.set($event || null); page.set(1)" />
    </div>
    <app-resource [of]="log">
      @if (log.value()?.items?.length) {
        <div class="table-scroll">
          <table class="data">
            <thead>
              <tr>
                <th>When</th>
                <th>Who</th>
                <th>What</th>
                <th class="wide-only">Changes</th>
                <th class="wide-only">Reference</th>
              </tr>
            </thead>
            <tbody>
              @for (entry of log.value()!.items; track entry.id) {
                <tr>
                  <td class="nowrap">{{ entry.occurredAt | date: 'd MMM y, HH:mm' }}</td>
                  <td><app-person [name]="entry.userName" empty="Automation" /></td>
                  <td>{{ entry.entityType.replace('Crm', '') | humanize }} {{ entry.action.toLowerCase() }}</td>
                  <td class="wide-only changes">{{ summary(entry.changes) }}</td>
                  <td class="wide-only muted">{{ entry.correlationId?.slice(0, 8) }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <app-pager [of]="log.value()!" (page)="page.set($event)" />
      } @else {
        <app-empty title="No entries" text="Nothing matches these filters." />
      }
    </app-resource>
  `,
  styles: `
    :host {
      display: block;
      padding-top: 20px;
    }
    .changes {
      max-width: 380px;
      overflow: hidden;
      color: var(--ink-2);
      text-overflow: ellipsis;
      white-space: nowrap;
    }
  `,
})
export class AuditLog {
  private readonly api = inject(InsightsApi);
  protected readonly records = enumOptions(RECORDS).map((option) => ({
    ...option,
    label:
      ({ CrmTask: 'Task', Tenant: 'Organization', TenantMembership: 'Member' } as Record<string, string>)[option.value] ?? option.label,
  }));
  protected readonly entity = signal<string | null>(null);
  protected readonly user = signal<string | null>(null);
  protected readonly page = signal(1);
  private readonly query = computed(() => ({ entityType: this.entity(), userId: this.user(), page: this.page() }));
  protected readonly log = load({ params: () => this.query(), stream: ({ params }) => this.api.auditLogs(params) });

  protected summary = (changes: { field: string; to: string | null }[]) =>
    changes.map((change) => `${humanize(change.field.replace(/Id$/, ''))}: ${change.to ?? 'empty'}`).join(', ');
}
