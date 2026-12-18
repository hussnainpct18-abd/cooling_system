import { expect, test, type Page } from '@playwright/test';
import { login } from './helpers';

/**
 * The four smoke tests of the brief, against the running app and the development database.
 * Each test logs in itself, so they can also run one by one (npx playwright test -g "stock").
 */

async function recordMovement(page: Page, direction: 'In' | 'Out', product: string, quantity: string) {
  await page.getByRole('button', { name: 'Record movement' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('tab', { name: direction === 'In' ? /In \(receive\)/ : /Out \(take out\)/ }).click();
  const select = dialog.getByLabel('Product');
  const value = await select.locator('option', { hasText: product }).first().getAttribute('value');
  await select.selectOption(value!);
  await dialog.getByLabel(/^Quantity/).fill(quantity);
  return dialog;
}

test('admin login shows the 4 seeded cities on the Overview', async ({ page }) => {
  await login(page, 'admin');
  await page.getByRole('button', { name: 'List view' }).first().click();
  const sheet = page.getByRole('dialog', { name: 'Cities' });
  for (const city of ['Karachi', 'Lahore', 'Islamabad', 'Quetta']) {
    await expect(sheet.getByRole('button', { name: new RegExp(city) })).toBeVisible();
  }
  // An administrator may have added more cities on this database, so only the seeded four are required.
});

test('heatwave → acknowledge → resolve', async ({ page }) => {
  await login(page, 'admin');
  await page.goto('/weather/simulate');
  await page.getByRole('button', { name: 'Karachi heatwave 41°C' }).click();
  const answer = page.waitForResponse(
    (r) => r.url().includes('/api/demo/') && r.request().method() === 'POST',
  );
  await page.getByRole('button', { name: 'Send simulated reading' }).click();
  expect((await answer).ok()).toBe(true);

  // An open (or acknowledged) Heat alert for KHI-02 exists now: 41 °C is above its 34 °C heat limit.
  await page.goto('/alerts?family=Heat&search=KHI-02');
  await page
    .getByRole('row', { name: /KHI-02/ })
    .first()
    .click();
  const detail = page.getByRole('article');
  const acknowledge = detail.getByRole('button', { name: 'Acknowledge' });
  if (await acknowledge.isVisible()) {
    await acknowledge.click();
    await page.getByRole('dialog').getByLabel(/note/i).fill('E2E: checking the cooling unit');
    await page.getByRole('dialog').getByRole('button', { name: 'Acknowledge' }).click();
    await expect(page.getByText('Alert acknowledged')).toBeVisible();
  }
  await detail.getByRole('button', { name: 'Resolve' }).click();
  await page
    .getByRole('dialog')
    .getByLabel(/what was done/i)
    .fill('E2E: door closed, unit restarted');
  await page.getByRole('dialog').getByRole('button', { name: 'Resolve' }).click();
  await expect(page.getByText('Alert resolved')).toBeVisible();
});

test('operator records stock IN and OUT; an OUT larger than the stock is refused', async ({ page }) => {
  await login(page, 'operator1');
  await page.goto('/rooms');
  // operator1 is assigned to the Karachi rooms only.
  await expect(page.getByRole('link', { name: 'KHI-01 Chilled dairy' })).toBeVisible();
  await expect(page.getByRole('link', { name: /^LHE-01/ })).toHaveCount(0);

  await page.getByRole('link', { name: 'KHI-01 Chilled dairy' }).click();
  await expect(page.getByRole('heading', { name: /KHI-01/ })).toBeVisible();

  let dialog = await recordMovement(page, 'In', 'Milk', '10');
  await dialog.getByLabel(/Reference/).fill('E2E-IN');
  await dialog.getByRole('button', { name: /^Record/ }).click();
  await expect(page.getByText(/Recorded 10 litre Milk in/)).toBeVisible();

  dialog = await recordMovement(page, 'Out', 'Milk', '999999');
  await dialog.getByRole('button', { name: 'Record' }).click();
  await expect(dialog.getByText(/Stock can never go below zero/)).toBeVisible(); // refused, dialog stays open

  await dialog.getByLabel(/^Quantity/).fill('4');
  await dialog.getByRole('button', { name: 'Record' }).click();
  await expect(page.getByText(/Recorded 4 litre Milk out/)).toBeVisible();
});

test('a future requirement shows in the history as Upcoming', async ({ page }) => {
  await login(page, 'admin');
  await page.goto('/rooms');
  await page.getByRole('link', { name: 'KHI-02 Frozen' }).click();
  await page.getByRole('button', { name: 'Requirement history' }).click();
  await page.getByRole('button', { name: 'Add new requirement' }).click();

  // A unique start time about a year ahead (the API refuses two rows with the same start).
  const start = new Date(Date.now() + 365 * 24 * 3600_000 + Math.floor(Math.random() * 1440) * 60_000);
  const local = start.toISOString().slice(0, 16); // the field takes the room's local time; any future value works
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel(/Applies from/).fill(local);
  await dialog.getByLabel('Min temperature (°C)').fill('-26');
  await dialog.getByLabel('Max temperature (°C)').fill('-19');
  await dialog.getByLabel('Min humidity (%)').fill('0');
  await dialog.getByLabel('Max humidity (%)').fill('90');
  await dialog.getByRole('button', { name: 'Add requirement' }).click();
  await expect(page.getByText('Requirement scheduled')).toBeVisible();

  // The history sheet opens again by itself after saving.
  const history = page.getByRole('list', { name: /Requirement history of KHI-02/ });
  await expect(history.getByText('-26 to -19°C · 0 to 90% RH').first()).toBeVisible();
  await expect(history.getByText('Upcoming').first()).toBeVisible();
});
