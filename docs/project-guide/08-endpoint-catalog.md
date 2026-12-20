# 8. Endpoint catalog

[← Index](../project-guide.md)

There are 44 controller endpoints plus `/health` = **45**. They are listed from the `[Http*]` attributes in `src/StorageAlerts.Api/Controllers/*.cs`.

How to read the table:
- "Any" means any logged-in user (the fallback policy, `AuthSetup.cs:55`).
- "Admin" means `[Authorize(Roles = Administrator)]`.
- "Mgr+Admin" means RegionalManager or Administrator.
- "Used by frontend" names the hook in `frontend/src/api/queries/`.

| Method | Route | Roles | Purpose | Controller.Method (line) | Tables touched | Used by frontend |
|---|---|---|---|---|---|---|
| POST | `/api/auth/login` | Anonymous | Log in, get a JWT | `AuthController.Login` (L34) | users (R) | `login` (auth.ts:5) |
| GET | `/api/auth/me` | Any | Current user from the token claims | `AuthController.Me` (L49) | – | **No** (`fetchCurrentUser` unused) |
| GET | `/api/alerts` | Any | Search/page alerts; `changedSinceUtc` for polling | `AlertsController` (L37) | alerts, rooms, locations (R) | `useAlertList`, `fetchAlerts` (polling) |
| GET | `/api/alerts/summary` | Any | Counts + `serverTimeUtc` | `AlertsController` (L49) | alerts, rooms (R) | `useAlertSummary` |
| GET | `/api/alerts/{id:long}` | Any | Detail + events + readings | `AlertsController` (L59) | alerts, alert_events, users, weather_readings (R) | `useAlertDetail` |
| POST | `/api/alerts/{id}/acknowledge` | Any | Acknowledge (note optional) | `AlertsController` (L76) | alerts (W, FOR UPDATE), alert_events (W) | `useAlertAction` |
| POST | `/api/alerts/{id}/resolve` | Mgr+Admin (L99) | Resolve (note required) | `AlertsController` (L98) | alerts (W), alert_events (W) | `useAlertAction` |
| GET | `/api/alerts/evaluations` | Any | Evaluation run history | `AlertsController` (L117) | alert_evaluation_runs (R) | `useEvaluationRuns` |
| POST | `/api/alerts/evaluations` | Admin (L133) | Run the rule engine now (202 / 409) | `AlertsController.RunEvaluation` (L132) | all rule-engine tables | `useRunEvaluation` |
| GET | `/api/alert-rules` | Admin (class L13) | List the 10 rules | `AlertRulesController` (L25) | alert_rules (R) | `useAlertRules` |
| PUT | `/api/alert-rules/{code}` | Admin | Edit on/off, severity, margin, lookahead | `AlertRulesController` (L34) | alert_rules (W) | `useUpdateAlertRule` |
| GET | `/api/demo/status` | Any (404 if disabled) | Is the demo tool on? | `DemoController` (L29) | – | `useDemoStatus` |
| POST | `/api/demo/weather-readings` | Admin (L48) | Simulate a reading and evaluate | `DemoController` (L47) | weather_fetch_runs, weather_readings, weather_fetch_attempts (W) + rule engine | `useSimulateWeather` |
| GET | `/api/locations` | Any; `includeInactive` → Admin or 403 | List cities | `LocationsController.GetAll` (L30) | locations (R) | `useLocations`, `useAllLocations` |
| GET | `/api/locations/{id:int}` | Any | One city | `LocationsController` (L51) | locations (R) | **No** |
| POST | `/api/locations` | Admin (L77) | Create (201) | `LocationsController` (L76) | locations (W) | `useSaveLocation` |
| PUT | `/api/locations/{id}` | Admin (L102) | Update; 409 if deactivating with active rooms | `LocationsController` (L101) | locations (W), rooms (R) | `useSaveLocation` |
| DELETE | `/api/locations/{id}` | Admin (L121) | Deactivate (204 / 409) | `LocationsController` (L120) | locations (W), rooms (R) | `useDeactivateLocation` |
| GET | `/api/products` | Any (**no** role check on `includeInactive`) | List products | `ProductsController.GetAll` (L25) | products, stock_movements (R) | `useProducts` |
| GET | `/api/products/{id:int}` | Any | One product | `ProductsController` (L34) | products (R) | **No** |
| POST | `/api/products` | Admin (L48) | Create (201) | `ProductsController` (L47) | products (W) | `useSaveProduct` |
| PUT | `/api/products/{id}` | Admin (L67) | Update; 409 if deactivating while held | `ProductsController` (L66) | products (W), stock_movements (R) | `useSaveProduct` |
| DELETE | `/api/products/{id}` | Admin (L85) | Deactivate (204 / 409) | `ProductsController` (L84) | products (W), stock_movements (R) | `useDeactivateProduct` |
| GET | `/api/rooms` | Any (operator sees assigned only) | List rooms | `RoomsController` (L33) | rooms, locations, room_requirements, user_room_assignments (R) | `useRooms`, `useRoomList` |
| GET | `/api/rooms/{id:int}` | Any + RoomAccess | One room | `RoomsController` (L44) | rooms, room_requirements (R) | `useRoom` |
| POST | `/api/rooms` | Admin (L56) | Create room + first requirement (201) | `RoomsController` (L55) | rooms, room_requirements (W, one tx) | `useSaveRoom` |
| PUT | `/api/rooms/{id}` | Admin (L75) | Edit room fields | `RoomsController` (L74) | rooms (W) | `useSaveRoom` |
| PUT | `/api/rooms/{id}/status` | Admin (L94) | Active / Maintenance / Offline (409 if engine busy) | `RoomsController` (L93) | rooms, alerts, alert_events (W, one tx) | `useChangeRoomStatus` |
| DELETE | `/api/rooms/{id}` | Admin (L109) | Deactivate (**200** + body) | `RoomsController` (L108) | rooms, alerts, alert_events (W) | `useDeactivateRoom` |
| GET | `/api/rooms/{id}/requirements` | Any + RoomAccess | Requirement history | `RoomsController` (L120) | room_requirements, users (R) | `useRoomRequirements` |
| POST | `/api/rooms/{id}/requirements` | Admin (L137) | Add a requirement (201 / 409) | `RoomsController` (L136) | room_requirements (W) | `useAddRequirement` |
| GET | `/api/rooms/{id}/conditions?withProductId` | Any + RoomAccess | Effective limits, conflicts, next risk | `RoomsController` (L160) | rooms, room_requirements, stock_movements, products, weather_readings (R) | `useRoomConditions` |
| GET | `/api/rooms/{id}/stock?asOfUtc` | Any + RoomAccess | Stock per product at a time | `RoomsController` (L173) | stock_movements, products (R) | `useRoomStock` |
| GET | `/api/rooms/{id}/stock-movements` | Any + RoomAccess | Movement history (paged) | `RoomsController` (L187) | stock_movements, products, users (R) | `useRoomMovements` |
| POST | `/api/rooms/{id}/stock-movements` | Any + RoomAccess | Record In/Out (201 / 422) | `RoomsController` (L205) | rooms (FOR UPDATE), stock_movements (W) | `useRecordMovement` |
| GET | `/api/users` | Admin (class L13) | List users + assigned rooms | `UsersController` (L25) | users, user_room_assignments, rooms (R) | `useUsers` |
| POST | `/api/users` | Admin | Create user (201, no Location header) | `UsersController` (L34) | users, user_room_assignments (W) | `useCreateUser` |
| PUT | `/api/users/{id}` | Admin | Edit (422 for self-demotion) | `UsersController` (L50) | users, user_room_assignments (W) | `useUpdateUser` |
| POST | `/api/users/{id}/reset-password` | Admin | New password (204) | `UsersController` (L67) | users (W) | `useResetPassword` |
| GET | `/api/weather/readings` | Any | Readings (paged, filtered) | `WeatherController` (L32) | weather_readings (R) | `useWeatherReadings` |
| GET | `/api/locations/{id}/weather/latest` | Any | Latest observation + forecast + `isStale` | `WeatherController` (L52) | weather_readings, weather_fetch_attempts, locations (R) | `useLatestWeatherForLocations` |
| GET | `/api/weather/fetch-runs` | Any | Fetch run history | `WeatherController` (L64) | weather_fetch_runs (R) | `useFetchRuns`, `useFetchRunPage` |
| GET | `/api/weather/fetch-runs/{id:long}` | Any | One run + attempts | `WeatherController` (L79) | weather_fetch_runs, weather_fetch_attempts (R) | `useFetchRun` |
| POST | `/api/weather/fetch-runs` | Admin (L98) | Fetch now (202 / 409) | `WeatherController.TriggerFetchRun` (L97) | weather_* (W) + rule engine | `useTriggerFetchRun` |
| GET | `/health` | Anonymous (`Program.cs:67-68`) | DB + weather freshness | health checks | weather_fetch_runs / attempts (R) | `useHealth` |

Endpoints the frontend never calls: `GET /api/auth/me`, `GET /api/locations/{id}`, `GET /api/products/{id}`. They are used by Swagger and "other systems" only.
