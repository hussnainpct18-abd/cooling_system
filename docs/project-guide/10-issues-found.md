# 10. Issues found

[← Index](../project-guide.md)

**Facts only, no fixes.** Nothing in the code was changed while writing this guide.

Severity:
- **High:** wrong behaviour that matters for security or for the brief.
- **Medium:** wrong or misleading behaviour in a real case.
- **Low:** polish, docs or dead code.

## High

| # | Issue | Where | Severity |
|---|---|---|---|
| I-01 | The project targets **.NET 10** (`net10.0`), not .NET 8 as the brief/viva text assumes. The README and spec say 10, so this is a mismatch with the brief, not with the docs. | `Directory.Build.props:7` | High |
| I-02 | **Alerts are not limited to an operator's rooms.** `GET /api/alerts`, the summary, the detail and acknowledge take no `Actor`. A RoomOperator can list, read and acknowledge alerts of rooms they are not assigned to, while rooms and stock *are* scoped (`RoomAccess`). | `src/StorageAlerts.Api/Controllers/AlertsController.cs:43`, `:85`; `src/StorageAlerts.Application/Alerts/AlertService.cs:13-18` | High |

## Medium

| # | Issue | Where | Severity |
|---|---|---|---|
| I-03 | Escalation updates severity but **not** `snapshot_json`, `rule_code` or `summary`. A Critical alert keeps the explanation of the first Warning. It also sets `state='Open'`, which silently "un-acknowledges" an alert someone was already handling. | `src/StorageAlerts.Infrastructure/Repositories/AlertRepository.cs:101-113` | Medium |
| I-04 | Acknowledge has no "already acknowledged" check. The button stays visible, so repeated Acknowledged events can be added. | `AlertRepository.cs:352-369`; `frontend/src/features/alerts/AlertDetailPanel.tsx` | Medium |
| I-05 | The optimistic-concurrency check is **optional**: if `expectedVersion` is null, no version check happens. Other API clients can overwrite blindly. | `AlertRepository.cs:362` | Medium |
| I-06 | Switching a rule **off** makes its open alerts count as "clear". After 3 runs they auto-resolve with reason `ConditionCleared`, which is not what happened. | `src/StorageAlerts.Application/Alerts/AlertRules.cs` (`Active(…)` returns null) + `AlertLifecycle.cs:44-50` | Medium |
| I-07 | Polling asks for at most `pageSize: 200` changes and then always moves the cursor forward. Changes after the 200th are never merged. Lists use `staleTime: Infinity`, so they stay wrong until a manual refresh or a filter change. | `frontend/src/features/alerts/useAlertPolling.ts:64`; `frontend/src/api/queries/alerts.ts:57` | Medium |
| I-08 | The spec says "a forecast can only raise a Warning, never a Critical". The code takes severity from the rule row, and an admin can set a forecast rule to Critical. | `docs/specification.md` §8.3; `src/StorageAlerts.Application/Alerts/AlertRuleAdmin.cs` | Medium |
| I-09 | Garbled text on the "API not answering" page: "(README, section 5 (see the README, "Run it")quot;Getting started(see the README, "Run it")quot;)". | `frontend/src/features/placeholders/ApiUnreachablePage.tsx:23-24` | Medium |
| I-10 | Spec §1 still says "Today the API enforces one difference: only Administrators may change locations or trigger a weather run". That is outdated (there are now Manager/Admin rules, operator room scoping, …). | `docs/specification.md` §1 (L13-15) | Medium |
| I-11 | The "latest observation" is chosen by `fetched_at_utc` (ORDER BY L65), and a simulated reading has `fetched_at = now`. A simulation therefore hides the real observation until the next real fetch, even if its `valid_at` is in the past or future. The latest forecast "batch" uses `MAX(fetched_at_utc)` (L75), so a simulated forecast replaces the whole real forecast. | `src/StorageAlerts.Infrastructure/Repositories/WeatherReadingRepository.cs:65`, `:75`; `src/StorageAlerts.Application/Demo/Demo.cs:125-135` | Medium |
| I-12 | There is no transaction around a whole evaluation run. If it fails half-way, earlier rooms' alerts are already changed and the run is marked `Failed`. | `src/StorageAlerts.Application/Alerts/AlertEvaluationService.cs:99-109` | Medium |
| I-13 | Test name `Heat_RuleSwitchedOff_RaisesNothing_AndSeverityComesFromTheRule` asserts that `HeatNear` **does** fire. The README repeats "a rule switched off raises nothing". | `tests/StorageAlerts.Tests/Alerts/AlertRulesTests.cs:101-112`; `README.md:568` | Medium |
| I-14 | Creating a user and saving their room assignments are two separate DB calls with no shared transaction. If the second fails, the user exists without rooms. | `src/StorageAlerts.Application/Users/UserService.cs:87`, `:94` | Medium |

## Low

