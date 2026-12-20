# 1. The project in one page

[← Index](../project-guide.md)

## The problem

A company keeps food and medicine in cold storage rooms in four cities in Pakistan: Karachi, Lahore, Islamabad and Quetta. The cities are seeded in `src/StorageAlerts.Infrastructure/Scripts/0002_seed_locations.sql`.

The weather outside affects these rooms. On a very hot day a room's cooling machine may not keep up. In a very cold city a room may get too cold, and wet air can bring in too much humidity.

ColdWatch fetches the weather for every city each hour. It compares the weather with what each room can handle, and it raises **alerts** before the goods spoil.

> **Analogy:** ColdWatch is a smoke alarm that listens to the weather report. It beeps early ("a heatwave is coming tomorrow") or loudly ("it is too hot right now"). It also stops beeping by itself once the danger has passed.

## The 3 roles

The roles are defined in `src/StorageAlerts.Domain/Enums/UserRole.cs`.

| Role | What they can do | Where it is enforced |
|---|---|---|
| `RoomOperator` | See only the rooms they are assigned to. Record stock in/out in those rooms. See and acknowledge alerts. | `Actor.IsLimitedToAssignedRooms` (`src/StorageAlerts.Application/Common/Actor.cs`), `RoomAccess.GetAsync` (`src/StorageAlerts.Application/Rooms/RoomAccess.cs:32-35`) |
| `RegionalManager` | See all rooms. Acknowledge **and resolve** alerts. Record stock. | `[Authorize(Roles = ManagerOrAdmin)]` on resolve (`src/StorageAlerts.Api/Controllers/AlertsController.cs:99`) |
| `Administrator` | Everything above, plus: create/edit locations, rooms, products, requirements and users; change room status; edit alert rules; start a fetch or an evaluation by hand; use the demo simulator. | `[Authorize(Roles = …Administrator)]` on every write endpoint (see [section 8](08-endpoint-catalog.md)) |

Note: alerts are **not** filtered by room assignment. An operator can see every alert. This is listed in [Issues](10-issues-found.md) as I-02.

## The main flow in 6 steps

1. **Timer ticks.** The Worker process wakes up every `Weather:IntervalMinutes` (60) minutes (`src/StorageAlerts.Worker/WeatherFetchWorker.cs:46`).
2. **Fetch weather.** `WeatherIngestionService.RunAsync` asks Open-Meteo for every active city, at most 4 in parallel. It stores the current observation plus hourly forecasts in `weather_readings` (`src/StorageAlerts.Application/Weather/WeatherIngestionService.cs:58`, `:137`).
3. **Evaluate rules.** Right after the fetch, `AlertEvaluationService.EvaluateAsync(AfterFetch, run.Id)` runs (`WeatherIngestionService.cs:109`).
4. **Work out each room's limits.** For every Active room it computes the effective limits: room requirement + stored products + the room's machine capacity (`RoomConditions.Calculate`, `src/StorageAlerts.Application/Rooms/RoomConditions.cs:67`). It then checks 10 rules (`AlertRules.Evaluate`, `src/StorageAlerts.Application/Alerts/AlertRules.cs:68`).
5. **Decide what to do with each alert:** raise, escalate, repeat, count a clear check, or auto-resolve (`AlertLifecycle.Decide`, `src/StorageAlerts.Application/Alerts/AlertLifecycle.cs:30`). The result is saved in `alerts` and `alert_events`.
6. **People react.** The React app polls every 60 s (`frontend/src/features/alerts/useAlertPolling.ts:11`). It shows a toast for new Critical alerts. A user then acknowledges ("I'm on it") or resolves ("fixed") the alert.

## Tech stack (one line of "why" each)

| Piece | What | Why (in this project) | Proof |
|---|---|---|---|
| Backend runtime | .NET **10** (`net10.0`) | One language for API and Worker; strong typing. **Not .NET 8** — see Issue I-01. | `Directory.Build.props:7` |
| Web API | ASP.NET Core controllers | Attributes like `[Authorize]` make role rules easy to read. | `src/StorageAlerts.Api/Controllers/` |
| Background job | .NET Worker Service + `PeriodicTimer` | Timer runs separately from the web API, so slow weather calls never slow web pages. | `src/StorageAlerts.Worker/WeatherFetchWorker.cs` |
| Database | MySQL 8.4 (Docker) | Relational data (rooms → requirements → alerts) and `GET_LOCK` for cross-process locks. | `docker-compose.yml` |
| Data access | Dapper + MySqlConnector | Hand-written SQL: we see every lock and transaction. | `src/StorageAlerts.Infrastructure/Repositories/` |
| Migrations | DbUp, embedded `.sql` scripts 0001–0018 | Plain SQL files, run in order once, recorded in `schemaversions`. | `src/StorageAlerts.Infrastructure/Persistence/DatabaseMigrator.cs` |
| Validation | FluentValidation | Rules live next to the request types, return 400 with field errors. | `*Validators.cs` in Application |
| Auth | JWT (HS256) bearer tokens | Stateless: API and frontend do not share a session store. | `src/StorageAlerts.Infrastructure/Auth/JwtTokenIssuer.cs` |
| Resilience | Polly v8 via `Microsoft.Extensions.Http.Resilience` | Retry, circuit breaker and timeouts for the third-party weather API. | `src/StorageAlerts.Infrastructure/Weather/WeatherHttpClientRegistration.cs` |
| Weather source | Open-Meteo (free, no key) | Gives current + hourly forecast in one call, in UTC. | `src/StorageAlerts.Infrastructure/Weather/OpenMeteo/OpenMeteoWeatherProvider.cs` |
| Frontend | React + TypeScript + Vite | Typed components; fast dev server on port 5173. | `frontend/package.json` |
| Server state | TanStack Query | Caching, polling, optimistic updates with rollback. | `frontend/src/main.tsx`, `frontend/src/api/queries/` |
| Routing | React Router 7 | Nested routes, URL holds filter state. | `frontend/src/routes.tsx` |
| Forms | react-hook-form + zod | Same checks as the server, before the request is sent. | `frontend/src/features/rooms/roomSchemas.ts` |
| Tests | xUnit (backend), Vitest + MSW (frontend), Playwright + axe (e2e) | Unit rules, HTTP mocking, real-browser smoke and accessibility checks. | `tests/`, `frontend/src/**/*.test.*`, `frontend/e2e/` |
