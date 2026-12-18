import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type { FetchRunDetails, FetchRunPage } from '../types';

/** While any run on screen is still Running, re-read every 10 s; otherwise stop polling. */
export const RUNNING_REFRESH_MS = 10_000;

export function runsRefetchInterval(page: FetchRunPage | undefined): number | false {
  return page?.items.some((r) => r.status === 'Running') ? RUNNING_REFRESH_MS : false;
}

/** GET /api/weather/fetch-runs?page=&pageSize=: run history, newest first. */
export function useFetchRunPage(page: number, pageSize: number) {
  return useQuery({
    queryKey: queryKeys.fetchRunPage(page, pageSize),
    queryFn: ({ signal }) =>
      apiFetch<FetchRunPage>(`/api/weather/fetch-runs?page=${page}&pageSize=${pageSize}`, { signal }),
    placeholderData: keepPreviousData,
    refetchInterval: (query) => runsRefetchInterval(query.state.data),
  });
}

/** GET /api/weather/fetch-runs/{id}: the run and one attempt per city. Polls while Running. */
export function useFetchRun(id: number) {
  return useQuery({
    queryKey: queryKeys.fetchRun(id),
    queryFn: ({ signal }) => apiFetch<FetchRunDetails>(`/api/weather/fetch-runs/${id}`, { signal }),
    enabled: id > 0,
    refetchInterval: (query) => (query.state.data?.run.status === 'Running' ? RUNNING_REFRESH_MS : false),
  });
}
