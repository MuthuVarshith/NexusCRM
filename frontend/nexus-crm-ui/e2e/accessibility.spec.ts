import AxeBuilder from '@axe-core/playwright';
import { expect, Page, test } from '@playwright/test';
import { createLead, registerOrganization } from './support';

async function violations(page: Page): Promise<string[]> {
  const { violations } = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
  return violations.flatMap((v) => v.nodes.map((node) => `${v.id}: ${node.target.join(' ')}`));
}

for (const scheme of ['light', 'dark'] as const) {
  test(`main screens meet WCAG AA rules in ${scheme} mode`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    await page.goto('/login');
    await page.getByRole('heading', { name: 'Sign in' }).waitFor();
    const found: Record<string, string[]> = { '/login': await violations(page) };

    await registerOrganization(page, 'Access');
    const lead = await createLead(page, 'Ada', 'Moreau', 'Kestrel');
    for (const path of ['/overview', '/leads', lead, '/pipeline', '/tasks', '/reports', '/automation', '/team', '/settings', '/profile']) {
      await page.goto(path);
      await page.getByRole('heading', { level: 1 }).waitFor();
      await expect(page.locator('app-skeleton')).toHaveCount(0);
      found[path] = await violations(page);
    }
    expect(Object.fromEntries(Object.entries(found).filter(([, list]) => list.length))).toEqual({});
  });
}
