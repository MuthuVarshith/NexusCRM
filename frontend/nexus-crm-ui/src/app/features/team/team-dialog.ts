import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { firstValueFrom, Observable } from 'rxjs';
import type { Team } from '../../core/api/models';
import { OrganizationApi } from '../../core/api/organization.api';
import { DirectoryService } from '../../core/services/directory.service';
import { orNull } from '../../shared/forms/errors';
import { SelectField, TextField } from '../../shared/forms/fields';
import { FormDialog } from '../../shared/forms/form-dialog';
import { createSaver } from '../../shared/forms/save';

@Component({
  imports: [ReactiveFormsModule, MatFormFieldModule, MatSelectModule, FormDialog, SelectField, TextField],
  template: `
    <app-form-dialog
      [title]="team ? 'Edit team' : 'New team'"
      action="Save team"
      [form]="form"
      [saving]="saver.saving()"
      [error]="saver.error()"
      (submitted)="save()"
    >
      <div class="form-grid">
        <app-text-field class="full" label="Name" [control]="form.controls.name" />
        <app-text-field class="full" label="Description" [control]="form.controls.description" />
        <mat-form-field class="full">
          <mat-label>Members</mat-label>
          <mat-select multiple [formControl]="form.controls.memberIds">
            @for (member of members(); track member.id) {
              <mat-option [value]="member.id">{{ member.name }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <app-select-field class="full" label="Team lead" empty="Nobody" [options]="candidates()" [control]="form.controls.leadId" />
      </div>
    </app-form-dialog>
  `,
  styles: `
    mat-form-field {
      margin-bottom: 10px;
    }
  `,
})
export class TeamDialog {
  protected readonly team = inject<Team | null>(MAT_DIALOG_DATA);
  private readonly api = inject(OrganizationApi);
  private readonly ref = inject<MatDialogRef<TeamDialog, boolean>>(MatDialogRef);
  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly members = toSignal(inject(DirectoryService).members(), { initialValue: [] });
  protected readonly form = this.builder.group({
    name: [this.team?.name ?? '', [Validators.required, Validators.maxLength(100)]],
    description: [this.team?.description ?? '', Validators.maxLength(500)],
    memberIds: this.builder.control<string[]>(this.team?.members.map((m) => m.userId) ?? []),
    leadId: this.builder.control<string | null>(this.team?.members.find((m) => m.isLead)?.userId ?? null),
  });
  private readonly chosen = toSignal(this.form.controls.memberIds.valueChanges, { initialValue: this.form.controls.memberIds.value });
  protected readonly candidates = computed(() =>
    this.members()
      .filter((m) => this.chosen().includes(m.id))
      .map((m) => ({ value: m.id, label: m.name })),
  );
  protected readonly saver = createSaver(this.form);

  static open(dialog: MatDialog, team?: Team): Promise<boolean | undefined> {
    const data = team ?? null;
    return firstValueFrom(dialog.open<TeamDialog, Team | null, boolean>(TeamDialog, { data, width: '520px' }).afterClosed());
  }

  protected async save(): Promise<void> {
    const value = this.form.getRawValue();
    const body = {
      ...value,
      description: orNull(value.description),
      leadId: value.leadId && value.memberIds.includes(value.leadId) ? value.leadId : null,
    };
    const request: Observable<unknown> = this.team ? this.api.updateTeam(this.team.id, body) : this.api.createTeam(body);
    if (await this.saver.run(request)) this.ref.close(true);
  }
}
