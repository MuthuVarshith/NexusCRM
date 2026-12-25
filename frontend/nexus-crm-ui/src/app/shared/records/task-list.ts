import { DatePipe } from '@angular/common';
import { Component, inject, input, output } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TasksApi } from '../../core/api/engagement.api';
import type { Task } from '../../core/api/models';
import { ToastService } from '../../core/services/toast.service';
import { PRIORITY_TONES, recordLink } from '../pipes/labels';
import { Badge, PersonLabel } from '../ui/bits';
import { ConfirmService } from '../ui/confirm';
import { Icon } from '../ui/icon';
import { TaskDialog } from './task-dialog';

@Component({
  selector: 'app-task-list',
  imports: [DatePipe, MatMenuModule, RouterLink, Badge, PersonLabel, Icon],
  template: `
    <ul>
      @for (task of tasks(); track task.id) {
        <li [class.done]="task.completedAt">
          <button
            type="button"
            class="check"
            role="checkbox"
            [attr.aria-checked]="!!task.completedAt"
            [attr.aria-label]="'Complete ' + task.title"
            (click)="toggle(task)"
          >
            <app-icon name="check" [size]="14" />
          </button>
          <div class="what">
            <button type="button" class="title" (click)="edit(task)">{{ task.title }}</button>
            <p>
              @if (task.dueAt) {
                <span [class.late]="task.isOverdue"
                  >{{ task.isOverdue ? 'Was due' : 'Due' }} {{ task.dueAt | date: 'EEE d MMM, HH:mm' }}</span
                >
              }
              @for (link of task.links; track link.id) {
                <a [routerLink]="path(link)">{{ link.name }}</a>
              }
            </p>
          </div>
          @if (!task.completedAt && (task.priority === 'High' || task.priority === 'Urgent')) {
            <app-badge [tone]="tones[task.priority]">{{ task.priority }}</app-badge>
          }
          @if (showAssignee()) {
            <app-person class="who" [name]="task.assignee?.name" />
          }
          @if (!compact()) {
            <button type="button" class="btn quiet small icon" [matMenuTriggerFor]="menu" [attr.aria-label]="'Actions for ' + task.title">
              <app-icon name="ellipsis" [size]="16" />
            </button>
            <mat-menu #menu="matMenu">
              <button mat-menu-item (click)="edit(task)">Edit</button>
              <button mat-menu-item (click)="remove(task)">Delete</button>
            </mat-menu>
          }
        </li>
      }
    </ul>
  `,
  styles: `
    li {
      display: flex;
      align-items: center;
      gap: 12px;
      padding: 10px 0;
      border-bottom: 1px solid var(--line);
    }
    li:last-child {
      border-bottom: 0;
    }
    .check {
      display: grid;
      flex: none;
      place-items: center;
      width: 21px;
      height: 21px;
      padding: 0;
      border: 1.5px solid var(--line-strong);
      border-radius: 6px;
      background: none;
      color: transparent;
      cursor: pointer;
    }
    .check:hover {
      border-color: var(--brand);
      color: var(--brand);
    }
    .done .check {
      border-color: var(--brand);
      background: var(--brand);
      color: var(--on-brand);
    }
    .what {
      flex: 1;
      min-width: 0;
    }
    .title {
      max-width: 100%;
      padding: 0;
      overflow: hidden;
      border: 0;
      background: none;
      font-weight: 550;
      text-align: left;
      text-overflow: ellipsis;
      cursor: pointer;
    }
    .title:hover {
      text-decoration: underline;
      text-underline-offset: 3px;
    }
    .done .title {
      color: var(--ink-3);
      text-decoration: line-through;
    }
    p {
      display: flex;
      flex-wrap: wrap;
      gap: 0 12px;
      color: var(--ink-3);
      font-size: 0.8125rem;
    }
    .late {
      color: var(--danger-ink);
      font-weight: 550;
    }
    .who {
      font-size: 0.875rem;
    }
    @media (max-width: 720px) {
      .who {
        display: none;
      }
    }
  `,
})
export class TaskList {
  readonly tasks = input.required<Task[]>();
  readonly showAssignee = input(false);
  readonly compact = input(false);
  readonly changed = output<void>();
  private readonly api = inject(TasksApi);
  private readonly dialog = inject(MatDialog);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  protected readonly tones = PRIORITY_TONES;

  protected path = (link: Task['links'][number]) => recordLink(link.type, link.id);

  protected async toggle(task: Task): Promise<void> {
    await this.attempt(async () => {
      await firstValueFrom(this.api.complete(task.id, !task.completedAt));
      this.toast.done(task.completedAt ? 'Task reopened.' : 'Task completed.');
    });
  }

  protected async edit(task: Task): Promise<void> {
    if (await TaskDialog.open(this.dialog, { task })) this.changed.emit();
  }

  protected async remove(task: Task): Promise<void> {
    if (
      await this.confirm.ask({
        title: 'Delete this task?',
        text: `“${task.title}” is removed for everyone.`,
        action: 'Delete task',
        danger: true,
      })
    ) {
      await this.attempt(() => firstValueFrom(this.api.remove(task.id)));
    }
  }

  private async attempt(action: () => Promise<unknown>): Promise<void> {
    try {
      await action();
      this.changed.emit();
    } catch (error) {
      this.toast.failed(error);
    }
  }
}
