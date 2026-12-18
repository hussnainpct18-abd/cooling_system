import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiFetch } from '../client';
import { isApiError } from '../errors';
import { queryKeys } from '../queryKeys';
import type { DemoStatus, SimulateRequest, SimulateResponse } from '../types';

/**
 * GET /api/demo/status. The API answers 404 when Demo:Enabled is false, so 404 simply means "disabled"
 * (not an error). Only asked for Administrators: nobody else may use the tool.
 */
export function useDemoStatus(enabled: boolean) {
  return useQuery({
    queryKey: queryKeys.demoStatus,
    queryFn: async ({ signal }): Promise<DemoStatus> => {
      try {
        return await apiFetch<DemoStatus>('/api/demo/status', { signal });
      } catch (error) {
        if (isApiError(error) && error.status === 404) return { enabled: false };
        throw error;
      }
    },
    enabled,
    retry: false,
    staleTime: Infinity,
  });
}

/** POST /api/demo/weather-readings: store a simulated reading, run the rule engine, report what changed. */
export function useSimulateWeather() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: SimulateRequest) =>
      apiFetch<SimulateResponse>('/api/demo/weather-readings', { method: 'POST', body: request }),
    onSuccess: () => {
      // New reading + new fetch run + changed alerts: refresh every screen that shows them.
      void queryClient.invalidateQueries({ queryKey: queryKeys.alertsAll });
      void queryClient.invalidateQueries({ queryKey: ['weather'] });
    },
  });
}
