import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList } from '@angular/cdk/drag-drop';
import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { PipelinesApi } from '../../core/api/deals.api';
import type { Pipeline, StageKind } from '../../core/api/models';
import { TextField } from '../../shared/forms/fields';
import { FormDialog } from '../../shared/forms/form-dialog';
import { createSaver } from '../../shared/forms/save';
import { Icon } from '../../shared/ui/icon';

interface StageValue {
  id: string | null;
  name: string;
  probability: number;
  kind: StageKind;
}

const STARTING_STAGES: StageValue[] = [
  { id: null, name: 'New', probability: 10, kind: 'Open' },
  { id: null, name: 'Won', probability: 100, kind: 'Won' },
  { id: null, name: 'Lost', probability: 0, kind: 'Lost' },
];

@Component({
  imports: [ReactiveFormsModule, CdkDrag, CdkDragHandle, CdkDropList, MatCheckboxModule, FormDialog, Icon, TextField],
  template: `
    <app-form-dialog
      [title]="pipeline ? 'Edit pipeline' : 'New pipeline'"
      action="Save pipeline"
      [form]="form"
      [saving]="saver.saving()"
      [error]="saver.error()"
      (submitted)="save()"
    >
      <div [formGroup]="form">
        <app-text-field label="Name" [control]="form.controls.name" />
        <mat-checkbox formControlName="isDefault">New deals start in this pipeline</mat-checkbox>
        <h3>Stages</h3>
        <ul cdkDropList (cdkDropListDropped)="reorder($event)">
          @for (stage of stages.controls; track stage; let i = $index) {
            <li cdkDrag [cdkDragDisabled]="stage.getRawValue().kind !== 'Open'">
              @if (stage.getRawValue().kind === 'Open') {
                <button
                  type="button"
                  class="btn quiet small icon"
                  cdkDragHandle
                  aria-label="Drag to reorder, or use the arrow keys"
                  (keydown.arrowup)="shift(i, -1, $event)"
                  (keydown.arrowdown)="shift(i, 1, $event)"
                >
                  <app-icon name="grip-vertical" [size]="16" />
                </button>
                <app-text-field label="Stage" [control]="stage.controls.name" />
                <app-text-field label="Probability in %" type="number" [control]="stage.controls.probability" />
                <button type="button" class="btn quiet small icon" aria-label="Remove stage" (click)="stages.removeAt(i)">
                  <app-icon name="x" [size]="16" />
                </button>
              } @else {
                <span></span>
                <app-text-field
                  [label]="stage.getRawValue().kind === 'Won' ? 'Name for won' : 'Name for lost'"
                  [control]="stage.controls.name"
                />
              }
            </li>
          }
        </ul>
        <button type="button" class="btn small" (click)="add()"><app-icon name="plus" [size]="15" /> Add stage</button>
      </div>
    </app-form-dialog>
  `,
  styles: `
    h3 {
      margin: 14px 0 10px;
    }
    li {
      display: grid;
      grid-template-columns: 30px minmax(0, 1fr) 140px 30px;
      gap: 8px;
      align-items: start;
      background: var(--sheet);
    }
    li button {
      margin-top: 6px;
    }
  `,
})
export class PipelineDialog {
  protected readonly pipeline = inject<Pipeline | null>(MAT_DIALOG_DATA);
  private readonly api = inject(PipelinesApi);
  private readonly ref = inject<MatDialogRef<PipelineDialog, boolean>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly form = this.builder.group({
    name: [this.pipeline?.name ?? '', [Validators.required, Validators.maxLength(100)]],
    isDefault: [{ value: this.pipeline?.isDefault ?? false, disabled: this.pipeline?.isDefault ?? false }],
    stages: this.builder.array((this.pipeline?.stages ?? STARTING_STAGES).map((stage) => this.stageGroup(stage))),
  });
  protected readonly saver = createSaver(this.form);

  static open(dialog: MatDialog, pipeline?: Pipeline): Promise<boolean | undefined> {
    const data = pipeline ?? null;
    return firstValueFrom(dialog.open<PipelineDialog, Pipeline | null, boolean>(PipelineDialog, { data, width: '560px' }).afterClosed());
  }

  protected get stages() {
    return this.form.controls.stages;
  }

  private get openCount(): number {
    return this.stages.getRawValue().filter((stage) => stage.kind === 'Open').length;
  }

  protected add(): void {
    this.stages.insert(this.openCount, this.stageGroup({ id: null, name: '', probability: 50, kind: 'Open' }));
  }

  protected reorder(event: CdkDragDrop<unknown>): void {
    this.place(event.previousIndex, event.currentIndex);
  }

  protected shift(index: number, by: number, event: Event): void {
    event.preventDefault();
    this.place(index, index + by);
  }

  protected async save(): Promise<void> {
    const value = this.form.getRawValue();
    const body = { ...value, stages: value.stages.map(({ id, name, probability, kind }) => ({ id, name, probability, kind })) };
    if (await this.saver.run(this.pipeline ? this.api.update(this.pipeline.id, body) : this.api.create(body))) this.ref.close(true);
  }

  /** Won and lost always stay at the end. */
  private place(from: number, to: number): void {
    const target = Math.max(0, Math.min(to, this.openCount - 1));
    const stage = this.stages.at(from);
    if (from === target) return;
    this.stages.removeAt(from);
    this.stages.insert(target, stage);
  }

  private stageGroup(stage: StageValue) {
    return this.builder.group({
      id: this.builder.control<string | null>(stage.id),
      name: [stage.name, [Validators.required, Validators.maxLength(60)]],
      probability: [stage.probability, [Validators.required, Validators.min(0), Validators.max(100)]],
      kind: this.builder.control<StageKind>(stage.kind),
    });
  }
}