| # | Issue | Where | Severity |
|---|---|---|---|
| I-15 | `GET /api/products?includeInactive=true` has no role check (Locations has one). The README says it can return 403. | `src/StorageAlerts.Api/Controllers/ProductsController.cs:25-29`; `README.md:614` | Low |
| I-16 | `DELETE /api/rooms/{id}` returns 200 with a body; other DELETEs return 204. | `RoomsController.cs:108` | Low |
| I-17 | The default note when a room is set back to **Active** says "…: no longer evaluated." | `src/StorageAlerts.Application/Rooms/RoomService.cs:258-264` | Low |
| I-18 | `POST /api/weather/fetch-runs` and `POST /api/alerts/evaluations` return **202 Accepted**, but the work has already finished when they answer (200/201 would be accurate). | `WeatherController.cs:97-113`; `AlertsController.cs:132-148` | Low |
| I-19 | Global screens use the **first** location's time zone (clock, "today", date filters without a city). This is fine only while all cities share one zone. | `frontend/src/features/alerts/AlertsPage.tsx` (toApiParams), `TopBar`/`Clock`, Overview | Low |
| I-20 | Mixed clocks: some code uses `DateTime.UtcNow` (16 places, e.g. `WeatherIngestionService.cs:70`), the rest uses `TimeProvider`. This is harder to test with a fake clock. | `src/**` | Low |
| I-21 | 422 has two different titles: "Not allowed" (`ApiControllerBase.cs:61`) and "Business rule violated" (`GlobalExceptionHandler.cs:104`). | as listed | Low |
| I-22 | `DateTime.Kind` is handled in different ways: `SpecifyKind` in `Demo.cs:122-124`, `ToUniversalTime()` in `RoomService.cs:340`, `AsUtc` in `AlertService`. | as listed | Low |
| I-23 | Dead code: `NotFoundException`, `ConflictException` and `BusinessRuleException` are mapped by the exception handler but never thrown. A stale comment says `RequirementConflict` is "Not raised yet" (it is raised). | `src/StorageAlerts.Application/Common/AppExceptions.cs:9`, `:20`, `:31`; `src/StorageAlerts.Domain/Enums/AlertEnums.cs:16` | Low |
| I-24 | `ix_weather_lookup` duplicates the left part of `uq_weather_reading`. It costs disk and insert time with no gain. | `0005_create_weather_readings.sql:18-19` | Low |
| I-25 | Missing cache invalidation: deactivating a location does not refresh rooms; a manual fetch does not refresh alerts (polling catches up within 60 s). | `frontend/src/api/queries/locations.ts:49-58`; `weather.ts:39-46` | Low |
| I-26 | `/rooms/abc` sends `GET /api/rooms/NaN` before the id check (the API answers 404). | `frontend/src/features/rooms/RoomDetailPage.tsx` | Low |
| I-27 | The pagination threshold `table.total > 25` is hard-coded, so smaller page sizes show no pager. | `RoomsTab.tsx:122`, `ProductsTab.tsx:136`, `LocationsTab.tsx:120`, `UsersTab.tsx:129` | Low |
| I-28 | `ApiUnreachablePage` is effectively unreachable. `RouteErrorPage` only gets render/routing errors, and queries do not throw to the router. | `frontend/src/features/placeholders/RouteErrorPage.tsx` | Low |
| I-29 | External Google Fonts request from `index.html`. | `frontend/index.html:8-11` | Low |
| I-30 | The e2e helper has a hard-coded fallback for the demo password. | `frontend/e2e/helpers.ts:4` | Low |
| I-31 | Smoke e2e tests **write** to the development database (heatwave, stock, a requirement a year ahead). | `frontend/e2e/smoke.spec.ts:30`, `:63`, `:87` | Low |
| I-32 | A backend test relies on `127.0.0.1:1` being closed. | `tests/StorageAlerts.Tests/ErrorHandling/CorrelationIdAndDatabaseErrorTests.cs:67` | Low |
| I-33 | The seeder accepts a demo password ≥ 8 characters, while the user rule needs ≥ 10 with a letter and a digit. | `src/StorageAlerts.Infrastructure/Persistence/DemoDataSeeder.cs:99`; `UserValidators.cs` | Low |
| I-34 | Spec §8.7 lists `source` as `open-meteo` or `fake` (missing `simulation`) and triggers as `Scheduled` or `Manual` (missing `Simulated`). | `docs/specification.md` §8.7 | Low |
| I-35 | The spec still has 3 "TO CONFIRM" items and 2 "this change (not yet committed)" notes, although the work is committed. | `docs/specification.md` §10 (L379-395) | Low |
| I-36 | CONTRIBUTIONS lists `FormDialog` as its own UI component; it lives inside `Dialog.tsx`. | `CONTRIBUTIONS.md:29`; `frontend/src/components/ui/Dialog.tsx` | Low |
| I-37 | Unused frontend code: `fetchCurrentUser`, `pluralize`, the `AccentButton.tsx` re-export, and some query keys. `UsersTab` duplicates the role labels. | `frontend/src/api/queries/auth.ts:10`; `frontend/src/lib/format.ts`; `frontend/src/components/ui/AccentButton.tsx` | Low |
| I-38 | `mergeAlerts` does not lower `totalCount` when a changed alert on another page stops matching, so the count drifts until the next full load. | `frontend/src/features/alerts/mergeAlerts.ts:51` | Low |
| I-39 | Comment/code mismatches: `LoginBackdrop.tsx:7` (reduced motion does not switch to the static image); `DataTable.tsx` says "sorting is done by the API" (it is client-side on several tabs). | as listed | Low |

**Checked and clean:**
- no `TODO`/`FIXME`/`HACK` anywhere;
- no `dangerouslySetInnerHTML`, `innerHTML` or `eval`;
- the password is never logged;
- the token is never in a URL;
- `returnTo` only allows paths inside the app (`LoginPage.tsx:15-18`).
