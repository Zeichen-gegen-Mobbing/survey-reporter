import { defineConfig, devices } from '@playwright/test';

const isCI = !!process.env.CI;

// End-to-end tests run against the same local setup as pnpm dev: the Vite dev server, the local API, the
// local mock token issuer instead of Entra ID (NFR-41, decision 0006) and the fake LamaPoll API with synthetic
// data. The dev server uses a generated certificate, so HTTPS errors are ignored, only in these tests.
export default defineConfig({
  testDir: './e2e',
  forbidOnly: isCI,
  // One retry in CI, but a test that only passes on retry (flaky) still fails the run.
  retries: isCI ? 1 : 0,
  failOnFlakyTests: isCI,
  reporter: isCI ? [['github'], ['html', { open: 'never' }]] : 'list',
  timeout: 60_000,
  // The first check after the start covers the whole sign-in, which loads the app twice.
  expect: { timeout: 15_000 },
  use: {
    baseURL: 'https://localhost:5173',
    ignoreHTTPSErrors: true,
    trace: 'on-first-retry',
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'] } },
    { name: 'firefox', use: { ...devices['Desktop Firefox'] } },
    { name: 'webkit', use: { ...devices['Desktop Safari'] } },
    // Microsoft Edge must be installed (preinstalled on Windows). Run with --project=msedge.
    { name: 'msedge', use: { ...devices['Desktop Edge'], channel: 'msedge' } },
  ],
  webServer: [
    {
      command: 'pnpm --dir ../.. run dev:issuer',
      url: 'http://127.0.0.1:7072/mock-issuer/keys',
      reuseExistingServer: !isCI,
    },
    {
      // Answers 401 without a token, which Playwright accepts as ready.
      command: 'pnpm --dir ../.. run dev:lamapoll',
      url: 'http://127.0.0.1:7073/api/v2/polls',
      reuseExistingServer: !isCI,
    },
    {
      command: 'pnpm --dir ../.. run dev:api',
      url: 'http://localhost:7071/api/health',
      reuseExistingServer: !isCI,
      timeout: 180_000,
    },
    {
      command: 'pnpm run dev',
      url: 'https://localhost:5173',
      ignoreHTTPSErrors: true,
      reuseExistingServer: !isCI,
    },
  ],
});
