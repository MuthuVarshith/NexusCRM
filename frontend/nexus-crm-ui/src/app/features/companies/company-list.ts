import { DecimalPipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Router, RouterLink } from '@angular/router';
import { CompaniesApi } from '../../core/api/customers.api';
import { exportUrl } from '../../core/api/http';
import type { Company } from '../../core/api/models';
import { MoneyPipe } from '../../shared/pipes/format.pipes';
import { EmptyState, PageHeader, PersonLabel } from '../../shared/ui/bits';
import { Can } from '../../shared/ui/can.directive';
import { Filter, MemberFilter, SearchBox } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { Pager } from '../../shared/ui/pager';
import { injectQueryList } from '../../shared/ui/query-list';
import { ResourceView } from '../../shared/ui/resource-view';
import { SortHeader } from '../../shared/ui/sort-header';
import { CompanyDialog } from './company-dialog';

@Component({
  imports: [
    DecimalPipe,
    RouterLink,
    Can,
    EmptyState,
    Filter,
    Icon,
    MemberFilter,
    MoneyPipe,
    PageHeader,
    Pager,
    PersonLabel,
    ResourceView,
    SearchBox,
    SortHeader,
  ],
  templateUrl: './company-list.html',
})
export class CompanyList {
  private readonly api = inject(CompaniesApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  protected readonly sizes = [10, 50, 250, 1000].map((n) => ({ value: String(n), label: `${n.toLocaleString()} or more employees` }));
  protected readonly list = injectQueryList((query) => this.api.list(query), { sort: 'name' });
  protected readonly sort = computed(() => this.list.text('sort'));
  protected readonly exportHref = computed(() => exportUrl('companies/export', this.list.query()));
  protected readonly countText = computed(() => {
    const page = this.list.page();
    return page ? `${page.totalCount.toLocaleString()} ${page.totalCount === 1 ? 'company' : 'companies'}` : null;
  });

  protected place = (company: Company) => [company.address.city, company.address.country].filter(Boolean).join(', ');

  protected async create(): Promise<void> {
    const company = await CompanyDialog.open(this.dialog);
    if (company) await this.router.navigate(['/companies', company.id]);
  }
}
