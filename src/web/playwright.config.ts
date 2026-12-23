import { defineConfig, devices } from '@playwright/test';

const isCI = !!process.env.CI;

// End-to-end tests run against the e2e build (vite build --mode e2e, served by vite preview),
// the local API and the local mock token issuer instead of Entra ID (NFR-41, decision 0005).
// The preview server uses a generated certificate, so HTTPS errors are ignored, only in these tests.
export default defineConfig({
  testDir: './e2e',
  forbidOnly: isCI,
  // One retry in CI, but a test that only passes on retry (flaky) still fails the run.
  retries: isCI ? 1 : 0,
  failOnFlakyTests: isCI,
  reporter: isCI ? [['github'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: 'https://localhost:4173',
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
      command: 'pnpm --dir ../.. run dev:api',
      url: 'http://localhost:7071/api/health',
      reuseExistingServer: !isCI,
      timeout: 180_000,
    },
    {
      command: 'pnpm run preview',
      url: 'https://localhost:4173',
      ignoreHTTPSErrors: true,
      reuseExistingServer: !isCI,
    },
  ],
});
