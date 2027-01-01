import basicSsl from '@vitejs/plugin-basic-ssl';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';
import { requireEnv } from './config/requiredEnv.ts';

// Locally the API (Azure Functions) runs on port 7071 and the mock token issuer
// (scripts/mock-issuer.mjs) on 7072. The proxy avoids CORS in development and serves the mock
// issuer from the app's own HTTPS origin, because MSAL accepts only HTTPS authorities.
// The Host header is kept, so the mock announces its endpoints at this origin.
const proxy = {
  '/api': { target: 'http://localhost:7071', changeOrigin: true },
  '/mock-issuer': { target: 'http://127.0.0.1:7072', changeOrigin: false },
};

export default defineConfig({
  // The local dev server uses HTTPS with a generated, untrusted certificate.
  // Production is served by the Static Web App; this plugin doesn't change the build output.
  // A production build without the required public settings fails (maintainer's decision in #35).
  plugins: [
    react(),
    basicSsl(),
    requireEnv([
      'VITE_AUTH_AUTHORITY',
      'VITE_AUTH_CLIENT_ID',
      'VITE_AUTH_API_SCOPE',
      'VITE_IMPRESSUM_URL',
    ]),
  ],
  // Loaded only when a report is created. Without this, the dev server finds them late and reloads the page.
  optimizeDeps: {
    include: [
      '@mui/x-charts/BarChart',
      '@mui/x-charts/hooks',
      'pdfmake/build/pdfmake',
    ],
  },
  // The licenses of the bundled packages must be shipped with them, e.g. the font's (SIL OFL).
  build: { license: { fileName: 'licenses.txt' } },
  server: { port: 5173, strictPort: true, proxy },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}', 'config/**/*.test.ts'],
  },
});
