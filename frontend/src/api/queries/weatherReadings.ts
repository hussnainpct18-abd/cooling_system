import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type { ReadingPage, ReadingType } from '../types';

/** Query parameters of GET /api/weather/readings (times in UTC). */
export interface ReadingParams {
  locationId?: number;
  type?: ReadingType;
  fromUtc?: string;
  toUtc?: string;
  page: number;
  pageSize: number;
}

/** GET /api/weather/readings: one page, newest valid_at first (the API's fixed order). */
export function useWeatherReadings(params: ReadingParams) {
  return useQuery({
    queryKey: queryKeys.readings(params),
    queryFn: ({ signal }) => {
      const search = new URLSearchParams();
      Object.entries(params).forEach(([k, v]) => v !== undefined && v !== '' && search.set(k, String(v)));
      return apiFetch<ReadingPage>(`/api/weather/readings?${search.toString()}`, { signal });
    },
    placeholderData: keepPreviousData,
  });
}
