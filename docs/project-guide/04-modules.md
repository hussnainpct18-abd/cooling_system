# 4. Modules

[← Index](../project-guide.md)

There are 20 modules. Each one follows the same pattern:
- **a)** what it does
- **b)** who can use it
- **c)** files
- **d)** rules
- **e)** tables
- **f)** what breaks without it
- **g)** limits

Short names used below:
- `Api/` = `src/StorageAlerts.Api/`
- `App/` = `src/StorageAlerts.Application/`
- `Infra/` = `src/StorageAlerts.Infrastructure/`
- `fe/` = `frontend/src/`

Every backend endpoint needs a logged-in user, unless it says `[AllowAnonymous]`. The fallback policy is set in `Api/Auth/AuthSetup.cs:55`.

---

## 4.1 Auth & Roles

**a) What.**
- Checks a username and password, and gives back a signed **JWT** (a "wristband" that says who you are and your role).
- Every later request shows the wristband.
- **Analogy:** a festival wristband. The guard at each tent only looks at the colour; he does not phone the ticket office.

**b) Who.**
- Login is anonymous (`Api/Controllers/AuthController.cs:34-35`). `GET /api/auth/me` needs any logged-in user.
- Frontend:
  - `fe/auth/RequireAuth.tsx` wraps the whole app shell (`fe/routes.tsx:186`);
  - `/login` is public (`routes.tsx:182`).

**c) Files.**
- API: `AuthController.cs`, `Api/Auth/AuthSetup.cs`, `ApiControllerBase.cs` (`CurrentUserId` L21, `CurrentActor` L27).
- App: `App/Auth/AuthService.cs`, `LoginRequestValidator.cs`, `IAuthAbstractions.cs`, `App/Common/Actor.cs`.
- Infra: `Infra/Auth/JwtTokenIssuer.cs`, `AspNetPasswordHasher.cs`, `JwtOptions.cs`.
- FE: `fe/auth/*` (AuthProvider, session, jwt, roles, RequireAuth, RequireRole), `fe/features/auth/LoginPage.tsx`, `loginSchema.ts`, `DemoAccounts.tsx`, `fe/api/queries/auth.ts`.

**d) Rules.**
- One error message for wrong user, wrong password and disabled user (`AuthService.cs:20`, `:47-52`). This stops attackers from finding out which usernames exist.
- Token claims are sub, unique_name, name and role. Inbound claim mapping is off (`AuthSetup.cs:32`). Role claim type is set at L44.
- Clock skew is 30 s. Expiry is `Jwt:ExpiryMinutes` = 60 (`appsettings.json`).
- The frontend stores the session in `sessionStorage` key `coldwatch.session` (`fe/auth/session.ts:18`).
- On a 401, the frontend ends the session (`fe/auth/AuthProvider.tsx:47`) and clears the query cache (L30).

**e) Tables.** Reads `users`.

**f) If removed.** Every endpoint returns 401, because of the fallback policy. No one can do anything.

**g) Limits.**
- No refresh token: after 60 min the user must log in again.
- No logout on the server: a token stays valid until it expires.
- No `jti` claim and no revocation list.
- `GET /api/auth/me` exists but the frontend never calls it (`fetchCurrentUser` is unused, `fe/api/queries/auth.ts:10`).

---

## 4.2 Locations

**a) What.**
- The list of cities: name, country, coordinates, time zone.
- **Analogy:** pins on a wall map.

**b) Who.**
- Reading: anyone logged in. `?includeInactive=true` needs Admin, otherwise 403 (`Api/Controllers/LocationsController.cs:30`).
- Writing: Admin (L77, L102, L121).
- FE: `fe/features/master-data/LocationsTab.tsx` uses an inline `hasRole('Administrator')` for the buttons.

**c) Files.**
- `LocationsController.cs`
- `App/Locations/LocationService.cs`, `LocationRequestValidators.cs`, `ILocationRepository.cs`, `LocationDtos.cs`
- `App/Common/TimeZoneValidation.cs`
- `Infra/Repositories/LocationRepository.cs`
- FE: `LocationsTab.tsx`, `PointPreview.tsx`, `fe/api/queries/locations.ts`

