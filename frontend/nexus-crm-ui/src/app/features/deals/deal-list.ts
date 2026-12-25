import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatDialog } from '@angular/material/dialog';
import { Router, RouterLink } from '@angular/router';
import { DealsApi } from '../../core/api/deals.api';
import { exportUrl } from '../../core/api/http';
import type { Deal } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { DirectoryService } from '../../core/services/directory.service';
import { formatMoney, MoneyPipe } from '../../shared/pipes/format.pipes';
import type { Tone } from '../../shared/pipes/labels';
import { Badge, EmptyState, PageHeader, PersonLabel } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { enumOptions, Filter, MemberFilter, SearchBox } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { Pager } from '../../shared/ui/pager';
import { injectQueryList } from '../../shared/ui/query-list';
import { ResourceView } from '../../shared/ui/resource-view';
import { SortHeader } from '../../shared/ui/sort-header';
import { DealDialog } from './deal-dialog';

export const dealTone = (deal: Pick<Deal, 'status'>): Tone => ({ Open: 'info', Won: 'brand', Lost: 'danger' })[deal.status] as Tone;

@Component({
  imports: [
    DatePipe,
    RouterLink,
    Badge,
    Can,
    EmptyState,
    Filter,
    Icon,
    MemberFilter,
    MoneyPipe,
    PageHeader,
    Pager,
    PersonLabel,
    ResourceView,
    SearchBox,
    SortHeader,
  ],
  templateUrl: './deal-list.html',
})
export class DealList {
  private readonly api = inject(DealsApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  protected readonly tone = dealTone;
  protected readonly statuses = enumOptions(['Open', 'Won', 'Lost']);
  private readonly currency = inject(SessionStore).currency();
  protected readonly values = [1000, 10_000, 50_000, 100_000].map((n) => ({
    value: String(n),
    label: `${formatMoney(n, this.currency)} or more`,
  }));
  private readonly pipelines = toSignal(inject(DirectoryService).pipelines(), { initialValue: [] });
  protected readonly stages = computed(() =>
    this.pipelines().flatMap((pipeline, _i, all) =>
      pipeline.stages.map((stage) => ({ value: stage.id, label: all.length > 1 ? `${pipeline.name}: ${stage.name}` : stage.name })),
    ),
  );
  protected readonly list = injectQueryList((query) => this.api.list(query), { sort: '-createdAt' });
  protected readonly sort = computed(() => this.list.text('sort'));
  protected readonly exportHref = computed(() => exportUrl('deals/export', this.list.query()));
  protected readonly countText = computed(() => {
    const page = this.list.page();
    return page ? `${page.totalCount.toLocaleString()} ${page.totalCount === 1 ? 'deal' : 'deals'}` : null;
  });

  protected async create(): Promise<void> {
    const deal = await DealDialog.open(this.dialog);
    if (deal) await this.router.navigate(['/deals', deal.id]);
  }
}
