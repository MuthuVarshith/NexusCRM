import { Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { DealsApi } from '../../core/api/deals.api';
import { MoneyPipe } from '../pipes/format.pipes';
import { ResourceView } from '../ui/resource-view';

@Component({
  selector: 'app-related-deals',
  imports: [RouterLink, MoneyPipe, ResourceView],
  template: `
    <h2>Deals</h2>
    <app-resource [of]="deals" [rows]="2">
      <ul>
        @for (deal of deals.value()?.items; track deal.id) {
          <li>
            <a [routerLink]="['/deals', deal.id]">{{ deal.name }}</a>
            <span>{{ deal.value | money: deal.currency }}, {{ deal.stage.name.toLowerCase() }}</span>
          </li>
        } @empty {
          <li class="muted">None yet.</li>
        }
      </ul>
    </app-resource>
  `,
  styles: `
    :host {
      display: block;
      margin-top: 24px;
      padding-top: 18px;
      border-top: 1px solid var(--line);
    }
    li {
      padding: 7px 0;
    }
    a,
    span {
      display: block;
    }
    span {
      color: var(--ink-2);
      font-size: 0.875rem;
    }
  `,
})
export class RelatedDeals {
  readonly query = input.required<{ contactId?: string; companyId?: string }>();
  private readonly api = inject(DealsApi);
  protected readonly deals = rxResource({
    params: () => ({ ...this.query(), pageSize: 10, sort: '-createdAt' }),
    stream: ({ params }) => this.api.list(params),
  });
}
