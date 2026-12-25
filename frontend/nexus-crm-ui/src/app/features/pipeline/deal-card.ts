import { DatePipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { BoardCard } from '../../core/api/models';
import { MoneyPipe } from '../../shared/pipes/format.pipes';
import { Avatar } from '../../shared/ui/bits';

const DAY = 86_400_000;

@Component({
  selector: 'app-deal-card',
  imports: [DatePipe, RouterLink, Avatar, MoneyPipe],
  template: `
    <a [routerLink]="['/deals', card().id]" draggable="false">{{ card().name }}</a>
    <p>{{ card().companyName ?? card().contactName }}</p>
    <div>
      <strong>{{ card().value | money: card().currency }}</strong>
      @if (card().expectedCloseDate; as date) {
        <span [class.late]="late()" [title]="late() ? 'The expected close date has passed' : 'Expected close date'">{{
          date | date: 'd MMM'
        }}</span>
      }
      @if (card().owner; as owner) {
        <app-avatar [name]="owner.name" [size]="22" [title]="owner.name" />
      }
    </div>
    @if (idleDays() >= 14 && open()) {
      <small>In this stage for {{ idleDays() }} days</small>
    }
  `,
  styles: `
    :host {
      display: block;
      padding: 11px 13px;
      border: 1px solid var(--line);
      border-radius: 10px;
      background: var(--raised);
    }
    a {
      display: block;
      color: var(--ink);
      font-weight: 600;
      line-height: 1.35;
      overflow-wrap: anywhere;
    }
    p {
      overflow: hidden;
      color: var(--ink-2);
      font-size: 0.8125rem;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    div {
      display: flex;
      align-items: center;
      gap: 8px;
      margin-top: 9px;
      font-size: 0.875rem;
    }
    strong {
      flex: 1;
      font-weight: 600;
    }
    span {
      color: var(--ink-3);
      font-size: 0.8125rem;
    }
    .late {
      color: var(--danger-ink);
      font-weight: 550;
    }
    small {
      display: block;
      margin-top: 7px;
      color: var(--signal-ink);
      font-size: 0.75rem;
    }
  `,
})
export class DealCard {
  readonly card = input.required<BoardCard>();
  readonly open = input(true);
  protected readonly late = computed(
    () => this.open() && (this.card().expectedCloseDate ?? '9999') < new Date().toISOString().slice(0, 10),
  );
  protected readonly idleDays = computed(() => Math.floor((Date.now() - new Date(this.card().stageChangedAt).getTime()) / DAY));
}
