# Storage Management with Weather Alerts — Specification

## 1. Purpose and users

## 2. Scope

## 3. Out of scope

## 4. Assumptions

## 5. Data model and design decisions

### 5.1 Weather tables

| Table | One row per | Why it exists |
|---|---|---|
| `weather_fetch_runs` | ingestion run (scheduled or manual) | Monitoring ("did the 3 am run work?") and audit ("which run produced this reading?"). Status: `Running`, `Succeeded`, `PartialFailure`, `Failed`, `Skipped`. |
| `weather_fetch_attempts` | location per run | Shows exactly which city failed, why (error message, HTTP status) and how long it took. Also used to decide whether a location's data is fresh. |
| `weather_readings` | weather value (location + type + time + download) | The data the rule engine will judge rooms by. Linked to its run through `fetch_run_id`. |

**Readings are append-only.** When a newer forecast for the same hour arrives, it is stored as a
**new row**, never as an UPDATE of the old one. The reason is audit: a future alert will store the
`weather_reading_id` that caused it, and an inspector must still see the exact numbers months later.
If we overwrote forecasts, the alert would point to numbers that never triggered it.
The repository therefore has no update or delete method for readings.

**Why `valid_at_utc` and `fetched_at_utc` are separate columns.**
`valid_at_utc` is *the time the weather applies to* (e.g. tomorrow 14:00). `fetched_at_utc` is *when
we downloaded it*. The same hour is forecast many times (3 days ahead, 2 days ahead, ... 1 hour ahead),
so we need both to know which forecast was the latest at any moment, and to compare forecast with what
actually happened (see 8.3).

**Duplicates.** `UNIQUE (location_id, reading_type, valid_at_utc, fetched_at_utc)` plus `INSERT IGNORE`
means repeating the same batch can never create duplicate rows.

**All or nothing per location.** All readings of one location in one run are inserted inside one
transaction, so a location never ends up with half a forecast.

**Cost of append-only (row growth).**
Rows per run per location = 1 observation + up to `ForecastDays × 24` forecast hours (past hours of the
current day are dropped, so the real number is lower later in the day).

| Situation | Calculation | Rows per day | Rows per year |
|---|---|---|---|
| Now: 4 cities, hourly, 3 days | 4 × (1 + 72) × 24 | 7,008 | ≈ 2.6 million |
| 20 cities, hourly, 3 days | 20 × (1 + 72) × 24 | 35,040 | ≈ 12.8 million |

At roughly 150–200 bytes per row including indexes, 20 cities is about 2–2.5 GB per year: fine for
MySQL with the `ix_weather_lookup` index, but it grows forever. **Future work:** a retention job that
deletes old *Forecast* rows that no alert references (observations and any row linked to an alert are kept).

### 5.2 Time columns
All `DATETIME(6)` columns hold UTC. See 8.4.

## 6. Technology choices

| Choice | Why (one sentence) |
|---|---|
| **Open-Meteo** | Free for non-commercial use, needs no API key, gives current + hourly forecast in one call, and can return every time as UTC unix seconds. |
| **Polly v8 via `Microsoft.Extensions.Http.Resilience`** | Microsoft's supported way to add retry, circuit breaker and timeouts to a typed `HttpClient`, configured in one readable place. |
| **`BackgroundService` + `PeriodicTimer`** | Built into .NET (no Hangfire/Quartz, so nothing hidden to explain), and `PeriodicTimer` never starts a tick while the previous one is still running. |
| **MySQL `GET_LOCK`** | A lock that every process connected to the database can see (API + Worker, or two Workers), and MySQL frees it automatically if the process holding it dies. |
| **Provider interface (`IWeatherProvider`) + Fake provider** | The Application layer never sees Open-Meteo JSON, so the provider can be swapped with one config value; the Fake provider allows demos and tests with no internet. |

## 7. Alerting rules

## 8. Answers to the 7 problems

### 8.1 Third-party failure
What happens when Open-Meteo is slow, down, or returns errors:

