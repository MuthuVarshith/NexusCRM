import { Component, computed, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { TasksApi } from '../../core/api/engagement.api';
import { SessionStore } from '../../core/auth/session.store';
import { ToastService } from '../../core/services/toast.service';
import { TaskDialog } from '../../shared/records/task-dialog';
import { TaskList } from '../../shared/records/task-list';
import { EmptyState, PageHeader } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { enumOptions, Filter, MemberFilter, SearchBox } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { Pager } from '../../shared/ui/pager';
import { injectQueryList } from '../../shared/ui/query-list';
import { ResourceView } from '../../shared/ui/resource-view';

const VIEWS = [
  { value: 'Open', label: 'Open', empty: 'No open tasks' },
  { value: 'DueToday', label: 'Due today', empty: 'Nothing is due today' },
  { value: 'Overdue', label: 'Overdue', empty: 'Nothing is overdue' },
  { value: 'Completed', label: 'Completed', empty: 'No completed tasks yet' },
];

@Component({
  imports: [Can, EmptyState, Filter, Icon, MemberFilter, PageHeader, Pager, ResourceView, SearchBox, TaskList],
  template: `
    <app-page-header title="Tasks">
      <button type="button" class="btn primary" *appCan="'ManageTasks'" (click)="create()">
        <app-icon name="plus" [size]="16" /> New task
      </button>
    </app-page-header>
    <div class="filters">
      <div class="views" role="group" aria-label="Show">
        @for (view of views; track view.value) {
          <button type="button" [attr.aria-pressed]="current().value === view.value" (click)="show(view.value)">{{ view.label }}</button>
        }
      </div>
      <app-search-box label="Search tasks" [value]="list.text('search')" (searched)="list.patch({ search: $event })" />
      <app-filter label="Priority" [options]="priorities" [value]="list.text('priority')" (picked)="list.patch({ priority: $event })" />
      @if (session.can('ViewAllTasks')) {
        <app-member-filter label="Anyone" [value]="list.text('assigneeId')" (picked)="list.patch({ assigneeId: $event })" />
      }
    </div>
    <app-resource class="page-body" [of]="list.resource">
      @if (list.items().length) {
        <app-task-list [tasks]="list.items()" [showAssignee]="true" (changed)="list.reload()" />
      } @else {
        <app-empty
          icon="square-check"
          [title]="current().empty"
          text="Tasks keep follow-ups from slipping. Add one here or on any lead, contact, company or deal."
        />
      }
    </app-resource>
    @if (list.page(); as page) {
      <app-pager [of]="page" (page)="list.patch({ page: $event })" />
    }
  `,
  styles: `
    .views {
      display: flex;
      padding: 3px;
      border-radius: 10px;
      background: var(--sunken);
    }
    .views button {
      padding: 0 12px;
      border: 0;
      border-radius: 7px;
      background: none;
      color: var(--ink-2);
      font-size: 0.875rem;
      line-height: 30px;
      cursor: pointer;
    }
    .views button[aria-pressed='true'] {
      background: var(--sheet);
      color: var(--ink);
      font-weight: 600;
    }
  `,
})
export class TaskPage {
  private readonly api = inject(TasksApi);
  private readonly dialog = inject(MatDialog);
  private readonly toast = inject(ToastService);
  protected readonly session = inject(SessionStore);
  protected readonly views = VIEWS;
  protected readonly priorities = enumOptions(['Low', 'Medium', 'High', 'Urgent']);
  protected readonly list = injectQueryList((query) => this.api.list(query), { status: 'Open', sort: 'dueAt' });
  protected readonly current = computed(() => VIEWS.find((view) => view.value === this.list.text('status')) ?? VIEWS[0]);

  protected show(status: string): void {
    this.list.patch({ status, sort: status === 'Completed' ? '-completedAt' : null });
  }

  protected async create(): Promise<void> {
    if (!(await TaskDialog.open(this.dialog))) return;
    this.toast.done('Task created.');
    this.list.reload();
  }
}
