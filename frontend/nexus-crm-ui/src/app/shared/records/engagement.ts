import { Component, computed, inject, input, output, signal } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatTabsModule } from '@angular/material/tabs';
import { firstValueFrom, Observable } from 'rxjs';
import { ActivitiesApi, TasksApi } from '../../core/api/engagement.api';
import type { AuditEntry } from '../../core/api/models';
import { ToastService } from '../../core/services/toast.service';
import { EmptyState } from '../ui/bits';
import { Can } from '../ui/can.directive';
import { Icon } from '../ui/icon';
import { ResourceView } from '../ui/resource-view';
import { ActivityDialog } from './activity-dialog';
import { ChangeList } from './change-list';
import { linkIds, linkQuery, RecordRef } from './links';
import { TaskDialog } from './task-dialog';
import { TaskList } from './task-list';
import { TimelineList } from './timeline-list';
import { load } from '../ui/load';

/** Everything that happens around one record: conversation, tasks and change history. */
@Component({
  selector: 'app-engagement',
  imports: [MatTabsModule, Can, ChangeList, EmptyState, Icon, ResourceView, TaskList, TimelineList],
  template: `
    <mat-tab-group animationDuration="0" mat-stretch-tabs="false" [(selectedIndex)]="tab">
      <mat-tab label="Timeline">
        <div class="compose" *appCan="'LogActivities'">
          <textarea #note rows="2" placeholder="Write a note" aria-label="Write a note"></textarea>
          <div>
            <button type="button" class="btn small primary" [disabled]="saving()" (click)="addNote(note)">Add note</button>
            <button type="button" class="btn small" (click)="log()"><app-icon name="phone" [size]="15" /> Log activity</button>
          </div>
        </div>
        <app-resource [of]="timeline" [rows]="5">
          @if (timeline.value()?.items?.length) {
            <app-timeline-list [items]="timeline.value()!.items" (changed)="refresh()" />
            @if (timeline.value()!.totalCount > timeline.value()!.items.length) {
              <button type="button" class="btn small" (click)="shown.set(shown() + 25)">Show older</button>
            }
          } @else {
            <app-empty
              class="compact"
              icon="activity"
              title="Nothing logged yet"
              text="Notes, calls, meetings and emails collect here, so the next conversation starts informed."
            />
          }
        </app-resource>
      </mat-tab>
      <mat-tab [label]="openTasks() ? 'Tasks (' + openTasks() + ')' : 'Tasks'">
        <button type="button" class="btn small add" (click)="addTask()"><app-icon name="plus" [size]="15" /> New task</button>
        <app-resource [of]="tasks" [rows]="4">
          @if (tasks.value()?.items?.length) {
            <app-task-list [tasks]="tasks.value()!.items" [showAssignee]="true" (changed)="refresh()" />
          } @else {
            <app-empty class="compact" icon="square-check" title="No tasks" text="Plan the next step so that nobody has to remember it." />
          }
        </app-resource>
      </mat-tab>
      <mat-tab label="Changes">
        <ng-template matTabContent>
          <app-resource [of]="changes" [rows]="5"><app-change-list [entries]="changes.value() ?? []" /></app-resource>
        </ng-template>
      </mat-tab>
    </mat-tab-group>
  `,
  styles: `
    .compose {
      margin: 18px 0 24px;
    }
    textarea {
      display: block;
      width: 100%;
      padding: 10px 12px;
      border: 1px solid var(--line-strong);
      border-radius: 9px;
      background: var(--sheet);
      resize: vertical;
    }
    .compose div {
      display: flex;
      gap: 8px;
      margin-top: 8px;
    }
    .add {
      margin: 18px 0 8px;
    }
  `,
})
export class Engagement {
  readonly record = input.required<RecordRef>();
  readonly history = input.required<(id: string) => Observable<AuditEntry[]>>();
  /** Changes when the record was saved, so that the history follows. */
  readonly version = input(0);
  readonly changed = output<void>();
  private readonly activities = inject(ActivitiesApi);
  private readonly taskApi = inject(TasksApi);
  private readonly dialog = inject(MatDialog);
  private readonly toast = inject(ToastService);
  protected readonly tab = signal(0);
  protected readonly shown = signal(25);
  protected readonly saving = signal(false);

  protected readonly timeline = load({
    params: () => ({ ...linkQuery(this.record()), pageSize: this.shown() }),
    stream: ({ params }) => this.activities.list(params),
  });
  protected readonly tasks = load({
    params: () => ({ ...linkQuery(this.record()), pageSize: 50 }),
    stream: ({ params }) => this.taskApi.list(params),
  });
  protected readonly changes = load({
    params: () => ({ id: this.record().id, version: this.version() }),
    stream: ({ params }) => this.history()(params.id),
  });
  protected readonly openTasks = computed(() =>
    this.tasks.hasValue() ? this.tasks.value().items.filter((t) => !t.completedAt).length : 0,
  );

  protected async addNote(box: HTMLTextAreaElement): Promise<void> {
    if (!box.value.trim()) return box.focus();
    this.saving.set(true);
    try {
      await firstValueFrom(this.activities.createNote({ body: box.value, ...linkIds(this.record()) }));
      box.value = '';
      this.refresh();
    } catch (error) {
      this.toast.failed(error);
    } finally {
      this.saving.set(false);
    }
  }

  protected async log(): Promise<void> {
    if (await ActivityDialog.open(this.dialog, { record: this.record() })) this.refresh();
  }

  protected async addTask(): Promise<void> {
    if (await TaskDialog.open(this.dialog, { record: this.record() })) this.refresh();
  }

  protected refresh(): void {
    this.timeline.reload();
    this.tasks.reload();
    this.changed.emit();
  }
}