**d) Rules.**
- Name + country must be unique (409).
- The time zone must be a real IANA zone (`TimeZoneValidation.cs`).
- Deactivate, or set inactive by update, is refused while active rooms exist (`LocationService.cs:113`, `:153`).

**e) Tables.** Writes `locations`. Reads `rooms` for the "has rooms" check.

**f) If removed.** No cities means no weather fetch, no rooms (FK), no overview map.

**g) Limits.**
- `GET /api/locations/{id}` is not used by the frontend.
- The frontend uses the **first** location's time zone for global things like the clock and "today" (Issue I-19).

---

## 4.3 Storage Rooms

**a) What.**
- A cold room in a city: code, name, machine capacities, status.
- **Analogy:** a fridge with a sticker that says how strong its motor is.

**b) Who.**
- Reading: anyone. Operators only see their assigned rooms (`RoomAccess.VisibleRoomIdsAsync`, `App/Rooms/RoomAccess.cs:44`). Opening another room gives 403 (L32-35).
- Create, edit, status, deactivate: Admin (`Api/Controllers/RoomsController.cs:56, 75, 94, 109`).
- FE: "Edit room" and "Change status" are inside `RequireRole` in `fe/features/rooms/RoomDetailPage.tsx`.

**c) Files.**
- `RoomsController.cs`
- `App/Rooms/RoomService.cs`, `RoomAccess.cs`, `RoomValidators.cs`, `RoomDtos.cs`, `IRoomRepositories.cs`
- `Infra/Repositories/RoomRepository.cs`
- FE: `RoomsPage.tsx`, `RoomDetailPage.tsx`, `RoomFormDialog.tsx`, `ChangeStatusDialog.tsx`, `fe/features/master-data/RoomsTab.tsx`, `fe/api/queries/rooms.ts`

**d) Rules.**
- Code: `^[A-Za-z0-9-]+$`, max 20 characters, unique.
- Capacities: 0–100.
- A new room needs a first requirement. Both are saved in one transaction (`RoomRepository.cs:124-127`).
- Changing status takes the **rule engine's lock** first. If the engine is running, you get 409 "The rule engine is running right now…" (`RoomService.cs:293-297`).
- Leaving Active resolves all open alerts of the room as `RoomNotOperational`, in one transaction (`RoomRepository.cs:70-78`, `:158-162`).
- Deactivate (DELETE) uses the same path (`RoomService.cs:282`).

**e) Tables.** Writes `rooms`, `room_requirements` (on create), `alerts` and `alert_events` (on status change). Reads `locations`, `user_room_assignments`.

**f) If removed.** Nothing to evaluate: no alerts, no stock.

**g) Limits.**
- DELETE returns 200 with a body; other DELETEs return 204 (Issue I-16).
- The default note for "back to Active" wrongly says "no longer evaluated" (`RoomService.cs:258-264`, Issue I-17).

---

## 4.4 Room Requirements

**a) What.**
- The temperature and humidity range a room must keep, with a start time and full history.
- **Analogy:** a rule card on the fridge door. When the rule changes you pin a new card on top; you never rub out the old one.

**b) Who.**
- Reading the history: anyone with access to the room.
- Adding: Admin (`RoomsController.cs:137`).
- FE: "Add new requirement" is inside `RequireRole` in `fe/features/rooms/RequirementSheet.tsx`.

**c) Files.**
- `RoomService.AddRequirementAsync` (`RoomService.cs:324`), `GetRequirementsAsync`
- `Infra/Repositories/RoomRequirementRepository.cs`
- FE: `AddRequirementDialog.tsx`, `RequirementSheet.tsx`, `roomSchemas.ts`

**d) Rules.**
- Temperature −60..60 with max > min; humidity 0..100 with max > min (`App/Rooms/RoomValidators.cs`). The DB also checks this (`ck_room_requirements_*`).
- Start time ≥ now − 5 min (`PastGrace`, `RoomService.cs:42`, check at `:341`).
- Two requirements with the same start time give 409, from the unique key.
- The "current" requirement is the newest one with start ≤ now.

