import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end tests of the Angular app in a real browser.
 * Run: `npm run e2e` (in this folder). Playwright starts the REST API and `ng serve` itself,
 * or reuses them when they already run. The API needs the dev database (user-secrets ConnectionStrings:Paczka).
 * Browser: Playwright's own Chromium (`npx playwright install chromium` once) – the build this Playwright version
 * is tested with, the same on every machine and in Linux containers.
 */
export default defineConfig({
  testDir: './e2e',
  timeout: 30_000,
  expect: { timeout: 10_000 },
  fullyParallel: false, // one dev database – keep it simple and predictable
  workers: 1,
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'e2e-report' }]],
  outputDir: 'e2e-results',
  use: {
    // the same tests run against the Blazor app: E2E_BASE_URL = its address (started beforehand)
    baseURL: process.env['E2E_BASE_URL'] ?? 'http://localhost:4200',
    locale: 'pl-PL',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'] } },
    // phone size: only the tests tagged @mobile
    { name: 'mobile', use: { ...devices['Pixel 7'] }, grep: /@mobile/ },
  ],
  webServer: [
    {
      command: 'dotnet run --project ../paczka/Paczka.Api --no-launch-profile --urls http://localhost:5080',
      url: 'http://localhost:5080/health',
      env: { ASPNETCORE_ENVIRONMENT: 'Development' },
      reuseExistingServer: true,
      timeout: 180_000,
    },
    ...(process.env['E2E_BASE_URL'] ? [] : [{
      command: 'npx ng serve --port 4200',
      url: 'http://localhost:4200',
      reuseExistingServer: true,
      timeout: 180_000,
    }]),
  ],
});
