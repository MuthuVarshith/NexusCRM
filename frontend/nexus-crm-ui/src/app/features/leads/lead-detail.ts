import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Router, RouterLink } from '@angular/router';
import { catchError, firstValueFrom, Observable, switchMap } from 'rxjs';
import { LeadsApi } from '../../core/api/leads.api';
import type { ConvertLeadResult, Lead, LeadStatus } from '../../core/api/models';
import { ApiError } from '../../core/http/api-error';
import { SessionStore } from '../../core/auth/session.store';
import { PageTitle } from '../../core/services/page-title.service';
import { ToastService } from '../../core/services/toast.service';
import { StagePath } from '../../shared/charts/stage-path';
import { HumanizePipe } from '../../shared/pipes/labels';
import { Engagement } from '../../shared/records/engagement';
import { PageHeader, PersonLabel } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { ConfirmService } from '../../shared/ui/confirm';
import { MemberFilter } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { ConvertDialog } from './convert-dialog';
import { load } from '../../shared/ui/load';

@Component({
  imports: [DatePipe, RouterLink, Can, Engagement, HumanizePipe, Icon, MemberFilter, PageHeader, PersonLabel, ResourceView, StagePath],
  templateUrl: './lead-detail.html',
  styles: `
    .path {
      padding: 0 28px 20px;
    }
    .score {
      display: flex;
      align-items: center;
      gap: 10px;
    }
    .score span {
      width: 120px;
      height: 8px;
      border-radius: 4px;
      background: var(--series-soft);
    }
    .score i {
      display: block;
      height: 100%;
      border-radius: 4px;
      background: var(--series);
    }
  `,
})
export class LeadDetail {
  readonly id = input.required<string>();
  private readonly api = inject(LeadsApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  protected readonly session = inject(SessionStore);
  protected readonly history = this.api.history;
  protected readonly lead = load({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly headline = computed(() => {
    const lead = this.lead.value();
    return [lead?.jobTitle, lead?.companyName].filter(Boolean).join(', ') || null;
  });
  protected readonly canConvert = () => this.session.can('UpdateLead') && this.session.can('CreateCustomer');
  protected readonly steps = computed(() => {
    const status = this.lead.value()?.status;
    // "Unqualified" is a way out rather than a step on the way.
    const path: LeadStatus[] =
      status === 'Unqualified'
        ? ['New', 'Contacted', 'Unqualified', 'Qualified']
        : ['New', 'Contacted', 'Qualified', status === 'Converted' ? 'Converted' : 'Unqualified'];
    return path.map((step) => ({ id: step, label: step }));
  });

  constructor() {
    const title = inject(PageTitle);
    effect(() => {
      if (this.lead.hasValue()) title.set(`${this.lead.value().firstName} ${this.lead.value().lastName}`);
    });
  }

  protected pick(lead: Lead, status: string): Promise<void> {
    return this.change(this.changeStatus(lead, status as LeadStatus), `Status is now ${status.toLowerCase()}.`);
  }

  /**
   * Automation often assigns a lead moments after somebody creates it. A change like that does not affect this one,
   * so it is tried again with the new version, unless the status itself was changed.
   */
  private changeStatus(lead: Lead, status: LeadStatus): Observable<Lead> {
    return this.api.changeStatus(lead, status).pipe(
      catchError((error: unknown) => {
        if (ApiError.from(error).code !== 'stale') throw error;
        return this.api.get(lead.id).pipe(
          switchMap((current) => {
            if (current.status !== lead.status) throw error;
            return this.api.changeStatus(current, status);
          }),
        );
      }),
    );
  }

  protected assign(lead: Lead, ownerId: string | null): Promise<void> {
    return this.change(this.api.assign(lead, ownerId), 'Owner changed.');
  }

  protected async convert(lead: Lead): Promise<void> {
    const ref = this.dialog.open<ConvertDialog, Lead, ConvertLeadResult>(ConvertDialog, { data: lead, width: '580px' });
    const result = await firstValueFrom(ref.afterClosed());
    if (!result) return;
    this.toast.done('Lead converted.');
    await this.router.navigate(result.dealId ? ['/deals', result.dealId] : ['/contacts', result.contactId]);
  }

  protected async archive(lead: Lead): Promise<void> {
    const confirmed = await this.confirm.ask({
      title: `Archive ${lead.firstName} ${lead.lastName}?`,
      text: 'The lead disappears from lists and reports. Its history is kept.',
      action: 'Archive lead',
      danger: true,
    });
    if (!confirmed) return;
    try {
      await firstValueFrom(this.api.archive(lead.id));
      this.toast.done('Lead archived.');
      await this.router.navigate(['/leads']);
    } catch (error) {
      this.toast.failed(error);
    }
  }

  private async change(request: Observable<Lead>, message: string): Promise<void> {
    try {
      this.lead.set(await firstValueFrom(request));
      this.toast.done(message);
    } catch (error) {
      this.toast.failed(error);
      this.lead.reload();
    }
  }
}
