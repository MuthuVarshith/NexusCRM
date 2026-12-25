import { Component, computed, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Router, RouterLink } from '@angular/router';
import { ContactsApi } from '../../core/api/customers.api';
import { exportUrl } from '../../core/api/http';
import { AgoPipe } from '../../shared/pipes/format.pipes';
import { Badge, EmptyState, PageHeader, PersonLabel } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { Filter, MemberFilter, SearchBox } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { Pager } from '../../shared/ui/pager';
import { injectQueryList } from '../../shared/ui/query-list';
import { ResourceView } from '../../shared/ui/resource-view';
import { SortHeader } from '../../shared/ui/sort-header';
import { ContactDialog } from './contact-dialog';
import { load } from '../../shared/ui/load';

@Component({
  imports: [
    RouterLink,
    AgoPipe,
    Badge,
    Can,
    EmptyState,
    Filter,
    Icon,
    MemberFilter,
    PageHeader,
    Pager,
    PersonLabel,
    ResourceView,
    SearchBox,
    SortHeader,
  ],
  templateUrl: './contact-list.html',
  styles: `
    .tags {
      display: flex;
      gap: 4px;
    }
  `,
})
export class ContactList {
  private readonly api = inject(ContactsApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  protected readonly list = injectQueryList((query) => this.api.list(query), { sort: 'name' });
  protected readonly sort = computed(() => this.list.text('sort'));
  protected readonly exportHref = computed(() => exportUrl('contacts/export', this.list.query()));
  protected readonly countText = computed(() => {
    const page = this.list.page();
    return page ? `${page.totalCount.toLocaleString()} ${page.totalCount === 1 ? 'person' : 'people'}` : null;
  });
  private readonly allTags = load({ stream: () => this.api.tags(), defaultValue: [] });
  protected readonly tags = computed(() =>
    (this.allTags.hasValue() ? this.allTags.value() : []).map((tag) => ({ value: tag, label: tag })),
  );

  protected async create(): Promise<void> {
    const contact = await ContactDialog.open(this.dialog);
    if (contact) await this.router.navigate(['/contacts', contact.id]);
  }
}
