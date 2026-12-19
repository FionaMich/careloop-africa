import { test as base, expect } from '@playwright/test';

// The gateway allows 300 requests a minute from one address and answers 429 after that. The care desk alone makes
// about seven calls per click, so the suite keeps a log of its own requests and waits before a test while the last
// minute already holds more than LIMIT of them. The rate-limit spec then proves the 429 on purpose, last.
const LIMIT = 200;
const sent: number[] = [];
const recent = () => { const now = Date.now(); while (sent.length && now - sent[0] > 61_000) sent.shift(); return sent.length; };

export const test = base.extend({
  page: async ({ page }, use) => {
    while (recent() > LIMIT) await new Promise((r) => setTimeout(r, 1_000));
    page.on('request', () => { sent.push(Date.now()); });
    await use(page);
  },
});
export { expect };
