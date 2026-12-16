/**
 * Short names for the generated API types. Every shape here comes from src/api/generated/schema.ts,
 * which `npm run gen:api` builds from the API's own Swagger document; nothing is typed by hand except
 * /health, which is not part of Swagger (see HealthReport below).
 */
import type { components } from './generated/schema';

type Schemas = components['schemas'];

export type LocationResponse = Schemas['LocationResponse'];
export type LatestWeatherResponse = Schemas['LatestWeatherResponse'];
export type WeatherReading = Schemas['WeatherReadingResponse'];
export type WeatherFreshness = Schemas['WeatherFreshness'];
export type FetchRunSummary = Schemas['WeatherFetchRunSummary'];
export type FetchRunPage = Schemas['WeatherFetchRunSummaryPagedResult'];
export type FetchRunStatus = Schemas['FetchRunStatus'];
export type LoginRequest = Schemas['LoginRequest'];
export type LoginResponse = Schemas['LoginResponse'];
export type CurrentUser = Schemas['CurrentUserResponse'];
export type UserRole = Schemas['UserRole'];
export type ProblemDetails = Schemas['ProblemDetails'];

/**
 * Hand-written on purpose: /health is a plain ASP.NET health-check endpoint, not a controller, so it is not
 * in the Swagger document. Matches src/StorageAlerts.Api/Health/HealthResponseWriter.cs.
 */
export interface HealthReport {
  status: 'Healthy' | 'Degraded' | 'Unhealthy';
  totalDurationMs: number;
  checks: Array<{
    name: string;
    status: 'Healthy' | 'Degraded' | 'Unhealthy';
    description?: string | null;
    durationMs: number;
  }>;
}
