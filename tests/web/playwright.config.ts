import { defineConfig } from '@playwright/test';

// The browser journeys run against a stack started with `make up && make seed`; BASE_URL points at its gateway.
export default defineConfig({
  testDir: './specs',
  timeout: 120_000,
  fullyParallel: false,
  workers: 1,
  retries: process.env.CI ? 1 : 0, // in CI a test that passes only on its retry is reported as flaky, not green
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'playwright-report' }], ['json', { outputFile: 'test-results/results.json' }]],
  use: {
    baseURL: process.env.BASE_URL ?? 'http://localhost:8080',
    viewport: { width: 1360, height: 860 },
    trace: 'on',
    video: 'on',
    screenshot: 'on',
  },
  projects: [{ name: 'chromium', use: { browserName: 'chromium' } }],
});
