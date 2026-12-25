import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideLucideIcons } from '@lucide/angular';
import { of } from 'rxjs';
import { provideSession } from '../../../testing/session';
import { ApiError } from '../../core/http/api-error';
import { Query } from '../../core/api/http';
import { SessionStore } from '../../core/auth/session.store';
import { Can } from './can.directive';
import { ICONS } from './icons';
import { Pager } from './pager';
import { injectQueryList } from './query-list';
import { Loadable, ResourceView } from './resource-view';

const icons = provideLucideIcons(...ICONS);

@Component({ imports: [Can], template: `<button *appCan="'CreateLead'">New lead</button>` })
class WithPermission {}

describe('appCan', () => {
  it('follows the permissions, also when they change', async () => {
    TestBed.configureTestingModule({ providers: [provideSession(['CreateLead'])] });
    const fixture = TestBed.createComponent(WithPermission);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('New lead');
    TestBed.inject(SessionStore).clear();
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).not.toContain('New lead');
  });
});

describe('Pager', () => {
  it('says which rows are shown and stops at the last page', async () => {
    TestBed.configureTestingModule({ providers: [icons] });
    const fixture = TestBed.createComponent(Pager);
    fixture.componentRef.setInput('of', { items: [], page: 3, pageSize: 25, totalCount: 64 });
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.textContent).toContain('51 to 64 of 64');
    expect(element.querySelector<HTMLButtonElement>('[aria-label="Next page"]')!.disabled).toBe(true);
  });
});

@Component({ imports: [ResourceView], template: `<app-resource [of]="state()">Rows</app-resource>` })
class WithResource {
  readonly state = signal<Loadable>({ isLoading: () => true, hasValue: () => false, error: () => undefined, reload: () => true });
}

describe('app-resource', () => {
  it('goes from loading to an error that can be retried', async () => {
    TestBed.configureTestingModule({ providers: [icons] });
    const fixture = TestBed.createComponent(WithResource);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('app-skeleton')).not.toBeNull();

    const reload = vi.fn(() => true);
    const error = new Error('wrapped', { cause: new ApiError(500, 'The server had a problem.') });
    fixture.componentInstance.state.set({ isLoading: () => false, hasValue: () => false, error: () => error, reload });
    await fixture.whenStable();
    expect(element.querySelector('[role=alert]')!.textContent).toContain('The server had a problem.');
    element.querySelector('button')!.click();
    expect(reload).toHaveBeenCalledOnce();
    expect(element.textContent).not.toContain('Rows');
  });
});

const load = vi.fn((query: Query) => of({ items: [query], page: 1, pageSize: 25, totalCount: 1 }));

@Component({ template: '' })
class List {
  readonly list = injectQueryList(load, { sort: 'name' });
}

describe('injectQueryList', () => {
  it('keeps filters in the address and goes back to page one when they change', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: 'leads', component: List }])] });
    const harness = await RouterTestingHarness.create();
    const { list } = await harness.navigateByUrl('/leads?page=3&sort=-createdAt', List);
    await harness.fixture.whenStable();
    expect(load).toHaveBeenLastCalledWith({ page: '3', sort: '-createdAt' });
    expect(list.isFiltered()).toBe(false);

    list.patch({ status: 'New' });
    await harness.fixture.whenStable();
    expect(TestBed.inject(Router).url).toBe('/leads?sort=-createdAt&status=New');
    expect(list.isFiltered()).toBe(true);

    list.clear();
    await harness.fixture.whenStable();
    expect(load).toHaveBeenLastCalledWith({ sort: 'name' });
  });
});
