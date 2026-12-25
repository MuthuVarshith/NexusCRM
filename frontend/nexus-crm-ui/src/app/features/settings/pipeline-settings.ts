import { Component, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { PipelinesApi } from '../../core/api/deals.api';
import type { Pipeline } from '../../core/api/models';
import { DirectoryService } from '../../core/services/directory.service';
import { ToastService } from '../../core/services/toast.service';
import { Badge } from '../../shared/ui/bits';
import { ConfirmService } from '../../shared/ui/confirm';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { PipelineDialog } from './pipeline-dialog';
import { load } from '../../shared/ui/load';

@Component({
  selector: 'app-pipeline-settings',
  imports: [Badge, Icon, ResourceView],
  template: `
    <app-resource [of]="pipelines" [rows]="4">
      @for (pipeline of pipelines.value(); track pipeline.id) {
        <section>
          <header>
            <h2>{{ pipeline.name }}</h2>
            @if (pipeline.isDefault) {
              <app-badge tone="brand">Default</app-badge>
            }
            <span></span>
            <button type="button" class="btn small" (click)="edit(pipeline)">Edit</button>
            @if (!pipeline.isDefault) {
              <button type="button" class="btn small" (click)="remove(pipeline)">Delete</button>
            }
          </header>
          <ol>
            @for (stage of pipeline.stages; track stage.id) {
              <li>
                {{ stage.name }}<small>{{ stage.kind === 'Open' ? stage.probability + '%' : stage.kind }}</small>
              </li>
            }
          </ol>
        </section>
      }
      <button type="button" class="btn" (click)="edit()"><app-icon name="plus" [size]="16" /> New pipeline</button>
    </app-resource>
  `,
  styles: `
    section {
      margin-bottom: 26px;
    }
    header {
      display: flex;
      align-items: center;
      gap: 8px;
      margin-bottom: 10px;
    }
    header span {
      flex: 1;
    }
    ol {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
    }
    li {
      padding: 7px 12px;
      border-radius: 8px;
      background: var(--sunken);
      font-size: 0.875rem;
    }
    small {
      margin-left: 8px;
      color: var(--ink-3);
      font-size: 0.8125rem;
    }
  `,
})
export class PipelineSettings {
  private readonly api = inject(PipelinesApi);
  private readonly dialog = inject(MatDialog);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  private readonly directory = inject(DirectoryService);
  protected readonly pipelines = load({ stream: () => this.api.list() });

  protected async edit(pipeline?: Pipeline): Promise<void> {
    if (!(await PipelineDialog.open(this.dialog, pipeline))) return;
    this.toast.done('Pipeline saved.');
    this.refresh();
  }

  protected async remove(pipeline: Pipeline): Promise<void> {
    const confirmed = await this.confirm.ask({
      title: `Delete ${pipeline.name}?`,
      text: 'Only pipelines without deals can be deleted.',
      action: 'Delete pipeline',
      danger: true,
    });
    if (!confirmed) return;
    try {
      await firstValueFrom(this.api.remove(pipeline.id));
      this.toast.done('Pipeline deleted.');
      this.refresh();
    } catch (error) {
      this.toast.failed(error);
    }
  }

  private refresh(): void {
    this.directory.reset();
    this.pipelines.reload();
  }
}
