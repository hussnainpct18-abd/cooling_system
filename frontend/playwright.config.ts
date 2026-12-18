import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end smoke tests against the REAL app: the API (with MySQL and the demo seed) and the Vite dev
 * server must already be running (README, "Run the end-to-end tests"). They change data (alerts, stock,
 * requirements), so run them on a development database only.
 *
 * E2E_BASE_URL: where the frontend runs (default http://127.0.0.1:5173).
 * Browser: the installed Google Chrome (channel "chrome"), so no browser download is needed.
 */
export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: false, // the tests share one database
  workers: 1,
  reporter: [['list']],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://127.0.0.1:5173',
    channel: 'chrome',
    trace: 'retain-on-failure',
  },
  projects: [
    { name: 'smoke', testMatch: /smoke\.spec\.ts/, use: { ...devices['Desktop Chrome'], channel: 'chrome' } },
    { name: 'a11y', testMatch: /a11y\.spec\.ts/, use: { ...devices['Desktop Chrome'], channel: 'chrome' } },
    {
      name: 'screenshots',
      testMatch: /screenshots\.spec\.ts/,
      use: { ...devices['Desktop Chrome'], channel: 'chrome' },
    },
  ],
});
