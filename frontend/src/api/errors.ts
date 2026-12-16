import { toast } from 'sonner';
import type { ProblemDetails } from './types';

/**
 * Every failed API call becomes an ApiError. The API always answers errors with RFC 7807 ProblemDetails
 * (plus `traceId` and `correlationId`), so we can show the server's own message and a reference id that
 * matches the API log line.
 */
export type ApiErrorKind = 'http' | 'network' | 'timeout';

export class ApiError extends Error {
  readonly kind: ApiErrorKind;
  readonly status: number; // 0 for network/timeout
  readonly title: string;
  readonly detail?: string;
  readonly correlationId?: string;
  readonly traceId?: string;
  /** Field errors from a 400 ValidationProblemDetails, keyed by camelCase field name. */
  readonly fieldErrors: Record<string, string[]>;
  readonly retryAfterSeconds?: number;

  constructor(init: {
    kind: ApiErrorKind;
    status: number;
    title: string;
    detail?: string;
    correlationId?: string;
    traceId?: string;
    fieldErrors?: Record<string, string[]>;
    retryAfterSeconds?: number;
  }) {
    super(init.detail ?? init.title);
    this.name = 'ApiError';
    this.kind = init.kind;
    this.status = init.status;
    this.title = init.title;
    this.detail = init.detail;
    this.correlationId = init.correlationId;
    this.traceId = init.traceId;
    this.fieldErrors = init.fieldErrors ?? {};
    this.retryAfterSeconds = init.retryAfterSeconds;
  }

  /** The sentence to show a person: the server's detail if it sent one, else its title. */
  get userMessage(): string {
    if (this.kind === 'network') return "Can't reach the server. Check that the API is running.";
    if (this.kind === 'timeout') return 'The server took too long to answer.';
    return this.detail || this.title;
  }
}

export function isApiError(error: unknown): error is ApiError {
  return error instanceof ApiError;
}

function asString(value: unknown): string | undefined {
  return typeof value === 'string' && value.length > 0 ? value : undefined;
}

/** Builds an ApiError from a non-2xx response. Tolerates bodies that are not ProblemDetails (e.g. a proxy page). */
export async function errorFromResponse(response: Response): Promise<ApiError> {
  let body: ProblemDetails | undefined;
  const contentType = response.headers.get('content-type') ?? '';
  if (contentType.includes('json')) {
    try {
      body = (await response.json()) as ProblemDetails;
    } catch {
      body = undefined;
    }
  }

  const fieldErrors: Record<string, string[]> = {};
  const rawErrors = body?.['errors'];
  if (rawErrors && typeof rawErrors === 'object') {
    for (const [field, messages] of Object.entries(rawErrors as Record<string, unknown>)) {
      if (Array.isArray(messages))
        fieldErrors[field] = messages.filter((m): m is string => typeof m === 'string');
    }
  }

  const retryAfter = Number.parseInt(response.headers.get('retry-after') ?? '', 10);

  return new ApiError({
    kind: 'http',
    status: response.status,
    title: asString(body?.title) ?? (response.statusText || `Request failed (${response.status})`),
    detail: asString(body?.detail),
    correlationId: asString(body?.['correlationId']) ?? response.headers.get('x-correlation-id') ?? undefined,
    traceId: asString(body?.['traceId']),
    fieldErrors,
    retryAfterSeconds: Number.isFinite(retryAfter) ? retryAfter : undefined,
  });
}

/**
 * Standard error toast: the message, plus "Reference: <correlationId>" so a user can quote it and a
 * developer can find the exact request in the API log.
 */
export function toastApiError(error: unknown, fallback = 'Something went wrong.'): void {
  if (isApiError(error)) {
    toast.error(error.userMessage, {
      description: error.correlationId ? `Reference: ${error.correlationId}` : undefined,
    });
    return;
  }
  toast.error(fallback);
}
