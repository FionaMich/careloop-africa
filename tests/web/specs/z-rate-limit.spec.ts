import { test, expect } from '@playwright/test';

// Runs last: it spends the address's whole minute on purpose.
test('the gateway refuses a burst over 300 a minute from one address with 429 and keeps health checks open', { tag: '@regression' }, async ({ request }) => {
  const codes = await Promise.all(Array.from({ length: 400 }, () => request.get('/worklist').then((r) => r.status())));
  expect(codes.filter((c) => c === 429).length, 'requests over 300 a minute are refused').toBeGreaterThan(0);
  expect(codes.every((c) => c === 200 || c === 429)).toBe(true);
  expect((await request.get('/health/live')).status()).toBe(200);
});
