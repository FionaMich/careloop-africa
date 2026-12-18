import { test, expect } from './fixtures';

test('a danger sign skips the model and shows the emergency numbers at once', async ({ page }) => {
  await page.goto('/helper');
  const asked = page.waitForResponse((r) => r.url().includes('/helper/ask'));
  await page.fill('[aria-label="Your question"]', 'I have chest pain and I cannot breathe');
  await page.locator('#ask').evaluate((f: HTMLFormElement) => f.requestSubmit());
  const answer = await (await asked).json();
  expect(answer.emergency).toBe(true);
  expect(answer.model, 'no model is called for a danger sign').toBe('rules');
  await expect(page.locator('.msg.emergency')).toBeVisible();
});
