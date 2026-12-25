import { Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { WorkflowsApi } from '../../core/api/insights.api';
import type { WorkflowExecution } from '../../core/api/models';
import { AgoPipe } from '../../shared/pipes/format.pipes';
import { recordLink, Tone } from '../../shared/pipes/labels';
import { Badge } from '../../shared/ui/bits';
import { ResourceView } from '../../shared/ui/resource-view';

const TONES: Record<WorkflowExecution['status'], Tone> = { Pending: 'signal', Succeeded: 'brand', Skipped: 'neutral', Failed: 'danger' };

/** The latest runs of one workflow and what came of them. */
@Component({
  selector: 'app-workflow-runs',
  imports: [RouterLink, AgoPipe, Badge, ResourceView],
  template: `
    <app-resource [of]="runs" [rows]="3">
      <ul>
        @for (run of runs.value()?.items; track run.id) {
          <li>
            <app-badge [tone]="tones[run.status]">{{ run.status }}</app-badge>
            <a [routerLink]="link(run)">{{ run.recordName }}</a>
            <span>{{ run.summary }}</span>
            <time>{{ run.createdAt | ago }}</time>
          </li>
        } @empty {
          <li class="muted">Runs appear here once something triggers this workflow.</li>
        }
      </ul>
    </app-resource>
  `,
  styles: `
    ul {
      margin: 6px 0 10px;
      padding: 4px 14px;
      border-radius: 10px;
      background: var(--sunken);
      font-size: 0.875rem;
    }
    li {
      display: grid;
      grid-template-columns: 92px minmax(100px, 1fr) minmax(0, 2fr) auto;
      gap: 12px;
      align-items: center;
      padding: 8px 0;
    }
    li.muted {
      display: block;
    }
    app-badge {
      justify-self: start;
    }
    span,
    time {
      color: var(--ink-2);
    }
  `,
})
export class WorkflowRuns {
  readonly workflowId = input.required<string>();
  private readonly api = inject(WorkflowsApi);
  protected readonly tones = TONES;
  protected readonly runs = rxResource({
    params: () => this.workflowId(),
    stream: ({ params }) => this.api.executions(params, { pageSize: 10 }),
  });

  protected link = (run: WorkflowExecution) => recordLink(run.recordType, run.recordId);
}
