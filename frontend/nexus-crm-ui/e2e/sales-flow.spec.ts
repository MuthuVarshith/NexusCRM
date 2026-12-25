import { expect, test } from '@playwright/test';
import { createLead, registerOrganization, signIn } from './support';

test('from a new organization to a won deal', async ({ page }) => {
  const problems: string[] = [];
  page.on('console', (message) => message.type() === 'error' && problems.push(message.text()));
  page.on('pageerror', (error) => problems.push(error.message));

  const account = await test.step('register, sign out and sign in again', async () => {
    const created = await registerOrganization(page, 'Flow');
    await page.getByRole('button', { name: /Account of/ }).click();
    await page.getByRole('menuitem', { name: 'Sign out' }).click();
    await page.waitForURL('**/login');
    await signIn(page, created.email);
    return created;
  });
  await expect(page.getByRole('button', { name: account.organization })).toBeVisible();

  await test.step('create a lead and convert it into a customer with a deal', async () => {
    await createLead(page, 'Ingrid', 'Solberg', 'Fjord Shipping');
    await expect(page.getByRole('button', { name: 'Convert lead' })).toBeDisabled();
    await page.getByRole('button', { name: 'Qualified', exact: true }).click();
    await page.getByRole('button', { name: 'Convert lead' }).click();
    const dialog = page.getByRole('dialog');
    await dialog.getByLabel('Deal name').fill('Port scheduling');
    await dialog.getByLabel('Value in').fill('12000');
    await dialog.getByRole('button', { name: 'Convert lead' }).click();
    await expect(dialog).toBeHidden();
    await page.goto('/companies');
    await expect(page.getByRole('link', { name: 'Fjord Shipping' })).toBeVisible();
    await page.goto('/contacts');
    await expect(page.getByRole('link', { name: 'Ingrid Solberg' })).toBeVisible();
  });

  await test.step('create a second deal', async () => {
    await page.goto('/pipeline');
    await page.getByRole('button', { name: 'New deal' }).click();
    const dialog = page.getByRole('dialog');
    await dialog.getByLabel('Name').fill('Crew training');
    await dialog.getByLabel('Value').fill('8000');
    await dialog.getByLabel('Company').fill('Fjord');
    await page.getByRole('option', { name: 'Fjord Shipping' }).click();
    await dialog.getByRole('button', { name: 'Create deal' }).click();
    await expect(dialog).toBeHidden();
  });

  const stage = (name: string) => page.getByRole('region', { name, exact: true });
  await test.step('drag a deal to another stage, and keep it there after a reload', async () => {
    const card = stage('Qualification').getByRole('listitem').filter({ hasText: 'Crew training' });
    await card.scrollIntoViewIfNeeded();
    const from = (await card.boundingBox())!;
    const to = (await stage('Discovery').getByRole('list').boundingBox())!;
    await page.mouse.move(from.x + 40, from.y + 60);
    await page.mouse.down();
    await page.mouse.move(from.x + 60, from.y + 70, { steps: 4 });
    await page.mouse.move(to.x + 60, to.y + 50, { steps: 15 });
    const saved = page.waitForResponse((r) => r.request().method() === 'PUT' && /\/deals\/.+\/stage/.test(r.url()));
    await page.mouse.up();
    expect((await saved).ok()).toBe(true);
    await page.reload();
    await expect(stage('Discovery').getByRole('link', { name: 'Crew training' })).toBeVisible();
    await expect(stage('Qualification').getByRole('link', { name: 'Port scheduling' })).toBeVisible();
  });

  await test.step('win the other deal without dragging', async () => {
    await page.getByRole('button', { name: 'Move Port scheduling' }).click();
    await page.getByRole('menuitem', { name: 'Move to closed won' }).click();
    await expect(page.getByText('Port scheduling is won.')).toBeVisible();
  });

  await test.step('create and complete a task', async () => {
    await page.goto('/tasks');
    await page.getByRole('button', { name: 'New task' }).click();
    const dialog = page.getByRole('dialog');
    await dialog.getByLabel('What needs to be done').fill('Send the contract');
    await dialog.getByRole('button', { name: 'Create task' }).click();
    await expect(dialog).toBeHidden();
    await page.getByRole('checkbox', { name: 'Complete Send the contract' }).click();
    await expect(page.getByText('Task completed.')).toBeVisible();
    await page.getByRole('button', { name: 'Completed', exact: true }).click();
    await expect(page.getByRole('button', { name: 'Send the contract', exact: true })).toBeVisible();
  });

  await test.step('see it all on the dashboard', async () => {
    await page.goto('/overview');
    await page.getByRole('button', { name: 'Refresh numbers' }).click();
    await expect(page.getByRole('region', { name: 'Open pipeline' })).toContainText('$8,000');
    const figures = page.getByRole('region', { name: 'Key figures' });
    await expect(figures.getByRole('link', { name: /^Won \$12K/ })).toBeVisible();
    await expect(figures.getByRole('link', { name: /^Win rate 100%/ })).toBeVisible();
  });

  expect(problems, 'errors in the browser console').toEqual([]);
});