**e) Tables.** Writes and reads `room_requirements`.

**f) If removed.** The rule engine skips rooms without a requirement (`AlertEvaluationService.cs`, "has no requirement yet: not evaluated"), so no alerts at all.

**g) Limits.** A wrong future requirement cannot be deleted or edited. You can only add another one.

---

## 4.5 Products

**a) What.**
- Things that are stored (milk, bananas…), each with its own safe temperature and humidity range.
- **Analogy:** the "keep between 2 and 8 °C" label on a medicine box.

**b) Who.**
- Reading: anyone. Note: `includeInactive` has **no role check** (`Api/Controllers/ProductsController.cs:25-29`, Issue I-15).
- Writing: Admin (L48, 67, 85).
- FE: `fe/features/master-data/ProductsTab.tsx` (inline `hasRole`).

**c) Files.**
- `ProductsController.cs`
- `App/Products/ProductService.cs`, `ProductValidators.cs`
- `Infra/Repositories/ProductRepository.cs`
- FE: `ProductsTab.tsx`, `fe/api/queries/products.ts`

**d) Rules.**
- Name is unique.
- min < max for both ranges (DB `ck_products_*` too).
- Deactivate or set inactive is refused while the product is still in stock (409, `ProductService.cs:99`, `:133`).

**e) Tables.** Writes `products`. Reads `stock_movements` (holdings).

**f) If removed.** No stock can be recorded. `RoomConditions` loses the "stricter product" limits.

**g) Limits.** `GET /api/products/{id}` is not used by the frontend.

---

## 4.6 Stock Movements

**a) What.**
- Record goods going **In** or **Out** of a room. Stock = sum of Ins − sum of Outs.
- **Analogy:** a bank statement. You never edit the balance; you add a line, and the balance is the sum.

**b) Who.**
- Any role can POST (`RoomsController.cs:205`, no role attribute). Operators only for their own rooms (`StockService.cs` → `RoomAccess`).
- FE: "Record movement" in `RoomDetailPage.tsx` is open to all roles.

**c) Files.**
- `RoomsController` (stock, stock-movements)
- `App/Stock/StockService.cs`, `StockValidators.cs`
- `Infra/Repositories/StockRepository.cs`
- FE: `RecordMovementDialog.tsx`, `StockPanel.tsx`, `MovementHistory.tsx`, `movementParams.ts`

**d) Rules.**
- Quantity > 0, ≤ 1e9, max 3 decimals; reference ≤ 200 characters (`StockValidators.cs`).
- A deactivated room gives 422 (`StockService.cs:112`).
- **In** only into an Active room (L119). **Out** is always allowed, so a room can be emptied for maintenance.
- **In** needs an active product.
- Stock may never go below zero. The check runs **under a row lock** on the room (`StockRepository.cs:48`, `:112`), so two Outs at once cannot both pass. A refusal gives 422 (`StockService.cs:146`).

**e) Tables.** Writes `stock_movements`. Reads `rooms` (FOR UPDATE) and `products`.

**f) If removed.** No product-based limits, and no "requirement conflict" alerts.

**g) Limits.** A wrong movement cannot be undone. You must record the opposite movement.

---

## 4.7 Weather Ingestion

**a) What.**
- Each hour, ask Open-Meteo for the current weather plus 3 days of hourly forecast for every active city, and save it.
- **Analogy:** a newspaper boy who brings the weather page every hour. If one house's door is stuck, he still delivers to the others and writes down which door was stuck.

**b) Who.**
- Background: the Worker.
- Manual trigger: Admin only (`Api/Controllers/WeatherController.cs:97-98`).
- FE: "Fetch weather now" in `fe/features/overview/FetchRunStrip.tsx` is inside `RequireRole ['Administrator']`.

