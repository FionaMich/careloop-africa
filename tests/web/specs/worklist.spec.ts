import { test, expect } from './fixtures';

test.beforeEach(async ({ page }) => {
  await page.goto('/worklist');
  await expect(page.locator('[data-owners]').first()).toBeVisible();
});

for (const owner of ['Clinician', 'Nurse', 'Community']) {
  test(`the ${owner} filter shows only patients with a loop ${owner} owns, and exactly the loops its chip counts`, async ({ page }) => {
    const chip = page.locator(`[data-f="${owner}"]`);
    await chip.click();
    await expect(chip).toHaveAttribute('aria-pressed', 'true');
    const shown = page.locator('[data-owners]:not(.hide)');
    const owners = await shown.evaluateAll((els) => els.map((e) => (e as HTMLElement).dataset.owners ?? ''));
    for (const o of owners) expect(o.split(' ')).toContain(owner);
    // By the row's owner, not its text: a timeline line such as "Escalated from Clinician to Community" names a past owner (issue #9).
    const rows = shown.locator(`.loop[data-owner="${owner}"]`);
    await expect(rows).toHaveCount(Number(await chip.locator('.n').innerText()));
  });
}

test('the late filter shows only loops past their first-contact deadline', async ({ page }) => {
  await page.locator('[data-f="late"]').click();
  const late = await page.locator('[data-owners]:not(.hide)').evaluateAll((els) => els.map((e) => (e as HTMLElement).dataset.late));
  for (const l of late) expect(l).toBe('1');
});
