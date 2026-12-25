import { Component, computed, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { ActivitiesApi } from '../../core/api/engagement.api';
import { ActivityDialog } from '../../shared/records/activity-dialog';
import { TimelineList } from '../../shared/records/timeline-list';
import { EmptyState, PageHeader } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { enumOptions, Filter, MemberFilter, SearchBox } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { Pager } from '../../shared/ui/pager';
import { injectQueryList } from '../../shared/ui/query-list';
import { ResourceView } from '../../shared/ui/resource-view';

@Component({
  imports: [Can, EmptyState, Filter, Icon, MemberFilter, PageHeader, Pager, ResourceView, SearchBox, TimelineList],
  template: `
    <app-page-header title="Activities" subtitle="Calls, meetings, emails and notes across all records you can see.">
      <button type="button" class="btn primary" *appCan="'LogActivities'" (click)="log()">
        <app-icon name="plus" [size]="16" /> Log activity
      </button>
    </app-page-header>
    <div class="filters">
      <app-search-box label="Search activities" [value]="list.text('search')" (searched)="list.patch({ search: $event })" />
      <app-filter label="Type" [options]="types" [value]="list.text('type')" (picked)="list.patch({ type: $event })" />
      <app-member-filter label="Anyone" [value]="list.text('createdById')" (picked)="list.patch({ createdById: $event })" />
      @if (list.isFiltered()) {
        <button type="button" class="btn quiet small" (click)="list.clear()">Clear</button>
      }
    </div>
    <app-resource class="page-body" [of]="list.resource">
      @for (day of days(); track day.name) {
        <section class="section">
          <h2>{{ day.name }}</h2>
          <app-timeline-list [items]="day.items" [showLinks]="true" (changed)="list.reload()" />
        </section>
      } @empty {
        <app-empty
          icon="activity"
          [title]="list.isFiltered() ? 'No activities match' : 'Nothing logged yet'"
          text="Log a call or meeting, or write a note on a lead, contact, company or deal."
        />
      }
    </app-resource>
    @if (list.page(); as page) {
      <app-pager [of]="page" (page)="list.patch({ page: $event })" />
    }
  `,
  styles: `
    h2 {
      margin-bottom: 14px;
      color: var(--ink-2);
      font-size: 0.9375rem;
    }
  `,
})
export class ActivityPage {
  private readonly api = inject(ActivitiesApi);
  private readonly dialog = inject(MatDialog);
  protected readonly types = enumOptions(['Call', 'Meeting', 'Email', 'Interaction', 'Note']);
  protected readonly list = injectQueryList((query) => this.api.list(query));
  protected readonly days = computed(() => {
    const format = new Intl.DateTimeFormat(undefined, { weekday: 'long', day: 'numeric', month: 'long' });
    return [...Map.groupBy(this.list.items(), (item) => format.format(new Date(item.occurredAt)))].map(([name, items]) => ({
      name,
      items,
    }));
  });

  protected async log(): Promise<void> {
    if (await ActivityDialog.open(this.dialog)) this.list.reload();
  }
}
