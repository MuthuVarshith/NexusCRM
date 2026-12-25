import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatDialog } from '@angular/material/dialog';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ContactsApi } from '../../core/api/customers.api';
import type { Contact } from '../../core/api/models';
import { PageTitle } from '../../core/services/page-title.service';
import { ToastService } from '../../core/services/toast.service';
import { addressText } from '../../shared/forms/address';
import { Engagement } from '../../shared/records/engagement';
import { RelatedDeals } from '../../shared/records/related-deals';
import { Badge, PageHeader, PersonLabel } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { ConfirmService } from '../../shared/ui/confirm';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { DealDialog } from '../deals/deal-dialog';
import { ContactDialog } from './contact-dialog';

@Component({
  imports: [DatePipe, RouterLink, Badge, Can, Engagement, Icon, PageHeader, PersonLabel, RelatedDeals, ResourceView],
  templateUrl: './contact-detail.html',
  styles: `
    .tags {
      display: flex;
      flex-wrap: wrap;
      gap: 4px;
      margin-top: 3px;
    }
  `,
})
export class ContactDetail {
  readonly id = input.required<string>();
  private readonly api = inject(ContactsApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  protected readonly history = this.api.history;
  protected readonly contact = rxResource({ params: () => this.id(), stream: ({ params }) => this.api.get(params) });
  protected readonly address = computed(() => (this.contact.hasValue() ? addressText(this.contact.value().address) : ''));

  constructor() {
    const title = inject(PageTitle);
    effect(() => {
      if (this.contact.hasValue()) title.set(`${this.contact.value().firstName} ${this.contact.value().lastName}`);
    });
  }

  protected async edit(contact: Contact): Promise<void> {
    const saved = await ContactDialog.open(this.dialog, { contact });
    if (!saved) return;
    this.contact.set(saved);
    this.toast.done('Contact saved.');
  }

  protected async addDeal(contact: Contact): Promise<void> {
    const person = { id: contact.id, name: `${contact.firstName} ${contact.lastName}` };
    const deal = await DealDialog.open(this.dialog, { contact: person, company: contact.company ?? undefined });
    if (deal) await this.router.navigate(['/deals', deal.id]);
  }

  protected async archive(contact: Contact): Promise<void> {
    const confirmed = await this.confirm.ask({
      title: `Archive ${contact.firstName} ${contact.lastName}?`,
      text: 'The contact disappears from lists. Deals and history are kept.',
      action: 'Archive contact',
      danger: true,
    });
    if (!confirmed) return;
    try {
      await firstValueFrom(this.api.archive(contact.id));
      this.toast.done('Contact archived.');
      await this.router.navigate(['/contacts']);
    } catch (error) {
      this.toast.failed(error);
    }
  }
}
