import { Component, computed, inject, signal } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { exportUrl } from '../../core/api/http';
import { LeadsApi } from '../../core/api/leads.api';
import type { BulkUpdateLeads } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { ToastService } from '../../core/services/toast.service';
import { AgoPipe } from '../../shared/pipes/format.pipes';
import { HumanizePipe, LEAD_STATUS_TONES } from '../../shared/pipes/labels';
import { Badge, EmptyState, PageHeader, PersonLabel } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { ConfirmService } from '../../shared/ui/confirm';
import { enumOptions, Filter, MemberFilter, SearchBox } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { Pager } from '../../shared/ui/pager';
import { injectQueryList } from '../../shared/ui/query-list';
import { ResourceView } from '../../shared/ui/resource-view';
import { SortHeader } from '../../shared/ui/sort-header';
import { ImportDialog } from './import-dialog';
import { LEAD_SOURCES, LEAD_STATUSES } from './lead-choices';

@Component({
  imports: [
    RouterLink,
    AgoPipe,
    Badge,
    Can,
    EmptyState,
    Filter,
    HumanizePipe,
    Icon,
    MemberFilter,
    PageHeader,
    Pager,
    PersonLabel,
    ResourceView,
    SearchBox,
    SortHeader,
  ],
  templateUrl: './lead-list.html',
  styles: `
    .tick {
      width: 48px;
      padding-right: 0 !important;
    }
    input[type='checkbox'] {
      display: block;
      width: 16px;
      height: 16px;
      accent-color: var(--brand);
    }
    .bulk {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 10px;
      padding: 9px 28px;
      background: var(--brand-soft);
      color: var(--brand-ink);
      font-size: 0.875rem;
    }
  `,
})
export class LeadList {
  private readonly api = inject(LeadsApi);
  private readonly dialog = inject(MatDialog);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  protected readonly session = inject(SessionStore);
  protected readonly tones = LEAD_STATUS_TONES;
  protected readonly statuses = enumOptions(LEAD_STATUSES);
  protected readonly bulkStatuses = enumOptions(LEAD_STATUSES.filter((s) => s !== 'Converted'));
  protected readonly sources = enumOptions(LEAD_SOURCES);
  protected readonly scores = [80, 60, 40, 20].map((n) => ({ value: String(n), label: `${n} or higher` }));

  protected readonly list = injectQueryList((query) => this.api.list(query), { sort: '-createdAt' });
  protected readonly sort = computed(() => this.list.text('sort'));
  protected readonly exportHref = computed(() => exportUrl('leads/export', this.list.query()));
  protected readonly countText = computed(() => {
    const count = this.list.page()?.totalCount ?? 0;
    return `${count.toLocaleString()} ${count === 1 ? 'lead' : 'leads'}${this.list.isFiltered() ? ' match' : ''}`;
  });

  protected readonly emptySelection: ReadonlySet<string> = new Set();
  protected readonly selected = signal<ReadonlySet<string>>(this.emptySelection);
  protected readonly allSelected = computed(() => this.list.items().every((lead) => this.selected().has(lead.id)));

  protected toggle(id: string): void {
    const next = new Set(this.selected());
    if (!next.delete(id)) next.add(id);
    this.selected.set(next);
  }

  protected toggleAll(): void {
    this.selected.set(this.allSelected() ? this.emptySelection : new Set(this.list.items().map((lead) => lead.id)));
  }

  protected async archiveSelected(): Promise<void> {
    const count = this.selected().size;
    const confirmed = await this.confirm.ask({
      title: `Archive ${count} ${count === 1 ? 'lead' : 'leads'}?`,
      text: 'They disappear from lists and reports. Their history is kept.',
      action: 'Archive',
      danger: true,
    });
    if (confirmed) await this.bulk({ archive: true });
  }

  protected async bulk(change: Partial<BulkUpdateLeads>): Promise<void> {
    try {
      const body = { status: null, ownerId: null, archive: false, ...change, ids: [...this.selected()] };
      const { updated, skipped } = await firstValueFrom(this.api.bulk(body));
      this.toast.done(`${updated} updated${skipped ? `, ${skipped} could not change` : ''}.`);
      this.selected.set(this.emptySelection);
      this.list.reload();
    } catch (error) {
      this.toast.failed(error);
    }
  }

  protected async import(): Promise<void> {
    if (await firstValueFrom(this.dialog.open<ImportDialog, void, boolean>(ImportDialog, { width: '560px' }).afterClosed())) {
      this.list.reload();
    }
  }
}
