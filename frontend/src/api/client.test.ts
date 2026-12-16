import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { resetSessionCacheForTests, saveSession } from '../auth/session';
import { apiFetch, setUnauthorizedHandler } from './client';
import { ApiError } from './errors';

const toastError = vi.hoisted(() => vi.fn());
vi.mock('sonner', () => ({ toast: { error: toastError, warning: vi.fn(), success: vi.fn() } }));

function jsonResponse(status: number, body: unknown, headers: Record<string, string> = {}) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/problem+json', ...headers },
  });
}

function signIn() {
  saveSession({
    accessToken: 'token-123',
    expiresAtUtc: new Date(Date.now() + 3600_000).toISOString(),
    user: { id: 1, username: 'admin', displayName: 'Demo Administrator', role: 'Administrator' },
  });
}

describe('apiFetch', () => {
  const fetchMock = vi.fn<typeof fetch>();

  beforeEach(() => {
    resetSessionCacheForTests();
    vi.stubGlobal('fetch', fetchMock);
  });
  afterEach(() => {
    fetchMock.mockReset();
    toastError.mockReset();
    setUnauthorizedHandler(null);
    vi.unstubAllGlobals();
  });

  it('sends the Bearer token and returns the JSON body', async () => {
    signIn();
    fetchMock.mockResolvedValue(
      new Response(JSON.stringify([{ id: 1 }]), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    );

    const result = await apiFetch<Array<{ id: number }>>('/api/locations');

    expect(result).toEqual([{ id: 1 }]);
    const init = fetchMock.mock.calls[0]![1]!;
    expect((init.headers as Record<string, string>)['Authorization']).toBe('Bearer token-123');
  });

  it('turns ProblemDetails into an ApiError with detail, correlationId and field errors', async () => {
    fetchMock.mockResolvedValue(
      jsonResponse(400, {
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: { name: ['Name is required.'] },
        traceId: '00-abc-01',
        correlationId: 'corr-42',
      }),
    );

    const error = await apiFetch('/api/locations', { method: 'POST', body: {} }).catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    const apiError = error as ApiError;
    expect(apiError.status).toBe(400);
    expect(apiError.correlationId).toBe('corr-42');
    expect(apiError.traceId).toBe('00-abc-01');
    expect(apiError.fieldErrors).toEqual({ name: ['Name is required.'] });
    expect(apiError.userMessage).toBe('One or more validation errors occurred.');
  });

  it('prefers detail over title and reads Retry-After', async () => {
    fetchMock.mockResolvedValue(
      jsonResponse(
        503,
        { title: 'Service unavailable', detail: 'The database is not reachable.' },
        { 'Retry-After': '30' },
      ),
    );
    const error = (await apiFetch('/api/locations').catch((e: unknown) => e)) as ApiError;
    expect(error.userMessage).toBe('The database is not reachable.');
    expect(error.retryAfterSeconds).toBe(30);
  });

  it('calls the unauthorized handler on 401 when a token was sent', async () => {
    signIn();
    const handler = vi.fn();
    setUnauthorizedHandler(handler);
    fetchMock.mockResolvedValue(
      jsonResponse(401, { title: 'Unauthorized', detail: 'Your session has expired. Please log in again.' }),
    );

    await expect(apiFetch('/api/locations')).rejects.toBeInstanceOf(ApiError);
    expect(handler).toHaveBeenCalledOnce();
  });

  it('does NOT treat a 401 from login (no token sent) as an expired session', async () => {
    const handler = vi.fn();
    setUnauthorizedHandler(handler);
    fetchMock.mockResolvedValue(
      jsonResponse(401, { title: 'Unauthorized', detail: 'Invalid username or password.' }),
    );

    const error = (await apiFetch('/api/auth/login', { method: 'POST', body: {}, auth: false }).catch(
      (e: unknown) => e,
    )) as ApiError;
    expect(error.userMessage).toBe('Invalid username or password.');
    expect(handler).not.toHaveBeenCalled();
  });

  it('shows the permission toast on 403', async () => {
    signIn();
    fetchMock.mockResolvedValue(jsonResponse(403, { title: 'Forbidden', correlationId: 'corr-7' }));
    await expect(apiFetch('/api/weather/fetch-runs', { method: 'POST' })).rejects.toMatchObject({
      status: 403,
    });
    expect(toastError).toHaveBeenCalledWith("You don't have permission for this", {
      description: 'Reference: corr-7',
    });
  });

  it('reports a network failure as kind "network"', async () => {
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch'));
    const error = (await apiFetch('/api/locations').catch((e: unknown) => e)) as ApiError;
    expect(error.kind).toBe('network');
    expect(error.userMessage).toContain("Can't reach the server");
  });

  it('accepts listed non-2xx statuses as answers (health 503)', async () => {
    fetchMock.mockResolvedValue(
      new Response(JSON.stringify({ status: 'Unhealthy', checks: [] }), {
        status: 503,
        headers: { 'Content-Type': 'application/json' },
      }),
    );
    await expect(apiFetch('/health', { acceptStatuses: [503], auth: false })).resolves.toMatchObject({
      status: 'Unhealthy',
    });
  });
});