**c) Files.**
- App: `App/Weather/WeatherIngestionService.cs`, `IWeatherProvider.cs`, `WeatherOptions.cs`, `IDistributedLock.cs`
- Infra:
  - `Infra/Weather/OpenMeteo/OpenMeteoWeatherProvider.cs`, `OpenMeteoParser.cs`, `OpenMeteoModels.cs`
  - `FakeWeatherProvider.cs`, `WeatherHttpClientRegistration.cs` (Polly)
  - `Infra/Persistence/MySqlDistributedLock.cs`
  - `Infra/Repositories/WeatherFetchRunRepository.cs`, `WeatherReadingRepository.cs`
- Worker: `src/StorageAlerts.Worker/WeatherFetchWorker.cs`

**d) Rules.**
- One run at a time, using lock `weather_ingestion` (`WeatherIngestionService.cs:25`, `:61`). A second run is saved as `Skipped`.
- At most `MaxParallelLocations` (4) cities at once (`:137`).
- Final status: all OK → Succeeded; all failed → Failed; otherwise PartialFailure.
- Always runs the evaluation afterwards (`:109`).
- The parser drops impossible values outside −90..60 °C or 0..100 % (`OpenMeteoParser.cs`).
- `INSERT IGNORE` makes duplicates harmless (`WeatherReadingRepository.cs:26`).

**e) Tables.** Writes `weather_fetch_runs`, `weather_fetch_attempts`, `weather_readings`. Reads `locations`.

**f) If removed.** No new weather. After 360 min every room gets a StaleData alert.

**g) Limits.**
- The run uses `DateTime.UtcNow` (L70) while other code uses `TimeProvider` (Issue I-20).
- `POST` returns 202 although the run has already finished (Issue I-18).

---

## 4.8 Rule Engine

**a) What.**
- For every Active room, work out its real limits, compare them with the weather, and decide for each of the 5 families what to do.
- **Analogy:** a referee with a rule book. He looks at every player (room), checks the rules in a fixed order, and blows the whistle once per foul. He does not keep blowing for the same foul.

**b) Who.**
- Background (after each fetch), or Admin by hand (`AlertsController.cs:133`).
- FE: "Run evaluation now" is inside `RequireRole` on `EvaluationsPage.tsx`; it is also in `AlertRulesTab.tsx`, which is reachable only by an Admin.

**c) Files.**
- `App/Alerts/AlertEvaluationService.cs`
- `App/Rooms/RoomConditions.cs`
- `App/Alerts/AlertRules.cs`, `AlertLifecycle.cs`, `AlertSnapshot.cs`, `AlertOptions.cs`
- `Infra/Repositories/AlertEvaluationRunRepository.cs`, `AlertRepository.cs`

**d) Rules.**
1. Lock `alert_evaluation`. If it is held, the run is saved as `Skipped` (`AlertEvaluationService.cs:84-93`).
2. Everything is loaded **once**: rooms, current requirements, stock, rules, unresolved alerts (`:126-130`). Weather is loaded once per city (`:146-150`).
3. **Effective limits** (`RoomConditions.Calculate`, `RoomConditions.cs:67`):
   - min = the highest minimum of the room and all stocked products;
   - max = the lowest maximum (`Strictest(…, takeHighest)`, L72-74);
   - if min > max → conflict.
   - Heat limit = max + cooling; Cold limit = min − heating; Humidity limit = max humidity + dehumidify (L92-94).
4. **Rules** (`AlertRules.Evaluate`, `AlertRules.cs:68`):
   - Conflict is always judged (L73).
   - If the weather is stale, Heat/Cold/Humidity are **Unknown**, and StaleData fires (L75-85).
   - Otherwise, the order is: observation **Above** → observation **Near** (margin) → **forecast** within the lookahead. First match wins (Heat L99, Cold L133, Humidity L167).
   - Humidity has no "Near" rule.
