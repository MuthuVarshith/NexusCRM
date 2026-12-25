import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideSession } from '../../../testing/session';
import type { Permission } from '../api/models';
import { guestGuard, memberGuard, permissionGuard } from './guards';

@Component({ template: 'page' })
class Page {}

async function visit(url: string, permissions: Permission[], user: Parameters<typeof provideSession>[1] = {}): Promise<string> {
  TestBed.configureTestingModule({
    providers: [
      provideSession(permissions, user),
      provideRouter([
        { path: '', pathMatch: 'full', component: Page },
        { path: 'login', canActivate: [guestGuard], component: Page },
        { path: 'onboarding', component: Page },
        { path: 'no-access', component: Page },
        { path: 'reports', canActivate: [memberGuard, permissionGuard('ViewReports')], component: Page },
        { path: 'leads', canActivate: [memberGuard, permissionGuard('ViewOwnLeads', 'ViewAllLeads')], component: Page },
      ]),
    ],
  });
  await TestBed.compileComponents();
  await RouterTestingHarness.create(url);
  return TestBed.inject(Router).url;
}

describe('route protection', () => {
  it('sends visitors to sign in and remembers where they were going', async () => {
    expect(await visit('/leads?status=New', [], null)).toBe('/login?returnUrl=%2Fleads%3Fstatus%3DNew');
  });

  it('sends people without an organization to set one up', async () => {
    expect(await visit('/leads', [], { organization: null })).toBe('/onboarding');
  });

  it('refuses a screen the role does not include', async () => {
    expect(await visit('/reports', ['ViewOwnLeads'])).toBe('/no-access');
  });

  it('opens a screen when any one of the permissions is held', async () => {
    expect(await visit('/leads', ['ViewOwnLeads'])).toBe('/leads');
  });

  it('keeps signed-in people away from the sign-in screen', async () => {
    expect(await visit('/login', [])).toBe('/');
  });
});
