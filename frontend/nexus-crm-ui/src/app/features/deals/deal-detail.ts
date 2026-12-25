import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatDialog } from '@angular/material/dialog';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom, Observable } from 'rxjs';
import { DealsApi } from '../../core/api/deals.api';
import type { Deal } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { DirectoryService } from '../../core/services/directory.service';
import { PageTitle } from '../../core/services/page-title.service';
import { ToastService } from '../../core/services/toast.service';
import { StagePath } from '../../shared/charts/stage-path';
import { AgoPipe, MoneyPipe } from '../../shared/pipes/format.pipes';
import { Engagement } from '../../shared/records/engagement';
import { PageHeader, PersonLabel } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { ConfirmService } from '../../shared/ui/confirm';
import { MemberFilter } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { DealDialog } from './deal-dialog';
import { LostDialog } from './lost-dialog';
import { load } from '../../shared/ui/load';

@Component({
  imports: [
    DatePipe,
    RouterLink,
    AgoPipe,
    Can,
    Engagement,
    Icon,
    MemberFilter,
    MoneyPipe,
    PageHeader,
    PersonLabel,
    ResourceView,
    StagePath,
  ],
  templateUrl: './deal-detail.html',
  styles: `
    .path {
      padding: 0 28px 20px;
    }
    .value {
      margin-bottom: 14px;
      font-size: 1.875rem;
      font-stretch: 88%;
      font-weight: 600;
      line-height: 1.2;
      letter-spacing: -0.025em;
    }
    .value + .muted {
      margin: -10px 0 14px;
    }
    .late {
      color: var(--danger-ink);
    }
    .stages {
      margin-top: 24px;
      padding-top: 18px;
      border-top: 1px solid var(--line);
    }
    li {
      padding: 6px 0;
    }
    small {
      display: block;
      color: var(--ink-3);
      font-size: 0.8125rem;
    }
  `,
})
export class DealDetail {
  readonly id = input.required<string>();
  private readonly api = inject(DealsApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  private readonly pipelines = toSignal(inject(DirectoryService).pipelines(), { initialValue: [] });
  protected readonly session = inject(SessionStore);
  protected readonly history = this.api.history;
  protected readonly deal = load({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly stages = load({
    params: () => (this.deal.hasValue() ? { id: this.id(), since: this.deal.value().stageChangedAt } : undefined),
    stream: ({ params }) => this.api.stages(params.id),
  });
  /** Open stages and won. Lost is only on the path for a deal that ended there. */
  protected readonly steps = computed(() => {
    const deal = this.deal.value();
    const all = this.pipelines().find((p) => p.id === deal?.pipelineId)?.stages ?? (deal ? [deal.stage] : []);
    return all
      .filter((stage) => (deal?.status === 'Lost' ? stage.kind !== 'Won' : stage.kind !== 'Lost'))
      .map((stage) => ({ id: stage.id, label: stage.name }));
  });

  constructor() {
    const title = inject(PageTitle);
    effect(() => {
      if (this.deal.hasValue()) title.set(this.deal.value().name);
    });
  }

  protected isLate = (deal: Deal) =>
    deal.status === 'Open' && !!deal.expectedCloseDate && deal.expectedCloseDate < new Date().toISOString().slice(0, 10);

  protected async edit(deal: Deal): Promise<void> {
    const saved = await DealDialog.open(this.dialog, { deal });
    if (!saved) return;
    this.deal.set(saved);
    this.toast.done('Deal saved.');
  }

  protected win(deal: Deal): Promise<void> {
    return this.change(this.api.close(deal, true, null), 'Deal won. Well done!');
  }

  protected async lose(deal: Deal): Promise<void> {
    const reason = await LostDialog.ask(this.dialog, deal.name);
    if (reason) await this.change(this.api.close(deal, false, reason), 'Deal marked as lost.');
  }

  protected move(deal: Deal, stageId: string): Promise<void> {
    const name = this.steps().find((step) => step.id === stageId)?.label;
    return this.change(this.api.move(deal, stageId, null), `Moved to ${name?.toLowerCase()}.`);
  }

  protected assign(deal: Deal, ownerId: string | null): Promise<void> {
    return this.change(this.api.assign(deal, ownerId), 'Owner changed.');
  }

  protected async archive(deal: Deal): Promise<void> {
    const confirmed = await this.confirm.ask({
      title: `Archive ${deal.name}?`,
      text: 'The deal disappears from the board, lists and reports. Its history is kept.',
      action: 'Archive deal',
      danger: true,
    });
    if (!confirmed) return;
    try {
      await firstValueFrom(this.api.archive(deal.id));
      this.toast.done('Deal archived.');
      await this.router.navigate(['/deals']);
    } catch (error) {
      this.toast.failed(error);
    }
  }

  private async change(request: Observable<Deal>, message: string): Promise<void> {
    try {
      this.deal.set(await firstValueFrom(request));
      this.toast.done(message);
    } catch (error) {
      this.toast.failed(error);
      this.deal.reload();
    }
  }
}
