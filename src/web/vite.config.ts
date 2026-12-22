import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

// Locally the API (Azure Functions) runs on port 7071. The proxy avoids CORS in development.
const apiProxy = {
  '/api': { target: 'http://localhost:7071', changeOrigin: true },
};

export default defineConfig({
  plugins: [react()],
  server: { port: 5173, strictPort: true, proxy: apiProxy },
  preview: { port: 4173, strictPort: true, proxy: apiProxy },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}', 'scripts/**/*.test.ts'],
  },
});
