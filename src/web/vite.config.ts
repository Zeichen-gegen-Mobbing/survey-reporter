import basicSsl from '@vitejs/plugin-basic-ssl';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

// Locally the API (Azure Functions) runs on port 7071 and the mock token issuer
// (scripts/mock-issuer.mjs) on 7072. The proxy avoids CORS in development and serves the mock
// issuer from the app's own HTTPS origin, because MSAL accepts only HTTPS authorities.
// The Host header is kept, so the mock announces its endpoints at this origin.
const proxy = {
  '/api': { target: 'http://localhost:7071', changeOrigin: true },
  '/mock-issuer': { target: 'http://127.0.0.1:7072', changeOrigin: false },
};

export default defineConfig({
  // The local dev server (and vite preview) use HTTPS with a generated, untrusted certificate.
  // Production is served by the Static Web App; this plugin doesn't change the build output.
  plugins: [react(), basicSsl()],
  server: { port: 5173, strictPort: true, proxy },
  preview: { port: 4173, strictPort: true, proxy },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}', 'config/**/*.test.ts'],
  },
});
