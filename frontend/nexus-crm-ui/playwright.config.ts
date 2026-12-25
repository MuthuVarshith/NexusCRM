import { defineConfig, devices } from '@playwright/test';

/** Needs the API, database and Mailpit running. By default it uses the Compose stack. */
export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: true,
  workers: 3,
  forbidOnly: !!process.env['CI'],
  retries: process.env['CI'] ? 1 : 0,
  reporter: process.env['CI'] ? [['github'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: process.env['E2E_BASE_URL'] ?? 'http://localhost:8080',
    trace: 'retain-on-failure',
    ...devices['Desktop Chrome'],
    viewport: { width: 1440, height: 900 },
    locale: 'en-US',
    // Uses an installed Chrome instead of Playwright's own download, for example /usr/bin/google-chrome.
    launchOptions: { executablePath: process.env['E2E_BROWSER'] },
  },
});
