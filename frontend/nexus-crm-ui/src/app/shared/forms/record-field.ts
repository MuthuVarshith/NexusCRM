import { Component, DestroyRef, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { catchError, debounceTime, map, Observable, of, startWith, switchMap } from 'rxjs';
import { CompaniesApi, ContactsApi } from '../../core/api/customers.api';
import { DealsApi } from '../../core/api/deals.api';
import { LeadsApi } from '../../core/api/leads.api';
import type { Person, RecordType } from '../../core/api/models';

/** Finds a record by typing. The control holds the chosen `{ id, name }`, or null. */
@Component({
  selector: 'app-record-field',
  imports: [ReactiveFormsModule, MatAutocompleteModule, MatFormFieldModule, MatInputModule],
  template: `
    <mat-form-field>
      <mat-label>{{ label() }}</mat-label>
      <input matInput [formControl]="text" [matAutocomplete]="list" (blur)="settle()" placeholder="Type to search" />
      <mat-autocomplete
        #list="matAutocomplete"
        [displayWith]="nameOf"
        (optionSelected)="control().setValue($event.option.value); control().markAsDirty()"
      >
        @for (record of found(); track record.id) {
          <mat-option [value]="record">{{ record.name }}</mat-option>
        } @empty {
          <mat-option disabled>Nothing found</mat-option>
        }
      </mat-autocomplete>
    </mat-form-field>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: 14px;
    }
  `,
})
export class RecordField implements OnInit {
  readonly control = input.required<FormControl<Person | null>>();
  readonly label = input.required<string>();
  readonly type = input.required<Exclude<RecordType, 'Task'>>();
  protected readonly text = new FormControl<Person | string | null>(null);
  protected readonly found = signal<Person[]>([]);
  private readonly leads = inject(LeadsApi);
  private readonly contacts = inject(ContactsApi);
  private readonly companies = inject(CompaniesApi);
  private readonly deals = inject(DealsApi);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly nameOf = (value: Person | string | null) => (typeof value === 'string' ? value : (value?.name ?? ''));

  ngOnInit(): void {
    this.control()
      .valueChanges.pipe(startWith(this.control().value), takeUntilDestroyed(this.destroyRef))
      .subscribe((value) => this.text.setValue(value, { emitEvent: false }));
    if (this.control().disabled) this.text.disable();

    this.text.valueChanges
      .pipe(
        startWith(''),
        debounceTime(200),
        switchMap((value) => this.search(this.nameOf(value))),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((records) => this.found.set(records));
  }

  /** Text that is not a chosen record means nothing: emptying clears the link, anything else is undone. */
  protected settle(): void {
    if (this.text.value === '') this.control().setValue(null);
    else if (typeof this.text.value === 'string') this.text.setValue(this.control().value, { emitEvent: false });
  }

  private search(search: string): Observable<Person[]> {
    const query = { search, pageSize: 8 };
    const person = (r: { id: string; firstName: string; lastName: string }) => ({ id: r.id, name: `${r.firstName} ${r.lastName}` });
    const named = (r: { id: string; name: string }) => ({ id: r.id, name: r.name });
    const result: Record<Exclude<RecordType, 'Task'>, () => Observable<Person[]>> = {
      Lead: () => this.leads.list(query).pipe(map((page) => page.items.map(person))),
      Contact: () => this.contacts.list(query).pipe(map((page) => page.items.map(person))),
      Company: () => this.companies.list(query).pipe(map((page) => page.items.map(named))),
      Deal: () => this.deals.list(query).pipe(map((page) => page.items.map(named))),
    };
    return result[this.type()]().pipe(catchError(() => of([])));
  }
}
