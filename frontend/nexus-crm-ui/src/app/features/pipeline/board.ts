import { CdkDrag, CdkDragDrop, CdkDropList, CdkDropListGroup } from '@angular/cdk/drag-drop';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { DealsApi, PipelinesApi } from '../../core/api/deals.api';
import type { BoardCard, BoardColumn } from '../../core/api/models';
import { SessionStore } from '../../core/auth/session.store';
import { DirectoryService } from '../../core/services/directory.service';
import { ToastService } from '../../core/services/toast.service';
import { stageTone } from '../../shared/charts/ribbon';
import { formatMoney, MoneyPipe } from '../../shared/pipes/format.pipes';
import { PageHeader } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { Filter, MemberFilter } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { DealDialog } from '../deals/deal-dialog';
import { LostDialog } from '../deals/lost-dialog';
import { moveCard } from './move-card';
import { DealCard } from './deal-card';
import { load } from '../../shared/ui/load';

@Component({
  imports: [
    CdkDrag,
    CdkDropList,
    CdkDropListGroup,
    MatMenuModule,
    RouterLink,
    Can,
    DealCard,
    Filter,
    Icon,
    MemberFilter,
    MoneyPipe,
    PageHeader,
    ResourceView,
  ],
  templateUrl: './board.html',
  styleUrl: './board.scss',
})
export class PipelineBoard {
  private readonly api = inject(PipelinesApi);
  private readonly deals = inject(DealsApi);
  private readonly dialog = inject(MatDialog);
  private readonly toast = inject(ToastService);
  private readonly session = inject(SessionStore);
  protected readonly canMove = this.session.can('UpdateDeal');
  protected readonly pipelines = toSignal(inject(DirectoryService).pipelines(), { initialValue: [] });
  protected readonly chosen = signal<string | null>(null);
  protected readonly owner = signal<string | null>(null);
  protected readonly announcement = signal('');

  private readonly fallback = computed(() => this.pipelines().find((p) => p.isDefault) ?? this.pipelines()[0]);
  protected readonly defaultName = computed(() => this.fallback()?.name ?? null);
  protected readonly otherPipelines = computed(() =>
    this.pipelines()
      .filter((p) => p !== this.fallback())
      .map((p) => ({ value: p.id, label: p.name })),
  );

  protected readonly board = load({
    params: () => {
      const id = this.chosen() ?? this.fallback()?.id;
      return id ? { id, owner: this.owner() } : undefined;
    },
    stream: ({ params }) => this.api.board(params.id, params.owner),
  });
  /** What the user sees. A drop changes it at once; the server's answer then confirms or corrects it. */
  private readonly shown = linkedSignal<BoardColumn[]>(() => (this.board.hasValue() ? this.board.value().columns : []));
  protected readonly currency = computed(() => (this.board.hasValue() ? this.board.value().currency : this.session.currency()));
  protected readonly columns = computed(() => {
    const open = this.shown().filter((column) => column.stage.kind === 'Open').length;
    return this.shown().map((column, i) => ({
      ...column,
      tone: column.stage.kind === 'Open' ? stageTone(i, open) : column.stage.kind.toLowerCase(),
    }));
  });
  protected readonly summary = computed(() => {
    const open = this.shown().filter((column) => column.stage.kind === 'Open');
    if (!open.length) return null;
    const total = open.reduce((sum, column) => sum + column.totalValue, 0);
    const weighted = open.reduce((sum, column) => sum + column.weightedValue, 0);
    return `${formatMoney(total, this.currency())} open, ${formatMoney(weighted, this.currency())} weighted by probability`;
  });

  protected dropped(event: CdkDragDrop<BoardColumn & { tone: string }, BoardColumn & { tone: string }, BoardCard>): Promise<void> {
    return this.move(event.item.data, event.previousContainer.data, event.container.data, event.currentIndex);
  }

  /** The same move without dragging, for keyboards and touch screens. */
  protected moveTo(card: BoardCard, from: BoardColumn, to: BoardColumn): Promise<void> {
    return this.move(card, from, to, 0);
  }

  protected async create(): Promise<void> {
    if (!(await DealDialog.open(this.dialog))) return;
    this.toast.done('Deal created.');
    this.board.reload();
  }

  private async move(card: BoardCard, from: BoardColumn, to: BoardColumn, index: number): Promise<void> {
    if (from.stage.id === to.stage.id && from.deals[index]?.id === card.id) return;
    const before = this.shown();
    const { columns, afterDealId } = moveCard(before, card, from.stage.id, to.stage.id, index);
    this.shown.set(columns);

    let reason: string | undefined;
    if (to.stage.kind === 'Lost' && from.stage.id !== to.stage.id) {
      reason = await LostDialog.ask(this.dialog, card.name);
      if (!reason) return this.shown.set(before);
    }
    try {
      await firstValueFrom(this.deals.move(card, to.stage.id, afterDealId, reason ?? null));
      this.announcement.set(`${card.name} is now in ${to.stage.name}.`);
      if (to.stage.kind === 'Won' && from.stage.kind !== 'Won') this.toast.done(`${card.name} is won. Well done!`);
    } catch (error) {
      this.shown.set(before);
      this.toast.failed(error);
    }
    this.board.reload();
  }
}
