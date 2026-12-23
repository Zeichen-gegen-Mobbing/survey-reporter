import { defineConfig, devices } from '@playwright/test';

const isCI = !!process.env.CI;

// End-to-end tests run against the production build (vite preview) and the local API (NFR-41).
export default defineConfig({
  testDir: './e2e',
  forbidOnly: isCI,
  // One retry in CI, but a test that only passes on retry (flaky) still fails the run.
  retries: isCI ? 1 : 0,
  failOnFlakyTests: isCI,
  reporter: isCI ? [['github'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: 'http://localhost:4173',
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
      command: 'pnpm --dir ../.. run dev:api',
      url: 'http://localhost:7071/api/health',
      reuseExistingServer: !isCI,
      timeout: 180_000,
    },
    {
      command: 'pnpm run preview',
      url: 'http://localhost:4173',
      reuseExistingServer: !isCI,
    },
  ],
});
