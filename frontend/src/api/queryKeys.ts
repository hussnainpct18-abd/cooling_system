/** All TanStack Query keys in one place, so invalidation after a mutation cannot miss one by a typo. */
export const queryKeys = {
  me: ['auth', 'me'] as const,
  locations: ['locations'] as const,
  latestWeather: (locationId: number) => ['weather', 'latest', locationId] as const,
  latestWeatherAll: ['weather', 'latest'] as const,
  fetchRuns: (pageSize: number) => ['weather', 'fetch-runs', { pageSize }] as const,
  fetchRunsAll: ['weather', 'fetch-runs'] as const,
  health: ['health'] as const,
};
