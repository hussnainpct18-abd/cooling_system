import { setupServer } from 'msw/node';
import { afterAll, afterEach, beforeAll } from 'vitest';

/**
 * Mock Service Worker for tests: answers the app's real HTTP calls (/api/...) with fixtures, so a test
 * runs the same apiFetch -> TanStack Query -> component path as the browser. Each test adds its own
 * handlers with server.use(...); unknown requests fail the test.
 *
 * Import this file only in tests that need HTTP: `import { server } from '../../test/server'`.
 */
export const server = setupServer();

const nativeFetch = globalThis.fetch;

beforeAll(() => {
  server.listen({ onUnhandledRequest: 'error' });
  // The app calls relative URLs ("/api/alerts") as a browser would. Node's fetch needs an absolute URL
  // (resolved against jsdom's page address, as MSW does for the handlers' "/api/..." paths),
  // and it rejects jsdom's AbortSignal, so tests resolve the URL and drop the signal (cancellation is not
  // what these tests check). MSW has already replaced fetch at this point, so it still intercepts.
  const mswFetch = globalThis.fetch;
  globalThis.fetch = (input: RequestInfo | URL, init?: RequestInit) => {
    const url =
      typeof input === 'string' && input.startsWith('/') ? `${window.location.origin}${input}` : input;
    return mswFetch(url, { ...init, signal: undefined });
  };
});

afterEach(() => server.resetHandlers());

afterAll(() => {
  server.close();
  globalThis.fetch = nativeFetch;
});