5. **Lifecycle** (`AlertLifecycle.Decide`, `AlertLifecycle.cs:30`):

   | Situation | Decision |
   |---|---|
   | Unknown | None (not counted as clear) |
   | Finding, no open alert | **Raise** |
   | Finding, higher severity than the open alert | **Escalate** |
   | Finding, otherwise | **Repeat** (count + 1) |
   | No finding, open alert | clear-check + 1; at `ClearChecksToResolve` (3) → **AutoResolve** |

   An auto-resolved forecast-only alert gets the reason `ForecastDidNotOccur` (L50).

**e) Tables.**
- Reads `rooms`, `room_requirements`, `stock_movements`, `products`, `alert_rules`, `alerts`, `weather_readings`, `weather_fetch_attempts`.
- Writes `alert_evaluation_runs`, `alerts`, `alert_events`.

**f) If removed.** Weather is stored but nobody is ever warned. This is the heart of the product.

**g) Limits.**
- There is no transaction around a whole run. If it fails half-way, some alerts are changed and the run says `Failed` (Issue I-12).
- Only the first conflict is reported (`Conflicts[0]`).

---

## 4.9 Alerts

**a) What.**
- Store, list, filter and show alerts. People **acknowledge** ("I've seen it") and **resolve** ("it's handled").
- **Analogy:** a hospital patient chart. Each alert has a status and a diary of everything that happened to it.

**b) Who.**
- List, detail, summary, acknowledge: any role (`AlertsController.cs:37`, `49`, `59`, `76`).
- Resolve: RegionalManager or Administrator (`:99`).
- FE: Resolve is inside `RequireRole roles={['RegionalManager','Administrator']}` (`fe/features/alerts/AlertDetailPanel.tsx:94`).

**c) Files.**
- `AlertsController.cs`
- `App/Alerts/AlertService.cs`, `AlertDtos.cs`, `AlertValidators.cs`
- `Infra/Repositories/AlertRepository.cs`
- FE: `fe/features/alerts/*`, `fe/api/queries/alerts.ts`, `alertDetail.ts`

**d) Rules.**
- A resolve note is required; a note is max 500 characters (`AlertValidators.cs`).
- A user action locks the row (`FOR UPDATE`, `AlertRepository.cs:130`). A Resolved alert gives 409. If `expectedVersion` is sent and differs, 409 (`:359-364`).
- `changedSinceUtc` returns alerts updated after a time. `serverTimeUtc` = now − 5 s (`AlertService.cs:27`, `:70`).

**e) Tables.** `alerts`, `alert_events` (write); `rooms`, `locations`, `users`, `weather_readings` (read).

**f) If removed.** Nobody sees what the rule engine found.

**g) Limits.**
- **Alerts are not limited to an operator's rooms.** `SearchAsync` has no actor (`AlertsController.cs:43`; Issue I-02).
- You can acknowledge an alert that is already Acknowledged (Issue I-04).

---

## 4.10 Alert Rules admin

**a) What.**
- An Admin can switch a rule on or off, and change its severity, margin and lookahead.
- **Analogy:** the volume and sensitivity knobs on the smoke alarm. The alarm's wiring stays the same.

**b) Who.** Admin only, class-level (`Api/Controllers/AlertRulesController.cs:13`). FE: inside the `/admin` route guard (`routes.tsx:154`).

**c) Files.** `AlertRulesController.cs`, `App/Alerts/AlertRuleAdmin.cs`, `Infra/Repositories/AlertRuleRepository.cs`, FE `fe/features/admin/AlertRulesTab.tsx`, `fe/api/queries/admin.ts`.

**d) Rules.**
- Margin 0–30 and lookahead 1–168. Margin is only allowed where the rule uses it, lookahead likewise (`AlertRuleAdmin.cs:96-110`).
- Unknown code → 404 (`:92`).

**e) Tables.** Writes `alert_rules`.

**f) If removed.** The rules keep their seed values. You cannot tune them without SQL.

**g) Limits.**
- Turning a rule **off** makes its open alerts auto-resolve as `ConditionCleared`, which is misleading (Issue I-06).
- Severity of forecast rules can be set to Critical, against spec §8.3 (Issue I-08).

---

## 4.11 Users admin

