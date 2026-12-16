import { useMutation, useQueries, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type { FetchRunPage, FetchRunSummary, LatestWeatherResponse } from '../types';

/** The worker fetches every 60 minutes by default (Weather:IntervalMinutes); re-reading every 5 minutes keeps "x min ago" honest. */
const WEATHER_REFRESH_MS = 5 * 60_000;

/**
 * GET /api/locations/{id}/weather/latest for each location, in parallel (one query per city, so one slow or
 * failing city does not hide the others). There is no batch endpoint; with 4–10 cities this is fine.
 */
export function useLatestWeatherForLocations(locationIds: number[]) {
  return useQueries({
    queries: locationIds.map((id) => ({
      queryKey: queryKeys.latestWeather(id),
      queryFn: ({ signal }: { signal: AbortSignal }) =>
        apiFetch<LatestWeatherResponse>(`/api/locations/${id}/weather/latest`, { signal }),
      refetchInterval: WEATHER_REFRESH_MS,
      staleTime: 60_000,
    })),
  });
}

/** GET /api/weather/fetch-runs?pageSize=N: newest runs first. */
export function useFetchRuns(pageSize = 1) {
  return useQuery({
    queryKey: queryKeys.fetchRuns(pageSize),
    queryFn: ({ signal }) =>
      apiFetch<FetchRunPage>(`/api/weather/fetch-runs?pageSize=${pageSize}`, { signal }),
    refetchInterval: 60_000,
  });
}

/**
 * POST /api/weather/fetch-runs (Administrator only; the server enforces it). Runs synchronously and answers
 * 202 with the finished run, 409 if another run holds the lock. On success every weather query is refreshed.
 */
export function useTriggerFetchRun() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => apiFetch<FetchRunSummary>('/api/weather/fetch-runs', { method: 'POST' }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.fetchRunsAll });
      void queryClient.invalidateQueries({ queryKey: queryKeys.latestWeatherAll });
    },
  });
}
