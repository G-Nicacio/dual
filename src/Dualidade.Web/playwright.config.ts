import { defineConfig } from '@playwright/test';
import process from 'node:process';
import { existsSync } from 'node:fs';
import { resolve } from 'node:path';
export default defineConfig({
  testDir: './tests',
  use: { baseURL: 'http://127.0.0.1:5173', headless: true },
  workers: 1,
  webServer: [
    { command: 'npm run dev', url: 'http://127.0.0.1:5173', reuseExistingServer: false },
    ...(process.env.DUALIDADE_E2E === '1' ? [{
      command: `${existsSync('../../.tools/dotnet/dotnet.exe') ? `"${resolve('../../.tools/dotnet/dotnet.exe')}"` : 'dotnet'} run --project ../Dualidade.Api --no-launch-profile -- --urls http://127.0.0.1:5080`,
      env: { ASPNETCORE_ENVIRONMENT: 'Development' },
      url: 'http://127.0.0.1:5080/health/ready', reuseExistingServer: false,
    }] : []),
  ],
});