**a) What.**
- Create users, change their role, (de)activate them, reset passwords, assign rooms.
- **Analogy:** the HR desk that hands out staff badges.

**b) Who.** Admin, class-level (`Api/Controllers/UsersController.cs:13`). FE: `/admin/users`, behind `routes.tsx:154`.

**c) Files.** `UsersController.cs`, `App/Users/UserService.cs`, `UserValidators.cs`, `Infra/Repositories/UserRepository.cs`, FE `fe/features/admin/UsersTab.tsx`, `password.ts`.

**d) Rules.**
- Password 10–128 characters, with a letter and a digit (`UserValidators.cs`).
- Username 3–50 characters, `^[A-Za-z0-9._-]+$`, unique (409).
- You cannot deactivate yourself or drop your own Admin role (422, `UserService.cs:113-117`).

**e) Tables.** `users`, `user_room_assignments`.

**f) If removed.** Only the seeded users exist.

**g) Limits.**
- Creating a user and assigning rooms are **two separate steps, not one transaction** (`UserService.cs:87` then `:94`).
- POST returns 201 without a `Location` header.

---

## 4.12 Demo Simulation

**a) What.**
- An Admin types a fake reading ("Karachi 41 °C now"). It is saved as a real reading with `source = "simulation"`, and the rule engine runs at once.
- **Analogy:** a fire drill. You press the test button to show the alarm works.

**b) Who.**
- `GET /api/demo/status` gives 404 when `Demo:Enabled` is false (`DemoController.cs:29`).
- POST needs Admin (`:48`).
- FE: `/weather/simulate` is wrapped in `RequireRole ['Administrator'] fallback NotFoundPage` (`routes.tsx:141`). The tab is shown only if the demo is enabled (`WeatherLayout.tsx`).

**c) Files.** `DemoController.cs`, `App/Demo/Demo.cs`, FE `fe/features/weather/SimulatePage.tsx`, `fe/api/queries/demo.ts`.

**d) Rules.**
- Temperature −60..60; humidity 0..100.
- It creates a finished `Simulated` fetch run, one reading, and a successful attempt (so the city is "fresh"), then `EvaluateAsync(Simulation)` (`Demo.cs:95-150`).

**e) Tables.** `weather_fetch_runs`, `weather_readings`, `weather_fetch_attempts`, plus everything the rule engine writes.

**f) If removed.** The demo during the viva needs real hot weather.

**g) Limits.**
- It does not take the ingestion lock.
- A simulated reading has `fetched_at_utc = now`, so it becomes "the latest" and can hide real data until the next fetch (Issue I-11).

---

## 4.13 Health & Observability

**a) What.**
- `/health` reports whether the DB is reachable and whether the weather is fresh.
- Every request gets a correlation id and one log line.
- **Analogy:** the dashboard lights in a car, plus a trip number stamped on every receipt.

**b) Who.**
- `/health` is anonymous (`Program.cs:67-68`).
- FE: `fe/components/layout/HealthDot.tsx` polls it via `useHealth` (`fe/api/queries/health.ts:7-11`); 503 is treated as an answer.

**c) Files.** `Api/Health/HealthResponseWriter.cs`, `Infra/Persistence/MySqlHealthCheck.cs`, `Infra/Weather/WeatherFreshnessHealthCheck.cs`, `Api/Middleware/CorrelationIdMiddleware.cs`, `RequestLoggingMiddleware.cs`, `Api/ErrorHandling/*`.

**d) Rules.**
- Correlation id: the header `X-Correlation-Id` is reused if it matches `^[A-Za-z0-9._:-]{1,64}$` (`CorrelationIdMiddleware.cs:16`, `:58`); otherwise a new id is made.
- DB unavailable → 503 with `Retry-After: 30` (`GlobalExceptionHandler.cs:27`, `:71`).

**e) Tables.** Reads `weather_fetch_runs` / `weather_fetch_attempts` (freshness).

**f) If removed.** The health dot goes grey. Errors cannot be matched to log lines.

**g) Limits.** Logs go to the console only. There are no metrics and no tracing backend.

