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
export type ReadingType = Schemas['ReadingType'];
export type ReadingPage = Schemas['WeatherReadingResponsePagedResult'];
export type FetchRunDetails = Schemas['WeatherFetchRunDetails'];
export type FetchAttempt = Schemas['WeatherFetchAttemptResponse'];
export type FetchTriggerType = Schemas['FetchTriggerType'];

// Rooms and alerts (Part 2)
export type Room = Schemas['RoomResponse'];
export type AlertItem = Schemas['AlertListItem'];
export type AlertListResponse = Schemas['AlertListResponse'];
export type AlertDetail = Schemas['AlertDetailResponse'];
export type AlertSnapshot = Schemas['AlertSnapshot'];
export type AlertEvent = Schemas['AlertEventResponse'];
export type AlertSummary = Schemas['AlertSummaryResponse'];
export type AlertSeverity = Schemas['AlertSeverity'];
export type AlertState = Schemas['AlertState'];
export type AlertSort = Schemas['AlertSort'];
export type ConditionFamily = Schemas['ConditionFamily'];
export type ResolutionReason = Schemas['ResolutionReason'];
export type AcknowledgeRequest = Schemas['AcknowledgeAlertRequest'];
export type ResolveRequest = Schemas['ResolveAlertRequest'];
export type EvaluationRun = Schemas['EvaluationRunResponse'];
export type EvaluationRunPage = Schemas['EvaluationRunResponsePagedResult'];
export type EvaluationResult = Schemas['EvaluationResult'];
export type EvaluationRunStatus = Schemas['EvaluationRunStatus'];
export type EvaluationTrigger = Schemas['EvaluationTrigger'];
export type AlertChange = Schemas['AlertChange'];
export type SimulateRequest = Schemas['SimulateWeatherRequest'];
export type SimulateResponse = Schemas['SimulateWeatherResponse'];
export type DemoStatus = Schemas['DemoStatusResponse'];

// Rooms, stock, products and administration (Part 3)
export type RoomStatus = Schemas['RoomStatus'];
export type RoomStatusChange = Schemas['RoomStatusChangeResponse'];
export type CreateRoomRequest = Schemas['CreateRoomRequest'];
export type UpdateRoomRequest = Schemas['UpdateRoomRequest'];
export type ChangeRoomStatusRequest = Schemas['ChangeRoomStatusRequest'];
export type RoomConditions = Schemas['RoomConditionsResponse'];
export type EffectiveBound = Schemas['EffectiveBound'];
export type RequirementConflict = Schemas['RequirementConflictInfo'];
export type RiskItem = Schemas['RiskItem'];
export type Requirement = Schemas['RequirementResponse'];
export type RequirementPeriod = Schemas['RequirementPeriod'];
export type CreateRequirementRequest = Schemas['CreateRequirementRequest'];
export type RoomStock = Schemas['RoomStockResponse'];
export type StockItem = Schemas['StockItemResponse'];
export type StockDirection = Schemas['StockDirection'];
export type StockMovement = Schemas['StockMovementResponse'];
export type StockMovementPage = Schemas['StockMovementResponsePagedResult'];
export type RecordMovementRequest = Schemas['RecordMovementRequest'];
export type RecordMovementResponse = Schemas['RecordMovementResponse'];
export type Product = Schemas['ProductResponse'];
export type ProductRequest = Schemas['ProductRequest'];
export type CreateLocationRequest = Schemas['CreateLocationRequest'];
export type UpdateLocationRequest = Schemas['UpdateLocationRequest'];
export type AlertRule = Schemas['AlertRuleResponse'];
export type UpdateAlertRuleRequest = Schemas['UpdateAlertRuleRequest'];
export type User = Schemas['UserResponse'];
export type CreateUserRequest = Schemas['CreateUserRequest'];
export type UpdateUserRequest = Schemas['UpdateUserRequest'];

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