1. **Timeouts.** One HTTP attempt may take at most `AttemptTimeoutSeconds` (10 s); the whole call
   including retries at most `TotalTimeoutSeconds` (60 s). A hanging provider can never block a run.
2. **Retries.** Temporary problems (network error, timeout, HTTP 5xx, 408, 429) are retried up to
   `RetryCount` (3) times with exponential backoff and jitter (about 2 s, 4 s, 8 s, randomly spread).
   For 429 "Too Many Requests" the provider's `Retry-After` header is respected. Other 4xx errors
   (e.g. 400) are **not** retried, because repeating a wrong request cannot fix it.
3. **Circuit breaker.** If at least half of at least 5 attempts in 60 s fail, the circuit "opens" for
   120 s: calls fail immediately instead of hammering a provider that is down. Then one trial call
   decides whether it closes again.
4. **Per-location isolation.** Each city is fetched and saved separately. A failing city is logged and
   recorded in `weather_fetch_attempts`; the other cities continue. The run becomes `PartialFailure`.
5. **The stale rule.** Data older than `StaleAfterMinutes` (default 6 h), or no data at all, is treated
   as **unknown, not as safe**. The API's `latest` endpoint returns `isStale = true`, and `/health`
   reports **Degraded** with the names of the stale cities. The future rule engine must not clear or
   silence alerts based on stale data.

*Example: Open-Meteo is down for 6 hours.* Every hourly run records `Failed` attempts (after the first
failures the circuit opens and later calls fail fast). Nothing crashes; the Worker keeps its schedule.
When the data passes 6 hours old, `/health` turns Degraded and the API marks the data as stale. As soon
as Open-Meteo is back, the next run succeeds and freshness returns to normal automatically.

### 8.2 Alert storms

### 8.3 Forecast vs actual

### 8.4 Time zones
- **Storage is always UTC.** MySQL `DATETIME` has no time zone, so the rule is fixed: C# uses
  `DateTime.UtcNow`, SQL uses `UTC_TIMESTAMP(6)`, and the connection string has `DateTimeKind=Utc`
  so values read back are marked UTC (the API returns them with a `Z`).
- **From the provider we only accept unix time.** We call Open-Meteo with `timezone=GMT&timeformat=unixtime`,
  so every time is "seconds since 1970 UTC" and is converted with
  `DateTimeOffset.FromUnixTimeSeconds(...).UtcDateTime`. We never parse a provider's local time string,
  so daylight-saving or server time-zone settings cannot shift our data.
- **Local time only for display.** Each location stores its IANA zone (e.g. `Asia/Karachi`). The
  `latest` endpoint adds `validAtLocal` (e.g. `2026-12-15T18:00:00+05:00`) next to `validAtUtc`. Comparisons,
  storage and rules always use UTC.

### 8.5 Delivery

### 8.6 Scale
**One provider call per LOCATION, not per room.** All rooms in a city share the same outside weather.

Example: 200 rooms in 20 cities, fetched every hour:

| Strategy | Calls per day | Calls per month (30 d) |
|---|---|---|
| Per room | 200 × 24 = **4,800** | 144,000 |
| Per location (our design) | 20 × 24 = **480** | 14,400 |

Open-Meteo's free, non-commercial limits (from https://open-meteo.com/en/terms, checked 15 Dec 2026):
**fewer than 10,000 calls per day, 5,000 per hour, 600 per minute, and 300,000 per month.**
Our request (4 variables, 3 days) counts as one call. Per-location fetching uses about 5 % of the daily
limit and leaves room for retries, manual runs or a 15-minute interval (20 × 96 = 1,920 per day).
Per-room fetching would use about half the daily limit, and a burst of 200 calls per run is close to the
per-minute limit once retries are added.

Further options if the number of cities grows:
- **Batching:** Open-Meteo accepts several coordinates in one request (`latitude=24.86,31.55&longitude=67.00,74.34`)
  and returns a list. That saves HTTP round trips and connections. The terms count calls with
  "fractional counts" based on variables and time span; we assume each location in a batch still
  counts toward the quota, so batching mainly helps speed, not the limit.
