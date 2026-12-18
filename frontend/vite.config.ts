/// <reference types="vitest/config" />
import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';

// Dev server proxy: the browser calls /api/... on the Vite origin, Vite forwards it to the API.
// One origin for the browser = no CORS needed in development.
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const apiTarget = env.VITE_DEV_API_TARGET || 'http://localhost:5080';

  return {
    plugins: [react()],
    server: {
      port: 5173,
      strictPort: true,
      proxy: {
        '/api': { target: apiTarget, changeOrigin: true },
        '/health': { target: apiTarget, changeOrigin: true },
      },
    },
    build: {
      // The 3D globe (three.js) is big; it is loaded only on the Overview and Login pages.
      chunkSizeWarningLimit: 2000,
    },
    test: {
      environment: 'jsdom',
      globals: true,
      setupFiles: ['./src/test/setup.ts'],
      // Playwright specs live in e2e/ and run with `npm run e2e`, not vitest.
      include: ['src/**/*.test.{ts,tsx}'],
      css: false,
    },
  };
});
