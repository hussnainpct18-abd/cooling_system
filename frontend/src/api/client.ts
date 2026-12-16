import { toast } from 'sonner';
import { getAccessToken } from '../auth/session';
import { ApiError, errorFromResponse } from './errors';

/**
 * The one place that talks HTTP. Adds the base URL and the Bearer token, turns every failure into an
 * ApiError, and reports 401/403 centrally so screens do not each re-implement it.
 *
 * Base URL: empty by default, so calls go to /api/... on the same origin (the Vite dev proxy forwards them
 * to the API). Set VITE_API_BASE_URL only when the API is on another origin (then CORS must allow it).
 */
const BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '');
const TIMEOUT_MS = 20_000;

type UnauthorizedHandler = (error: ApiError) => void;
let onUnauthorized: UnauthorizedHandler | null = null;

/** The AuthProvider registers this: clear the session, go to /login, say "Session expired". */
export function setUnauthorizedHandler(handler: UnauthorizedHandler | null): void {
  onUnauthorized = handler;
}

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE';
  body?: unknown;
  signal?: AbortSignal;
  /** false for the login call: a 401 there means "wrong password", not "session expired". */
  auth?: boolean;
  /** Extra non-2xx statuses whose JSON body is still a normal answer (e.g. /health returns 503 + report). */
  acceptStatuses?: number[];
}

export async function apiFetch<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { method = 'GET', body, signal, auth = true, acceptStatuses = [] } = options;

  const headers: Record<string, string> = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const token = auth ? getAccessToken() : null;
  if (token) headers['Authorization'] = `Bearer ${token}`;

  // Our own timeout, combined with the caller's signal (TanStack Query cancels on unmount).
  const timeout = AbortSignal.timeout(TIMEOUT_MS);
  const combined = signal ? AbortSignal.any([signal, timeout]) : timeout;

  let response: Response;
  try {
    response = await fetch(`${BASE_URL}${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: combined,
    });
  } catch (cause) {
    if (signal?.aborted) throw cause; // the caller cancelled: not an error to show
    const isTimeout = timeout.aborted;
    throw new ApiError({
      kind: isTimeout ? 'timeout' : 'network',
      status: 0,
      title: isTimeout ? 'Request timed out' : "Can't reach the server",
    });
  }

  if (response.ok || acceptStatuses.includes(response.status)) {
    if (response.status === 204) return undefined as T;
    const text = await response.text();
    return (text ? JSON.parse(text) : undefined) as T;
  }

  const error = await errorFromResponse(response);

  if (error.status === 401 && token) {
    // We sent a token and the server refused it: it expired or was revoked.
    onUnauthorized?.(error);
  } else if (error.status === 403) {
    toast.error("You don't have permission for this", {
      description: error.correlationId ? `Reference: ${error.correlationId}` : undefined,
    });
  }

  throw error;
}
