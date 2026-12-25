import { DecimalPipe } from '@angular/common';
import { Component, computed, effect, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatDialog } from '@angular/material/dialog';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { CompaniesApi, ContactsApi } from '../../core/api/customers.api';
import type { Company } from '../../core/api/models';
import { PageTitle } from '../../core/services/page-title.service';
import { ToastService } from '../../core/services/toast.service';
import { addressText } from '../../shared/forms/address';
import { MoneyPipe } from '../../shared/pipes/format.pipes';
import { Engagement } from '../../shared/records/engagement';
import { RelatedDeals } from '../../shared/records/related-deals';
import { Avatar, PageHeader, PersonLabel } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { ConfirmService } from '../../shared/ui/confirm';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { ContactDialog } from '../contacts/contact-dialog';
import { DealDialog } from '../deals/deal-dialog';
import { CompanyDialog } from './company-dialog';

@Component({
  imports: [DecimalPipe, RouterLink, Avatar, Can, Engagement, Icon, MoneyPipe, PageHeader, PersonLabel, RelatedDeals, ResourceView],
  templateUrl: './company-detail.html',
  styles: `
    .people {
      margin-top: 24px;
      padding-top: 18px;
      border-top: 1px solid var(--line);
    }
    li {
      display: flex;
      align-items: center;
      gap: 10px;
      padding: 7px 0;
      line-height: 1.3;
    }
    small {
      display: block;
      color: var(--ink-3);
      font-size: 0.8125rem;
    }
  `,
})
export class CompanyDetail {
  readonly id = input.required<string>();
  private readonly api = inject(CompaniesApi);
  private readonly contactApi = inject(ContactsApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  protected readonly history = this.api.history;
  protected readonly company = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly contacts = rxResource({
    params: () => ({ companyId: this.id(), pageSize: 20, sort: 'name' }),
    stream: ({ params }) => this.contactApi.list(params),
  });
  protected readonly address = computed(() => (this.company.hasValue() ? addressText(this.company.value().address) : ''));

  constructor() {
    const title = inject(PageTitle);
    effect(() => {
      if (this.company.hasValue()) title.set(this.company.value().name);
    });
  }

  protected async edit(company: Company): Promise<void> {
    const saved = await CompanyDialog.open(this.dialog, { company });
    if (!saved) return;
    this.company.set(saved);
    this.toast.done('Company saved.');
  }

  protected async addContact(company: Company): Promise<void> {
    if (!(await ContactDialog.open(this.dialog, { company }))) return;
    this.contacts.reload();
    this.toast.done('Contact created.');
  }

  protected async addDeal(company: Company): Promise<void> {
    const deal = await DealDialog.open(this.dialog, { company });
    if (deal) await this.router.navigate(['/deals', deal.id]);
  }

  protected async archive(company: Company): Promise<void> {
    const confirmed = await this.confirm.ask({
      title: `Archive ${company.name}?`,
      text: 'The company disappears from lists. Its contacts, deals and history are kept.',
      action: 'Archive company',
      danger: true,
    });
    if (!confirmed) return;
    try {
      await firstValueFrom(this.api.archive(company.id));
      this.toast.done('Company archived.');
      await this.router.navigate(['/companies']);
    } catch (error) {
      this.toast.failed(error);
    }
  }
}