- `MaxParallelLocations` (default 4) keeps us gentle with the per-minute limit.
- The database lock lets us run more than one Worker for availability without double fetching.

### 8.7 Audit
- Readings are **append-only** and keep `fetch_run_id`, so every number can be traced to the exact run
  (when, triggered by whom: `Scheduled` or `Manual`, and with which result).
- `weather_fetch_attempts` records, per city and run, success or failure, HTTP status, error message and
  duration.
- The future `alerts` table will store `weather_reading_id`. Because readings are never updated, an
  inspector months later sees exactly the values that raised the alert, plus `fetched_at_utc`
  (how old the forecast was when the decision was made).
- `source` (`open-meteo` or `fake`) shows which provider produced each value, so demo data can never be
  mistaken for real data.

## 9. Risks

| Risk | Effect | Mitigation |
|---|---|---|
| Provider changes its JSON format | Parsing fails; no new data. | JSON is modelled in one small class (`OpenMeteoModels`) and parsed in one place; a format error becomes a clear `WeatherProviderException` per city; parser tests with a saved sample; stale rule + `/health` Degraded make it visible quickly. |
| Rate limits (429) | Calls rejected. | One call per location, limited parallelism, `Retry-After` respected, circuit breaker stops hammering. |
| Row growth | Disk use and slower queries over years. | Composite index for lookups; retention job for old unlinked forecasts (future work). |
| Clock problems (wrong server clock) | Wrong freshness, wrong "past hour" filtering. | All servers use NTP and UTC; provider times come as unix seconds; freshness uses one clock (the app server's). |
| Provider down for a long time | No new data. | Stale rule: data is treated as unknown, never as safe; Degraded health; history of failed attempts. |
| Two runs overlap (Worker + manual) | Double calls, confusing data. | MySQL `GET_LOCK`; the second run is recorded as `Skipped`, the API returns 409. |
| Bad configuration | Job fails at night. | Options are validated at startup (`ValidateDataAnnotations` + check on start): the process refuses to start with a clear message. |

## 10. Design changes during the build

| Change | Why |
|---|---|
| Target framework **.NET 8 → .NET 10** (both LTS). | The development machines only had the .NET 10 SDK/runtime; .NET 10 is the current LTS. No code changes were needed. |
| DbUp uses its own copy of the connection string with `DateTimeKind` relaxed. | DbUp writes a *local* time into its `schemaversions` journal, which `DateTimeKind=Utc` rejects. Application tables still follow the UTC rule. |
| Extra setting `Weather:RetryBaseDelaySeconds` (default 2). | The 2 s base delay was hard-coded in the design; making it a setting lets the resilience tests run with 0 s delay instead of waiting ~6 s. |
| `Microsoft.Extensions.*` packages upgraded from 8.x to 10.0.15. | `Microsoft.Extensions.Http.Resilience` 10.x requires them; mixing versions caused package-downgrade errors. |
| Tests project now references Infrastructure. | The Open-Meteo parser and the Polly pipeline live in Infrastructure and must be tested there. |
| Worker shares the API's `UserSecretsId` and runs in `Development` through `launchSettings.json`. | One `dotnet user-secrets set` configures both processes; user secrets are only loaded in Development. |
| API returns enums as names (`"Succeeded"`), not numbers. | Readable for other systems and stable if enum order changes. |
| `/health` returns JSON with every check. | With a second check (`weather-freshness`) the plain word "Degraded" did not say *what* was degraded. |
| `POST /api/weather/fetch-runs` runs the job during the request, then returns 202 + summary. | Simplest design that still gives 409 on overlap. A fully asynchronous version (queue the run, return 202 + `Location` immediately) is possible later if runs get long. |
| `http_status` is only filled for failed attempts. | The Fake provider has no HTTP; a success needs no status. |
| Polly's own log category set to `Error`. | Our pipeline logs every retry and circuit change in plain words; Polly's built-in logs added a full stack trace per failed attempt. |