---

## 4.14 Frontend Shell & Theme

**a) What.**
- The frame around every page: the dock (navigation), the top bar (clock, health dot, user menu), lazy loading and error boundaries.
- **Analogy:** the frame and glass of a picture. The pictures (pages) change; the frame stays.

**b) Who.** Any logged-in user. The Admin nav item is only for Administrator (`fe/components/layout/navItems.tsx`).

**c) Files.**
- `fe/components/layout/*` (AppShell, TopBar, Clock, HealthDot, UserMenu, navItems, LazyPage)
- `fe/components/ui/*`
- `fe/components/ErrorBoundary.tsx`
- `fe/lib/preferences.ts`
- `fe/main.tsx` (QueryClient)

**d) Rules.**
- QueryClient: `staleTime` 30 s; never retry on 4xx, otherwise retry twice (`fe/main.tsx`).
- `apiFetch` times out after 20 s (`fe/api/client.ts:13`), adds the Bearer token (L39), and calls `onUnauthorized` on 401 (L73).
- AppShell mounts `useAlertSummary` (`AppShell.tsx:20`) and `useAlertPolling`.

**e) Tables.** None directly.

**f) If removed.** No navigation, no polling, no toasts.

**g) Limits.** Fonts come from Google Fonts, an external request (Issue I-29).

---

## 4.15 Overview Globe

**a) What.**
- The home page: a 3D globe (or a 2D map, or a list) with one marker per city, coloured by temperature, humidity, alerts or freshness. Click a city for its forecast.
- **Analogy:** a weather presenter's globe in a TV studio.

**b) Who.** Any logged-in user (`routes.tsx:58`, index route).

**c) Files.** `fe/features/overview/*` (OverviewPage, GlobeView, Map2D, CityList, CitySheet, ForecastChart, cityData, markerElement, KpiChips, LayerMenu, DayStrip, FetchRunStrip, OverviewLegend), `fe/lib/colorScale.ts`, `webgl.ts`.

**d) Rules.**
- Falls back to 2D if there is no WebGL or `force2D` is on.
- Markers carry **text** (temperature, "STALE", "NO DATA"), not only colour, for accessibility (`cityData.test.ts`).
- Latest weather is refetched every 5 min (`useLatestWeatherForLocations`, `fe/api/queries/weather.ts:13`).

**e) Tables.** Via the API: `locations`, `weather_readings`, `alerts` (summary), `weather_fetch_runs`.

**f) If removed.** There is no single picture of all cities.

**g) Limits.** "Today" uses the first location's time zone.

---

## 4.16 Alerts Center UI

**a) What.**
- The alert list with filters in the URL, a split detail view, acknowledge/resolve dialogs, live merging of changes, and toasts for Critical alerts.
- **Analogy:** an air-traffic screen. New planes appear by themselves, and you click one to talk to it.

**b) Who.** Any user. The Resolve button is for Manager/Admin (`AlertDetailPanel.tsx:94`).

**c) Files.**
- Pages: `AlertsPage.tsx`, `AlertDetailPage.tsx`, `AlertDetailPanel.tsx`
- Parts: `AlertFilters.tsx`, `AlertList.tsx`, `AlertRow.tsx`, `AcknowledgeDialog.tsx`, `ResolveDialog.tsx`, `NoteDialog.tsx`, `WhyItFired.tsx`, `AlertTimeline.tsx`, `ReadingCard.tsx`
- Logic: `useAlertPolling.ts`, `mergeAlerts.ts`, `filters.ts`

**d) Rules.**
- Polls every 60 s (`useAlertPolling.ts:11`), only while the tab is visible (L56).
- `pageSize: 200` (L64).
- Optimistic acknowledge/resolve with rollback (`fe/api/queries/alertDetail.ts:77-99`).
- `mergeAlerts` only inserts new rows on page 1 (`mergeAlerts.ts:51`).

**e) Tables.** Via the API: `alerts`, `alert_events`.

**f) If removed.** People cannot react to alerts.

