import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { login } from './helpers';

/**
 * axe-core checks (WCAG 2.1 A/AA rules, including 4.5:1 colour contrast) on the main pages.
 * The 3D globe canvas is excluded: it has no text and is described by the city list instead.
 */
const PAGES = [
  '/',
  '/alerts',
  '/rooms',
  '/rooms/1',
  '/weather',
  '/master-data',
  '/master-data/products',
  '/admin',
  '/admin/users',
];

for (const path of PAGES) {
  test(`no axe violations on ${path}`, async ({ page }) => {
    await login(page, 'admin');
    await page.goto(path);
    await page.waitForLoadState('networkidle');
    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
      .exclude('canvas')
      .analyze();
    const summary = results.violations.map(
      (v) => `${v.id}: ${v.help} -> ${v.nodes.map((n) => n.target.join(' ')).join(' | ')}`,
    );
    expect(summary).toEqual([]);
  });
}

test('the login page has no axe violations', async ({ page }) => {
  await page.goto('/login');
  const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa']).exclude('canvas').analyze();
  expect(results.violations.map((v) => v.id)).toEqual([]);
});
