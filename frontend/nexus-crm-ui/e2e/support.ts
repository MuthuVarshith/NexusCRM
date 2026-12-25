import { expect, Page } from '@playwright/test';
import { randomUUID } from 'node:crypto';

export const PASSWORD = 'correct horse battery';
const MAILPIT = process.env['E2E_MAILPIT_URL'] ?? 'http://localhost:8025';

export interface Account {
  organization: string;
  email: string;
}

/** Every test makes its own organization, so tests can run side by side and again on the same database. */
export async function registerOrganization(page: Page, name: string): Promise<Account> {
  const id = randomUUID().slice(0, 8);
  const account = { organization: `${name} ${id}`, email: `owner-${id}@example.com` };
  await page.goto('/register');
  await page.getByLabel('Organization name').fill(account.organization);
  await page.getByLabel('First name').fill('Noor');
  await page.getByLabel('Last name').fill('Haddad');
  await page.getByLabel('Work email').fill(account.email);
  await page.getByLabel('Password').fill(PASSWORD);
  await page.getByRole('button', { name: 'Create organization' }).click();
  await expect(page.getByRole('heading', { name: 'Hello, Noor' })).toBeVisible();
  return account;
}

export async function signIn(page: Page, email: string): Promise<void> {
  await page.goto('/login');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(PASSWORD);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await page.waitForURL('**/overview');
}

export async function createLead(page: Page, firstName: string, lastName: string, company?: string): Promise<string> {
  await page.goto('/leads/new');
  await page.getByLabel('First name').fill(firstName);
  await page.getByLabel('Last name').fill(lastName);
  if (company) await page.getByLabel('Company').fill(company);
  await page.getByRole('button', { name: 'Create lead' }).click();
  await expect(page.getByRole('heading', { name: `${firstName} ${lastName}` })).toBeVisible();
  return new URL(page.url()).pathname;
}

/** Waits for an email and returns the path its button leads to. */
export async function linkFromEmail(page: Page, to: string, path: string): Promise<string> {
  let link: string | undefined;
  await expect(async () => {
    const found = await page.request.get(`${MAILPIT}/api/v1/search`, { params: { query: `to:${to}` } });
    for (const { ID } of (await found.json()).messages) {
      const message = await (await page.request.get(`${MAILPIT}/api/v1/message/${ID}`)).json();
      const url = (message.Text as string).match(/https?:\/\/\S+/g)?.find((candidate) => new URL(candidate).pathname === path);
      if (url) link = url;
    }
    expect(link).toBeDefined();
  }).toPass({ timeout: 30_000 });
  const url = new URL(link!);
  return url.pathname + url.search;
}
