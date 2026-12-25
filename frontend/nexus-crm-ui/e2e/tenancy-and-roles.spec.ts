import { expect, test } from '@playwright/test';
import { createLead, linkFromEmail, PASSWORD, registerOrganization } from './support';

test('organizations cannot see or change each other’s records', async ({ browser }) => {
  const [ours, theirs] = [await (await browser.newContext()).newPage(), await (await browser.newContext()).newPage()];
  await registerOrganization(ours, 'Alpha');
  await registerOrganization(theirs, 'Beta');
  const lead = await createLead(ours, 'Secret', 'Customer');
  const id = lead.split('/').pop();

  await theirs.goto('/leads');
  await expect(theirs.getByText('Secret Customer')).toHaveCount(0);
  await theirs.goto(lead);
  await expect(theirs.getByRole('alert')).toContainText('Not found');

  const read = await theirs.request.get(`/api/v1/leads/${id}`);
  expect(read.status()).toBe(404);
  const token = (await theirs.context().cookies()).find((cookie) => cookie.name === 'XSRF-TOKEN')!.value;
  const remove = await theirs.request.delete(`/api/v1/leads/${id}`, { headers: { 'X-XSRF-TOKEN': decodeURIComponent(token) } });
  expect(remove.status()).toBe(404);

  await theirs.keyboard.press('/');
  await theirs.getByLabel('Search everything').fill('Secret');
  await expect(theirs.getByText('Nothing matches “Secret”')).toBeVisible();

  await ours.reload();
  await expect(ours.getByRole('heading', { name: 'Secret Customer' })).toBeVisible();
});

test('an invited representative works within their role and hears about new work at once', async ({ browser }) => {
  const owner = await (await browser.newContext()).newPage();
  const account = await registerOrganization(owner, 'Gamma');
  const colleague = account.email.replace('owner', 'rep');

  await test.step('confirm the owner’s address, which inviting needs', async () => {
    await owner.goto(await linkFromEmail(owner, account.email, '/verify-email'));
    await expect(owner.getByRole('heading', { name: /confirmed/i })).toBeVisible();
  });

  await test.step('invite a colleague', async () => {
    await owner.goto('/team');
    await owner.getByRole('button', { name: 'Invite people' }).click();
    await owner.getByRole('dialog').getByLabel('Email').fill(colleague);
    await owner.getByRole('dialog').getByRole('button', { name: 'Send invitation' }).click();
    await expect(owner.getByRole('dialog')).toBeHidden();
  });

  const rep = await (await browser.newContext()).newPage();
  await test.step('accept as the colleague', async () => {
    await rep.goto(await linkFromEmail(rep, colleague, '/accept-invitation'));
    await rep.getByLabel('First name').fill('Tuva');
    await rep.getByLabel('Last name').fill('Lie');
    await rep.getByLabel('Choose a password').fill(PASSWORD);
    await rep.getByRole('button', { name: 'Join organization' }).click();
    await expect(rep.getByRole('heading', { name: 'Hello, Tuva' })).toBeVisible();
  });

  await test.step('stay out of what the role does not include', async () => {
    await expect(rep.getByRole('link', { name: 'Reports' })).toHaveCount(0);
    await rep.goto('/reports');
    await expect(rep.getByText('Your role does not include this page')).toBeVisible();
    expect((await rep.request.get('/api/v1/audit-logs')).status()).toBe(403);
  });

  await test.step('get a new lead from the automation, live and with a task', async () => {
    await rep.goto('/overview');
    const unread = rep.getByRole('button', { name: /^Notifications/ });
    await expect(unread).toBeVisible();
    // The colleague is the only representative, so the built-in rule for new leads picks them.
    await createLead(owner, 'Mina', 'Aas');
    await expect(unread).toHaveAccessibleName(/[1-9] unread/, { timeout: 20_000 });
    await rep.getByRole('link', { name: 'Tasks' }).first().click();
    await expect(rep.getByText('Follow up with Mina Aas')).toBeVisible();
    await rep.getByRole('link', { name: 'Leads', exact: true }).click();
    await expect(rep.getByRole('link', { name: /Mina Aas/ })).toBeVisible();
  });
});
