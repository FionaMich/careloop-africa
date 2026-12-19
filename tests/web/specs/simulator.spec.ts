import { test, expect } from './fixtures';
import { revealing } from './discretion';

test('a basic phone dials the USSD menu, asks for the next visit and never sees a condition named or a blank date', { tag: ['@regression', '@bug-EC-MSG-24'] }, async ({ page }) => {
  await page.goto('/simulator');
  await page.fill('#phone', '0700000102');
  await page.locator('#phone').dispatchEvent('change');
  await page.click('#dial');
  const screen = page.locator('#ussdText');
  await expect(screen).toContainText('1');
  const menu = await screen.innerText();
  await page.fill('#ussdIn', '1');
  await page.click('#ussdSend');
  await expect(screen).not.toHaveText(menu);
  for (const shown of [menu, await screen.innerText()]) expect(shown).not.toMatch(revealing);
  expect(await screen.innerText(), 'no visit booked shows days, not "Your next visit: -."').not.toContain(': -');
});
