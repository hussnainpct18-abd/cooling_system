import type { AlertListParams } from './queries/alerts';
import type { MovementParams, RoomListParams } from './queries/rooms';
import type { ReadingParams } from './queries/weatherReadings';

/** All TanStack Query keys in one place, so invalidation after a mutation cannot miss one by a typo. */
export const queryKeys = {
  me: ['auth', 'me'] as const,
  locations: ['locations'] as const,
  locationsAdmin: ['locations', 'including-inactive'] as const,

  // Rooms. Everything about rooms starts with ['rooms'], so one invalidate refreshes all room views.
  roomsAll: ['rooms'] as const,
  rooms: (locationId?: number) => ['rooms', 'by-location', locationId ?? 'all'] as const,
  roomList: (params: RoomListParams) => ['rooms', 'list', params] as const,
  room: (id: number) => ['rooms', 'detail', id] as const,
  roomConditions: (id: number, withProductId?: number) =>
    ['rooms', 'conditions', id, withProductId ?? 'none'] as const,
  roomRequirements: (id: number) => ['rooms', 'requirements', id] as const,
  roomStock: (id: number, asOfUtc?: string) => ['rooms', 'stock', id, asOfUtc ?? 'now'] as const,
  roomMovements: (id: number, params: MovementParams) => ['rooms', 'movements', id, params] as const,

  products: (includeInactive: boolean) => ['products', { includeInactive }] as const,
  productsAll: ['products'] as const,
  alertRules: ['admin', 'alert-rules'] as const,
  users: ['admin', 'users'] as const,
  latestWeather: (locationId: number) => ['weather', 'latest', locationId] as const,
  latestWeatherAll: ['weather', 'latest'] as const,
  fetchRuns: (pageSize: number) => ['weather', 'fetch-runs', { pageSize }] as const,
  fetchRunPage: (page: number, pageSize: number) => ['weather', 'fetch-runs', { page, pageSize }] as const,
  fetchRun: (id: number) => ['weather', 'fetch-runs', 'detail', id] as const,
  fetchRunsAll: ['weather', 'fetch-runs'] as const,
  readings: (params: ReadingParams) => ['weather', 'readings', params] as const,
  readingsAll: ['weather', 'readings'] as const,
  health: ['health'] as const,

  // Alerts. Every list key starts with ['alerts', 'list'] and carries its API params, so the poller can
  // find every cached list and merge changes using that list's own filters.
  alertsAll: ['alerts'] as const,
  alertLists: ['alerts', 'list'] as const,
  alertList: (params: AlertListParams) => ['alerts', 'list', params] as const,
  alertDetail: (id: number) => ['alerts', 'detail', id] as const,
  alertSummary: ['alerts', 'summary'] as const,
  evaluations: (page: number, pageSize: number, fetchRunId?: number) =>
    ['alerts', 'evaluations', { page, pageSize, fetchRunId }] as const,
  evaluationsAll: ['alerts', 'evaluations'] as const,
  demoStatus: ['demo', 'status'] as const,
};
