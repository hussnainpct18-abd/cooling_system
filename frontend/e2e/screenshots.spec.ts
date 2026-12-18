import { test } from '@playwright/test';
import { login } from './helpers';

/** Writes the README screenshots to ../docs/screenshots (desktop 1440 px and phone 390 px). */
const SHOTS: Array<{ name: string; path: string }> = [
  { name: 'overview', path: '/' },
  { name: 'alerts', path: '/alerts' },
  { name: 'rooms', path: '/rooms' },
  { name: 'room-detail', path: '/rooms/1' },
  { name: 'master-data', path: '/master-data/products' },
  { name: 'admin-rules', path: '/admin' },
];

const SIZES = [
  { suffix: 'desktop', width: 1440, height: 900 },
  { suffix: 'phone', width: 390, height: 844 },
];

for (const size of SIZES) {
  test(`screenshots ${size.suffix}`, async ({ page }) => {
    await page.setViewportSize({ width: size.width, height: size.height });
    await login(page, 'admin');
    for (const shot of SHOTS) {
      await page.goto(shot.path);
      await page.waitForLoadState('networkidle');
      await page.waitForTimeout(1500); // globe textures and charts settle
      await page.screenshot({ path: `../docs/screenshots/${shot.name}-${size.suffix}.png` });
    }
  });
}
