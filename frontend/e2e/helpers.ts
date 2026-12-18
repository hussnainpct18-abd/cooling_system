import { expect, type Page } from '@playwright/test';

/** Demo accounts from the development seed (README, "Demo accounts"). Development database only. */
export const DEMO_PASSWORD = process.env.E2E_PASSWORD ?? 'ColdWatch-Demo-2026';

export async function login(page: Page, username: string) {
  await page.goto('/login');
  await page.getByLabel('Username').fill(username);
  await page.getByLabel('Password', { exact: true }).fill(DEMO_PASSWORD);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).not.toHaveURL(/\/login/);
}