**g) Limits.** The 200 cap plus `staleTime: Infinity` (`alerts.ts:57`) can leave lists stale (Issue I-07).

---

## 4.17 Weather UI

**a) What.**
- Tabs: Cities, Readings (table + chart), Fetch runs (+ detail), Evaluations, and Simulate (admin + demo).
- **Analogy:** the weather station's logbook room.

**b) Who.** Any user. Simulate is Admin (`routes.tsx:141`). The fetch and evaluate buttons are Admin.

**c) Files.** `fe/features/weather/*`, `fe/api/queries/weather.ts`, `weatherReadings.ts`, `fetchRuns.ts`, `evaluations.ts`.

**d) Rules.**
- The fetch-run page refetches every 10 s only while a run is `Running` (`runsRefetchInterval`, `fe/api/queries/fetchRuns.ts:9`).
- The readings `toUtc` is sent as the exclusive end − 1 ms, because the API end is inclusive.

**e) Tables.** Via the API: `weather_readings`, `weather_fetch_runs`, `weather_fetch_attempts`, `alert_evaluation_runs`.

**f) If removed.** There is no way to audit fetches and evaluations from the UI.

**g) Limits.** The `ApiUnreachablePage` text is garbled (Issue I-09).

---

## 4.18 Rooms & Stock UI

**a) What.**
- The room list, then the room detail: conditions panel (effective limits with formulas), stock "as of", movement history, requirement history, and actions.
- **Analogy:** a fridge's control panel plus its inventory sheet.

**b) Who.** Any user, scoped by assignment on the server. Admin-only buttons are inside `RequireRole`.

**c) Files.** `fe/features/rooms/*` (RoomsPage, RoomDetailPage, ConditionsPanels, StockPanel, MovementHistory, RecordMovementDialog, AddRequirementDialog, RequirementSheet, ChangeStatusDialog, RoomFormDialog, roomSchemas, roomFormat).

**d) Rules.**
- An Out larger than the stock is refused by zod before sending.
- A 422 is shown under quantity.
- An In shows a conflict preview using `GET /conditions?withProductId`.

**e) Tables.** Via the API: `rooms`, `room_requirements`, `stock_movements`, `products`.

**f) If removed.** Operators have no way to record stock.

**g) Limits.** `/rooms/abc` sends `GET /api/rooms/NaN` (Issue I-26).

---

## 4.19 Master Data UI

**a) What.**
- Tabs Locations / Rooms / Products, with tables. An Admin can create, edit and deactivate.
- **Analogy:** the phone book of the system.

**b) Who.** Anyone can read; Admin can edit (inline `hasRole`). Non-admins see "Read only…" (`MasterDataLayout.tsx`).

**c) Files.** `fe/features/master-data/*`, `fe/lib/clientTable.ts`.

**d) Rules.** Client-side sort and paging via `applyClientTable`. Time zones come from `Intl.supportedValuesOf('timeZone')`.

**e) Tables.** Via the API: `locations`, `rooms`, `products`.

**f) If removed.** Admins must use Swagger to set up data.

**g) Limits.** The `table.total > 25` pagination threshold is hard-coded (Issue I-27).

---

## 4.20 Admin UI

**a) What.**
- Tabs Alert rules / Users.
- **Analogy:** the manager's back office.

**b) Who.** Admin: `RequireRole ['Administrator'] fallback ForbiddenPage` (`routes.tsx:154`).

**c) Files.** `fe/features/admin/AdminLayout.tsx`, `AlertRulesTab.tsx`, `UsersTab.tsx`, `password.ts`.

**d) Rules.**
- `generatePassword` makes 14 characters with `crypto.getRandomValues`.
- `checkPassword` matches the server rule.
- When you edit yourself, the role and active fields are disabled.

**e) Tables.** Via the API: `alert_rules`, `users`, `user_room_assignments`.

**f) If removed.** Users and rules can only be changed with SQL.

**g) Limits.** `UsersTab.tsx` keeps its own copy of the role labels (it duplicates `fe/auth/roles.ts`).
