import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type {
  AlertListResponse,
  AlertSeverity,
  AlertSort,
  AlertState,
  AlertSummary,
  ConditionFamily,
} from '../types';

/**
 * Exactly the query parameters GET /api/alerts understands (times already converted to UTC).
 * The list key contains this object, so the poller can merge changes with each list's own filters.
 */
export interface AlertListParams {
  state: AlertState[];
  severity: AlertSeverity[];
  family: ConditionFamily[];
  locationId?: number;
  roomId?: number;
  raisedFromUtc?: string;
  raisedToUtc?: string;
  search?: string;
  sort: AlertSort;
  page: number;
  pageSize: number;
}

/** Builds "?state=Open&state=Acknowledged&..." (lists are repeated keys, which ASP.NET binds to a List). */
export function alertQueryString(params: Partial<AlertListParams> & { changedSinceUtc?: string }): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === '') continue;
    if (Array.isArray(value)) value.forEach((v) => search.append(key, String(v)));
    else search.set(key, String(value));
  }
  const text = search.toString();
  return text ? `?${text}` : '';
}

export function fetchAlerts(
  params: Partial<AlertListParams> & { changedSinceUtc?: string },
  signal?: AbortSignal,
): Promise<AlertListResponse> {
  return apiFetch<AlertListResponse>(`/api/alerts${alertQueryString(params)}`, { signal });
}

/** GET /api/alerts with the page's filters. Keeps the previous page on screen while the next one loads. */
export function useAlertList(params: AlertListParams) {
  return useQuery({
    queryKey: queryKeys.alertList(params),
    queryFn: ({ signal }) => fetchAlerts(params, signal),
    placeholderData: keepPreviousData,
    // No refetchInterval: useAlertPolling merges changes every 60 s instead of reloading whole pages.
    staleTime: Infinity,
  });
}

/** GET /api/alerts/summary: counts for the KPI chips, the dock badge and the tab title. Every 60 s. */
export function useAlertSummary() {
  return useQuery({
    queryKey: queryKeys.alertSummary,
    queryFn: ({ signal }) => apiFetch<AlertSummary>('/api/alerts/summary', { signal }),
    refetchInterval: 60_000,
    refetchIntervalInBackground: false,
  });
}
