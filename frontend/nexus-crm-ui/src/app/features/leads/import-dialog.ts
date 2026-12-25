import { Component, inject, signal } from '@angular/core';
import { MatDialogModule } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { LeadsApi } from '../../core/api/leads.api';
import type { ImportResult } from '../../core/api/models';
import { ApiError } from '../../core/http/api-error';
import { Icon } from '../../shared/ui/icon';

const TEMPLATE =
  'First name,Last name,Email,Phone,Company,Job title,Source,Industry,Location,Score\nAda,Example,ada@example.com,,Example Ltd,CTO,Referral,Software,Oslo,70\n';

@Component({
  imports: [MatDialogModule, Icon],
  template: `
    <h2 mat-dialog-title>Import leads</h2>
    <mat-dialog-content>
      @if (result(); as result) {
        <p class="outcome">
          <app-icon name="circle-check" [size]="20" /> {{ result.imported }} imported, {{ result.duplicates }} skipped because they already
          exist.
        </p>
        @if (result.errors.length) {
          <p>These lines were left out. Correct them and import the file again; leads that made it are recognized as duplicates.</p>
          <ul class="errors">
            @for (error of result.errors; track error.line) {
              <li>
                <strong>Line {{ error.line }}</strong> {{ error.message }}
              </li>
            }
          </ul>
        }
      } @else {
        <p>
          Choose a CSV file of up to 2 MB. The first line names the columns; “First name” and “Last name” are needed.
          <a [href]="template" download="leads-template.csv">Download a template</a>
        </p>
        <label
          class="drop"
          [class.over]="over()"
          (dragover)="$event.preventDefault(); over.set(true)"
          (dragleave)="over.set(false)"
          (drop)="dropped($event)"
        >
          <input type="file" accept=".csv,text/csv" class="visually-hidden" (change)="choose($any($event.target).files[0])" />
          <app-icon name="upload" [size]="22" />
          <span>{{ file()?.name ?? 'Drop the file here, or click to choose it' }}</span>
        </label>
        @if (problem()) {
          <p class="form-error" role="alert"><app-icon name="circle-alert" [size]="17" /> {{ problem() }}</p>
        }
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      @if (result()) {
        <button type="button" class="btn primary" [mat-dialog-close]="true">Done</button>
      } @else {
        <button type="button" class="btn" mat-dialog-close>Cancel</button>
        <button type="button" class="btn primary" [disabled]="!file() || busy()" (click)="upload()">
          {{ busy() ? 'Importing…' : 'Import leads' }}
        </button>
      }
    </mat-dialog-actions>
  `,
  styles: `
    .drop {
      display: grid;
      justify-items: center;
      gap: 8px;
      margin: 16px 0;
      padding: 32px;
      border: 1.5px dashed var(--line-strong);
      border-radius: 10px;
      color: var(--ink-2);
      text-align: center;
      cursor: pointer;
    }
    .drop:hover,
    .drop.over,
    .drop:focus-within {
      border-color: var(--brand);
      background: var(--brand-soft);
      color: var(--brand-ink);
    }
    .outcome {
      display: flex;
      gap: 9px;
      margin-bottom: 12px;
      font-weight: 550;
    }
    .errors {
      max-height: 240px;
      margin-top: 10px;
      overflow: auto;
      font-size: 0.875rem;
    }
    .errors li {
      padding: 6px 0;
      border-bottom: 1px solid var(--line);
    }
  `,
})
export class ImportDialog {
  private readonly api = inject(LeadsApi);
  protected readonly template = `data:text/csv;charset=utf-8,${encodeURIComponent(TEMPLATE)}`;
  protected readonly file = signal<File | null>(null);
  protected readonly over = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly result = signal<ImportResult | null>(null);

  protected dropped(event: DragEvent): void {
    event.preventDefault();
    this.over.set(false);
    this.choose(event.dataTransfer?.files[0]);
  }

  protected choose(file: File | undefined): void {
    this.problem.set(
      file && !file.name.toLowerCase().endsWith('.csv') ? 'This is not a CSV file. Save your spreadsheet as CSV first.' : null,
    );
    this.file.set(file && !this.problem() ? file : null);
  }

  protected async upload(): Promise<void> {
    this.busy.set(true);
    try {
      this.result.set(await firstValueFrom(this.api.import(this.file()!)));
    } catch (error) {
      this.problem.set(ApiError.from(error).message);
    } finally {
      this.busy.set(false);
    }
  }
}
