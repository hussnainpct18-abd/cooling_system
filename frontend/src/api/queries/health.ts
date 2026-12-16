import { useQuery } from '@tanstack/react-query';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type { HealthReport } from '../types';

/** GET /health every 60 s. 503 still carries the report (Unhealthy), so it is accepted as an answer. */
export function useHealth() {
  return useQuery({
    queryKey: queryKeys.health,
    queryFn: ({ signal }) =>
      apiFetch<HealthReport>('/health', { signal, auth: false, acceptStatuses: [503] }),
    refetchInterval: 60_000,
    retry: false,
  });
}
