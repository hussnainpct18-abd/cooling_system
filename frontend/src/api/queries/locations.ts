import { useQuery } from '@tanstack/react-query';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type { LocationResponse } from '../types';

/** GET /api/locations: the active locations (the API already leaves out deactivated ones). */
export function useLocations() {
  return useQuery({
    queryKey: queryKeys.locations,
    queryFn: ({ signal }) => apiFetch<LocationResponse[]>('/api/locations', { signal }),
    staleTime: 5 * 60_000, // locations change rarely
  });
}
