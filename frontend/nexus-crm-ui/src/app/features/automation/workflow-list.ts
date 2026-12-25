import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatDialog } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { firstValueFrom, Observable } from 'rxjs';
import { WorkflowsApi } from '../../core/api/insights.api';
import type { Workflow } from '../../core/api/models';
import { DirectoryService } from '../../core/services/directory.service';
import { ToastService } from '../../core/services/toast.service';
import { AgoPipe } from '../../shared/pipes/format.pipes';
import { EVENT_LABELS } from '../../shared/pipes/labels';
import { EmptyState, PageHeader } from '../../shared/ui/bits';
import { ConfirmService } from '../../shared/ui/confirm';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { WorkflowDialog } from './workflow-dialog';
import { WorkflowRuns } from './workflow-runs';
import { describeAction, describeConditions } from './workflow-text';
import { load } from '../../shared/ui/load';

@Component({
  imports: [MatMenuModule, MatSlideToggleModule, AgoPipe, EmptyState, Icon, PageHeader, ResourceView, WorkflowRuns],
  templateUrl: './workflow-list.html',
  styles: `
    li {
      padding: 20px 28px 14px;
      border-top: 1px solid var(--line);
    }
    .head {
      display: flex;
      align-items: center;
      gap: 12px;
    }
    .head > div {
      flex: 1;
      min-width: 0;
    }
    .muted {
      font-size: 0.875rem;
    }
    dl {
      display: grid;
      gap: 6px;
      margin: 14px 0 8px;
    }
    dl div {
      display: grid;
      grid-template-columns: 56px minmax(0, 1fr);
    }
    dt {
      color: var(--brand);
      font-weight: 600;
    }
    dd span {
      display: block;
    }
    .off h2,
    .off dl {
      opacity: 0.55;
    }
    .runs {
      margin-left: -10px;
    }
  `,
})
export class WorkflowList {
  private readonly api = inject(WorkflowsApi);
  private readonly dialog = inject(MatDialog);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  protected readonly events = EVENT_LABELS;
  protected readonly conditions = describeConditions;
  protected readonly describe = describeAction;
  protected readonly members = toSignal(inject(DirectoryService).members(), { initialValue: [] });
  protected readonly workflows = load({ stream: () => this.api.list() });
  protected readonly open = signal<string | null>(null);

  protected toggleRuns(id: string): void {
    this.open.update((current) => (current === id ? null : id));
  }

  protected async edit(workflow?: Workflow): Promise<void> {
    if (!(await WorkflowDialog.open(this.dialog, workflow))) return;
    this.toast.done('Workflow saved.');
    this.workflows.reload();
  }

  protected setActive(workflow: Workflow, isActive: boolean): Promise<void> {
    return this.attempt(this.api.setActive(workflow.id, isActive), isActive ? 'Workflow switched on.' : 'Workflow switched off.');
  }

  protected async remove(workflow: Workflow): Promise<void> {
    const confirmed = await this.confirm.ask({
      title: `Delete “${workflow.name}”?`,
      text: 'It stops at once, and the list of its past runs is deleted too. Tasks and notifications it created stay.',
      action: 'Delete workflow',
      danger: true,
    });
    if (confirmed) await this.attempt(this.api.remove(workflow.id), 'Workflow deleted.');
  }

  private async attempt(request: Observable<void>, message: string): Promise<void> {
    try {
      await firstValueFrom(request);
      this.toast.done(message);
    } catch (error) {
      this.toast.failed(error);
    }
    this.workflows.reload();
  }
}
