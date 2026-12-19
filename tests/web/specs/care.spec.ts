import { test, expect } from './fixtures';
import { e164, revealing } from './discretion';

test.beforeEach(async ({ page }) => {
  await page.goto('/care');
  await page.evaluate(() => { for (let i = 1; i < 2000; i++) clearInterval(i); });
  await expect(page.locator('#tpl option').first()).toBeAttached();
});

test('refuses to let the nurse who drafted a campaign approve it herself', async ({ page }) => {
  await page.fill('#me', 'Nurse Playwright');
  await page.fill('#day', 'Sat 30 Jan');
  await page.click('#draft');
  const row = page.locator('#camps tr', { hasText: 'Sat 30 Jan' }).first();
  await expect(row).toContainText('Draft');
  const id = (await row.locator('[data-ok]').getAttribute('data-ok'))!.split(':')[1];
  await page.fill(`#c-${id}`, '000000');
  await page.click(`[data-ok="campaigns:${id}"]`);
  await expect(page.locator('#toast')).toContainText(/cannot approve/i);
  await expect(page.locator('#camps tr', { hasText: 'Sat 30 Jan' }).first()).toContainText('Draft');
  await page.click(`[data-no="campaigns:${id}"]`);
  await expect(page.locator('#camps tr', { hasText: 'Sat 30 Jan' }).first()).toContainText('Rejected');
});

test('the deny list stops a chat reply that names a test, and lets a plain reply through', async ({ page, request }) => {
  // Arrange its own conversation: a fresh stack has no chat until a patient writes (issue #9).
  expect((await request.post('/messaging/v1/gateway/inbound', { data: { from: '0700000102', text: 'Can I come on Friday instead?' } })).ok()).toBe(true);
  await page.reload();
  await page.evaluate(() => { for (let i = 1; i < 2000; i++) clearInterval(i); });
  const thread = page.locator('#threads [data-t]').first();
  await thread.click();
  const before = await page.locator('#msgs .bubble').count();
  await page.fill('#reply', 'Your viral load test is due on Friday');
  await page.locator('#reply').dispatchEvent('input');
  await page.click('#send');
  await expect(page.locator('#toast')).toContainText(/must not/i);
  await expect(page.locator('#msgs .bubble')).toHaveCount(before);
  await page.fill('#reply', 'Thank you. Friday at ten in the morning works. Reply 1 to confirm.');
  await page.click('#send');
  await expect(page.locator('#toast')).toContainText('Reply sent');
  await expect(page.locator('#msgs .bubble')).toHaveCount(before + 1);
});

test('the delivery log shows template, language and status only: no text, no number', async ({ page }) => {
  const log = page.locator('#log');
  await expect(log.locator('tr').first()).toBeVisible();
  const text = await log.innerText();
  expect(text).not.toMatch(e164);
  expect(text).not.toMatch(revealing);
  await expect(page.locator('#notifications thead th')).toHaveText(['When', 'Patient', 'Template', 'Language', 'Status', 'Provider']);
});
