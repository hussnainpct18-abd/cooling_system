# 7. The 7 brief problems, in code

[← Index](../project-guide.md)

What each status means:
- **Fully built:** the decision is in the code and runs.
- **Partly built:** some of it is in code, some is missing.
- **Only documented:** written in the spec, but not in code.

The spec's own answers are in `docs/specification.md` §8.1–8.7. Below, each one is checked against the code.

## 1. Third-party failure (Open-Meteo slow or down) — **Fully built**
- **Decision:**
  - timeouts, retries and a circuit breaker on every call;
  - each city is fetched on its own;
  - old data is treated as **unknown, never safe**.
- **Files:**
  - `Infra/Weather/WeatherHttpClientRegistration.cs` (L47 total timeout, L53 retry, L73-78 breaker, L99 attempt timeout);
  - `App/Weather/WeatherIngestionService.cs` (per-city attempts, `PartialFailure`);
  - `App/Alerts/AlertRules.cs:75-85` (stale → Unknown + StaleData alert);
  - `App/Alerts/AlertLifecycle.cs:32-35` (Unknown never auto-resolves);
  - `Infra/Weather/WeatherFreshnessHealthCheck.cs` (`/health` Degraded);
  - tests: `WeatherResilienceTests.cs`, `WeatherIngestionServiceTests.cs`.
- **Analogy:** if the newspaper doesn't come, you don't assume it's sunny. You say "I don't know", and you put up a sign saying the paper is late.

## 2. Alert storms — **Fully built**
- **Decision:**
  - one unresolved alert per room + family, enforced by the DB;
  - repeats increase a counter;
  - runs never overlap;
  - toasts appear only for new or escalated Critical alerts.
- **Files:**
  - `0010_create_alerts.sql:33-36` (`open_key` + `uq_alerts_open_key`);
  - `AlertEvaluationService.cs:130` (open alerts by `(RoomId, Family)`), `:84-93` (lock → Skipped);
  - `AlertRepository.cs:90` (`RepeatSql`);
  - `fe/features/alerts/useAlertPolling.ts` (`notifyCriticals`).
- **Limit:** an alert that flaps (resolved, then raised again, many times) still makes a new row each time. There is no cool-down.

## 3. Forecast vs actual — **Partly built**
- **Built:**
  - Forecast and observation rows are both kept, with `valid_at_utc` and `fetched_at_utc` (`0005`).
  - Observation rules run before forecast rules (`AlertRules.cs:99-129`).
  - `forecast_only` and `expected_at_utc` are set on raise (`AlertEvaluationService.cs` Raise).
  - Auto-resolve as `ForecastDidNotOccur` (`AlertLifecycle.cs:50`).
  - The UI says "the forecast did not come true" (`AlertDetail.test.tsx`).
- **Not built:**
  - there is no report or screen comparing forecast accuracy (forecast for hour H vs the observation at H);
  - "a forecast is never Critical" (spec §8.3) is **not enforced**, because an admin can set a forecast rule's severity to Critical (`AlertRuleAdmin.cs`; Issue I-08).

## 4. Time zones — **Fully built** (with a display limit)
- **Decision:** store UTC, show local, accept only unix time from the provider.
- **Files:**
  - `docker-compose.yml` (`--default-time-zone=+00:00`);
  - the connection string `DateTimeKind=Utc` (`appsettings.json`);
  - the Open-Meteo URL `timezone=GMT&timeformat=unixtime`;
  - `locations.time_zone` + `App/Common/TimeZoneValidation.cs`;
  - `fe/lib/time.ts` (`zonedTimeToUtc` L127, `localDayRangeToUtc` L148).
- **Limit:** screens that are not about one city use the first location's zone (Issue I-19). All 4 seeded cities are `Asia/Karachi`, so it does not show today.

## 5. Delivery (how people hear about alerts) — **Partly built**
- **Built:** pull over HTTP.
  - `GET /api/alerts?changedSinceUtc`, with a 5 s overlap (`AlertService.cs:27`, `:70`);
  - frontend polling every 60 s, plus toasts (`useAlertPolling.ts`).
- **Not built (by choice):**
  - e-mail, SMS, push, webhooks and SignalR (spec §3 "Out of scope", §12 "another month").
  - Someone must have the app open to see a toast.
- **Limit:** the poll reads at most 200 changes per tick (Issue I-07).

## 6. Scale — **Partly built**
- **Built:**
  - one provider call per **location**, not per room;
  - `MaxParallelLocations` = 4 (`WeatherIngestionService.cs:137`);
  - weather loaded once per city per evaluation (`AlertEvaluationService.cs:146-150`);
  - the cross-process lock allows several Workers without double fetching;
  - indexes on `alerts(updated_at_utc)` and `stock_movements(room_id, …)`.
- **Only documented:**
  - batching several coordinates into one Open-Meteo request (spec §8.6);
  - a retention job for old forecasts (spec §12).
- **Not built:**
  - paging of rooms on the server (the frontend sorts and pages the whole list);
  - load tests.

## 7. Audit — **Fully built**
- **Decision:**
  - append-only readings and events;
  - run tables for fetch and evaluation;
  - a frozen "why" snapshot per alert;
  - insert-only requirement history;
  - a stock ledger.
- **Files:**
  - `weather_fetch_runs`, `weather_fetch_attempts`, `weather_readings` (`INSERT IGNORE`, never UPDATE);
  - `alert_events` (`AlertRepository.cs:83`);
  - `alerts.snapshot_json`, `first_reading_id`, `latest_reading_id`;
  - `alert_evaluation_runs`;
  - `room_requirements` (past start refused, `RoomService.cs:341`);
  - `stock_movements`;
  - `alert_rules.updated_by_user_id`.
- **Limits:**
  - Changes to locations, products, rooms and users have **no history table**. Only the current row and `updated_at_utc` are kept.
  - Escalation does not update `snapshot_json` or `rule_code`, so the snapshot shows the *first* reason, not the current one (Issue I-03).
