import { defineConfig, devices } from '@playwright/test';

const isCI = !!process.env.CI;

// End-to-end tests run against the production build (vite preview) and the local API (NFR-41).
export default defineConfig({
  testDir: './e2e',
  forbidOnly: isCI,
  retries: isCI ? 2 : 0,
  reporter: isCI ? [['github'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL: 'http://localhost:4173',
    trace: 'on-first-retry',
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'] } },
    { name: 'firefox', use: { ...devices['Desktop Firefox'] } },
    { name: 'webkit', use: { ...devices['Desktop Safari'] } },
  ],
  webServer: [
    {
      command: 'pnpm --dir .. run dev:api',
      url: 'http://localhost:7071/api/hello',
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
