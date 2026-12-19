import { test, expect } from './fixtures';
import { e164 } from './discretion';

const pages = [
  { path: '/worklist', heading: /open loops/i },
  { path: '/care', heading: /care desk/i },
  { path: '/simulator', heading: /basic phone/i },
  { path: '/helper', heading: /ask your clinic/i },
  { path: '/scribe', heading: /scribe/i },
  { path: '/ai', heading: /AI ledger/i },
];

for (const p of pages) {
  test(`${p.path} renders a full screen of synthetic data with a clean console`, { tag: ['@regression', '@bug-page-404'] }, async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (e) => errors.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });
    await page.goto(p.path);
    await expect(page.locator('body')).toContainText(p.heading);
    await expect(page.locator('body')).toContainText(/synthetic/i);
    await page.waitForLoadState('networkidle');
    const words = (await page.locator('body').innerText()).split(/\s+/).length;
    expect(words, 'a page with this little text is a blank screen').toBeGreaterThan(80);
    expect(errors, 'script errors and failed requests in the console').toEqual([]);
  });
}

for (const path of ['/worklist', '/care', '/ai']) {
  test(`${path} never shows a phone number`, async ({ page }) => {
    await page.goto(path);
    await page.waitForLoadState('networkidle');
    expect(await page.locator('body').innerText()).not.toMatch(e164);
  });
}
