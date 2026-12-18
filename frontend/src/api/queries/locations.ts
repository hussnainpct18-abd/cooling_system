import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type { CreateLocationRequest, LocationResponse, UpdateLocationRequest } from '../types';

/** GET /api/locations: the active locations (the API already leaves out deactivated ones). */
export function useLocations() {
  return useQuery({
    queryKey: queryKeys.locations,
    queryFn: ({ signal }) => apiFetch<LocationResponse[]>('/api/locations', { signal }),
    staleTime: 5 * 60_000, // locations change rarely
  });
}

/** GET /api/locations?includeInactive=true: also the deactivated ones (Administrator only). */
export function useAllLocations(enabled: boolean) {
  return useQuery({
    queryKey: queryKeys.locationsAdmin,
    queryFn: ({ signal }) => apiFetch<LocationResponse[]>('/api/locations?includeInactive=true', { signal }),
    enabled,
  });
}

/** POST /api/locations (id undefined) or PUT /api/locations/{id}. Administrator only. */
export function useSaveLocation(id?: number) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: CreateLocationRequest | UpdateLocationRequest) =>
      id === undefined
        ? apiFetch<LocationResponse>('/api/locations', { method: 'POST', body })
        : apiFetch<LocationResponse>(`/api/locations/${id}`, { method: 'PUT', body }),
    onSuccess: (location, body) => {
      const reactivated = 'isActive' in body && body.isActive === true;
      toast.success(
        id === undefined
          ? `${location.name} created`
          : reactivated
            ? `${location.name} reactivated`
            : `${location.name} saved`,
      );
      // ['locations'] is the prefix of both location keys.
      void queryClient.invalidateQueries({ queryKey: queryKeys.locations });
      void queryClient.invalidateQueries({ queryKey: queryKeys.roomsAll });
    },
  });
}

export function useDeactivateLocation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (location: LocationResponse) =>
      apiFetch<void>(`/api/locations/${location.id}`, { method: 'DELETE' }),
    onSuccess: (_, location) => {
      toast.success(`${location.name} deactivated`);
      void queryClient.invalidateQueries({ queryKey: queryKeys.locations });
    },
  });
}
