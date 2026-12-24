import { defineConfig, devices } from '@playwright/test'
import { mkdtempSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

// Workers load this file too, so the first load shares its folder through the environment.
process.env.FSI_E2E_DIR ??= mkdtempSync(join(tmpdir(), 'fsi-e2e-'))
const directory = process.env.FSI_E2E_DIR
const baseURL = 'http://localhost:5099'

// Tests the production build of the SPA, served by the API. Run `npm run build` first.
export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: { baseURL, trace: 'retain-on-failure' },
  projects: [
    { name: 'phone', use: { ...devices['Pixel 7'] } },
    { name: 'small-phone-dark', use: { ...devices['Pixel 7'], viewport: { width: 320, height: 640 }, colorScheme: 'dark' } },
    { name: 'desktop', use: { ...devices['Desktop Chrome'] } },
  ],
  webServer: {
    command: 'dotnet run --project ../FullStackInterview.Api --no-launch-profile',
    url: `${baseURL}/health/ready`,
    reuseExistingServer: false,
    timeout: 120_000,
    env: {
      ASPNETCORE_ENVIRONMENT: 'Development',
      ASPNETCORE_URLS: baseURL,
      App__PublicUrl: baseURL,
      ConnectionStrings__Default: `Data Source=${join(directory, 'e2e.db')}`,
      Email__FileDirectory: join(directory, 'mail'),
      RateLimiting__AuthRequestsPerMinute: '10000',
    },
  },
})
