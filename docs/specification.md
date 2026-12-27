# Storage Management with Weather Alerts — Specification

DI-322 Web Technologies, Project 2. Plain-language design document. Status as of 16 Dec 2026 (auth + frontend Part 1 added).

![Component diagram](diagrams/component-diagram.png)

*Component diagram: the running parts and the main flow (steps 1 to 8). How to read it: [diagrams/README.md](diagrams/README.md).*

## 1. Purpose and users
A company runs cold storage rooms in several cities. Outside heat and humidity put the stock in those
rooms at risk. The system collects weather for every city on a schedule, stores it safely, and a rule
engine compares it with what each room needs (its requirement made stricter by the products in it), so staff
are warned in time.

Users (roles, built as JWT roles): **Room Operator** (looks after rooms, will acknowledge alerts), **Regional Manager**
(will resolve alerts for a region), **Administrator** (manages master data and settings, triggers runs).
Today the API enforces one difference: only Administrators may change locations or trigger a weather run;
everyone signed in may read.
Other company systems are also users: they read data through the REST API.

## 2. Scope
What is **built** and works today:
- Locations (cities) with coordinates and IANA time zone: create, list, get, update, soft delete.
- Scheduled weather ingestion from Open-Meteo for every active location (Worker process), with retry,
  circuit breaker and timeouts (Polly), a database lock so runs never overlap, and a record of every run
  and every per-city attempt.
- Weather API: stored readings (filter + paging), latest weather per location with a freshness verdict,
  run history, run details, manual "fetch now".
- `/health` with a MySQL check and a weather-freshness check.
- One error format for every error (ProblemDetails with `traceId` and `correlationId`), request logging.
- Database migrations on startup (DbUp), unit tests, Swagger.
- Users with JWT login and three roles; Administrator-only writes; 401/403 as ProblemDetails; demo users
  in development.
- Web frontend Part 1 (**ColdWatch**): login, app shell, Overview globe with the latest weather per city
  (see section 13).
- Storage rooms: create, edit, deactivate, status (Active / Maintenance / Offline), cooling, heating and
  dehumidify capacity. Five demo rooms seeded in development.
- **Room requirements with history**: a change is a new row with its own start time (past, current, upcoming);
  nothing is overwritten.
- **Products** with their own temperature / humidity needs, and **stock movements** (In / Out). Stock is never
  stored: it is the sum of the movements up to a moment ("as of"), and an Out can never take it below zero.
- The **effective range** of a room: its current requirement made stricter by the products in stock, and the
  **outside limits** that follow from it (section 7).
- Operator ↔ room assignments: operators see and change only their rooms.
- Editable **alert rules** (`alert_rules` table) and **user administration** (Administrator).
- The **rule engine** (section 7): runs after every weather fetch, or by hand, raises / escalates / repeats /
  auto-resolves alerts, with storm protection (section 8.2) and a frozen snapshot of why each alert fired.
- The **alerts API**: list with filters and `changedSinceUtc`, summary, detail with timeline,
  acknowledge (any role), resolve (manager or admin, note required), evaluation run history.
- A demo-only **weather simulator** (Administrator, development only) to show the alerts without waiting
  for a real heatwave.
- Web frontend Part 2: Alerts center, alert detail / print view, Weather pages (cities, readings, fetch
  runs, evaluations, simulate).
- Web frontend Part 3: Rooms list and room detail (stock, movements, requirements, status), Master data
  (locations, rooms, products), Admin (alert rules, users), the globe's Alerts layer, error pages, Playwright
  smoke and accessibility tests.

Everything in the brief is built. Ideas for later are in section 12.

## 3. Out of scope
We do **not**:
- read sensors inside the rooms. "Weather" means the outside weather of the city.
- control cooling machines. The system only warns.
- send e-mail, SMS or push messages. Other systems must ask the API (pull).
- build a mobile app. The web frontend is responsive and works on phones; there is no native app.
- support more than one company (no multi-tenancy) or more than one database server.
- use weather sources other than Open-Meteo (the code allows it, but only Open-Meteo and a Fake provider exist).

## 4. Assumptions
- All rooms in one city share the same outside weather, so one weather call per city is enough.
- Open-Meteo's free, non-commercial plan is allowed for a university project and its limits are enough (see 8.6).
- The servers have internet access and a correct clock (NTP). All times are handled in UTC.
- The API and the Worker connect to the same MySQL database. The API is started first so it can create the tables.
- Weather older than `StaleAfterMinutes` (6 hours by default) can no longer be trusted.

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

### 5.3 Other decisions
| Decision | Reason |
|---|---|
| `locations` are soft-deleted (`is_active = false`) | Old weather rows and attempts point to the location with a foreign key; deleting it would break that history. |
| `UNIQUE (name, country_code)` on `locations` | Two "Lahore, PK" rows would split the weather history in two. The constraint is the real guarantee; the service also checks first to give a friendly 409. |
| Named foreign keys on every link | Readable error messages and diagrams; the database itself refuses an attempt or reading for a city or run that does not exist. |
| `weather_fetch_attempts` is the source of "freshness" | It records success per city and run, including runs that stored 0 new rows. |

### 5.4 Users
| Column / decision | Reason |
|---|---|
| `users.username` UNIQUE | Login name; the database guarantees no two accounts share it. |
| `password_hash` (PBKDF2 via ASP.NET Core Identity `PasswordHasher`) | Never the password itself. A random salt per user means equal passwords give different hashes. |
| `role` ENUM(`RoomOperator`,`RegionalManager`,`Administrator`) | One role per user is enough for the brief; the ENUM makes an invalid role impossible. |
| `is_active` | Disable an account without deleting it (later alerts will reference users). Inactive users cannot log in. |
| Same 401 text for unknown user, wrong password and inactive user | An attacker cannot find out which usernames exist. |

`users` is linked to alert events, requirement rows, stock movements, rule edits and room assignments
(`user_id` columns), so every change says who made it.

### 5.5 Rooms, requirements, products, stock (Part 3, scripts 0012–0018)
| Table / decision | Reason |
|---|---|
| `room_requirements` (one row per change, `effective_from_utc`, `UNIQUE (room_id, effective_from_utc)`) | The brief: "a requirement change is a new row". The current requirement is the newest row whose start is not in the future; later rows are **Upcoming**. Old alerts can still be explained with the requirement they used. The old limit columns on `rooms` were moved here (0013) and dropped. |
| `products` (own temperature / humidity range, `UNIQUE (name)`, soft delete) | A product's needs make the room's range stricter. Soft delete keeps old movements readable; a product still in stock cannot be deactivated (409). |
| `stock_movements` (append-only, `quantity > 0`, direction In / Out) | Stock is **derived**, never stored, so it cannot drift from its history and can be shown "as of" any moment. A movement locks the room row (`SELECT … FOR UPDATE`) before checking the sum, so two Outs at once cannot take the stock below zero. |
| `rooms.status` (Active / Maintenance / Offline) + heating and dehumidify capacity | A room out of service is not checked by the engine and its open alerts are resolved with the new reason `RoomNotOperational` (0018). The status change takes the engine's lock, so it never runs in the middle of an evaluation. |
| `alert_rules` (code, severity, margin, lookahead, active) | The thresholds an Administrator may change. Each alert's snapshot copies the values it used. |
| `user_room_assignments` | Which rooms a Room operator may see and change. Managers and Administrators see all rooms. |

Full picture of the tables, generated from the real database ([editable file](diagrams/erd.drawio)):

![Entity relationship diagram](diagrams/erd.png)

## 6. Technology choices

| Choice | Why (one sentence) |
|---|---|
| **Open-Meteo** | Free for non-commercial use, needs no API key, gives current + hourly forecast in one call, and can return every time as UTC unix seconds. |
| **Polly v8 via `Microsoft.Extensions.Http.Resilience`** | Microsoft's supported way to add retry, circuit breaker and timeouts to a typed `HttpClient`, configured in one readable place. |
| **`BackgroundService` + `PeriodicTimer`** | Built into .NET (no Hangfire/Quartz, so nothing hidden to explain), and `PeriodicTimer` never starts a tick while the previous one is still running. |
| **MySQL `GET_LOCK`** | A lock that every process connected to the database can see (API + Worker, or two Workers), and MySQL frees it automatically if the process holding it dies. |
| **Layered projects (Api, Application, Domain, Infrastructure, Worker)** | Business rules do not depend on MySQL or HTTP, so they can be unit-tested with fakes and each layer can be explained on its own. See the diagram below this table. |
| **Dapper + hand-written SQL** | Course requirement; we see and control every query. |
| **DbUp** | Plain numbered `.sql` files run exactly once, in order, and are kept in Git. |
| **ProblemDetails (RFC 7807) for every error** | One error shape for all clients, with `traceId` and `correlationId` so a reported error can be found in the logs. |
| **`ServiceResult` instead of exceptions for normal outcomes** | "Not found" or "duplicate" are expected answers, not crashes; exceptions are kept for real failures and mapped once in `GlobalExceptionHandler`. |
| **JWT bearer tokens, HMAC-SHA256** | Stateless: the API checks the signature and role on every request without a session table; one secret key (`Jwt:SigningKey`, user-secrets) because only our own API issues and reads the tokens. |
| **React + Vite + TypeScript frontend** | See section 13 and [frontend/README.md](../frontend/README.md). |
| **Provider interface (`IWeatherProvider`) + Fake provider** | The Application layer never sees Open-Meteo JSON, so the provider can be swapped with one config value; the Fake provider allows demos and tests with no internet. |

![Application architecture](diagrams/application-architecture.png)

*Application architecture: layers and classes. Solid arrow = depends on, dashed arrow with a triangle = implements.*

## 7. Alerting rules

The rules are pure functions in `Application/Alerts/AlertRules.cs` (unit-tested in `AlertRulesTests`).
They compare the **outside** weather of a room's city with the room's limits. Severity, margin, lookahead and
on/off come from the `alert_rules` table (seed in `0016`, editable in **Admin → Alert rules**); only
`ClearChecksToResolve` stays in `appsettings.json`.

**Effective range** (`Application/Rooms/RoomConditions.cs`, tested in `RoomConditionsTests`): start from the
room's current requirement; every product in stock can make a bound stricter (a higher minimum, a lower
maximum). If the bounds cross (one product needs colder than another can stand), the range is a **conflict**.

**Outside limits** (how much outside weather the room's equipment can handle):

- **Heat limit = effective max °C + cooling capacity °C** (e.g. KHI-02 Frozen: −18 + 52 = 34 °C)
- **Cold limit = effective min °C − heating capacity °C**
- **Humidity limit = effective max % + dehumidify capacity %**

| Family | Rule code | Reading | Condition | Severity (seed) |
|---|---|---|---|---|
| Heat | `HEAT_OBSERVED_ABOVE_LIMIT` | latest observation | temperature > heat limit | Critical |
| Heat | `HEAT_OBSERVED_NEAR_LIMIT` | latest observation | temperature ≥ heat limit − margin (2) | Warning |
| Heat | `HEAT_FORECAST_ABOVE_LIMIT` | first forecast hour within the lookahead (48 h) | temperature > heat limit | Warning |
| Cold | `COLD_OBSERVED_BELOW_LIMIT` | latest observation | temperature < cold limit | Critical |
| Cold | `COLD_OBSERVED_NEAR_LIMIT` | latest observation | temperature ≤ cold limit + margin (2) | Warning |
| Cold | `COLD_FORECAST_BELOW_LIMIT` | first forecast hour within the lookahead (48 h) | temperature < cold limit | Warning |
| Humidity | `HUMIDITY_OBSERVED_ABOVE_LIMIT` | latest observation | humidity > humidity limit | Warning |
| Humidity | `HUMIDITY_FORECAST_ABOVE_LIMIT` | first forecast hour within the lookahead (48 h) | humidity > humidity limit | Warning |
| Stale data | `STALE_WEATHER_DATA` | last successful fetch | older than `Weather:StaleAfterMinutes` (360), or none | Warning |
| Requirement conflict | `REQUIREMENT_CONFLICT` | products in stock | their ranges (or the room requirement) do not overlap | Critical |

- A rule that is switched off raises nothing. A rule edit applies to the **next** evaluation; alerts already
  raised keep the values in their snapshot.
- `REQUIREMENT_CONFLICT` does not depend on the weather, so it is raised even when the weather is stale.
- Per family the first matching line wins (observation before forecast): an observation is a fact, a
  forecast is a prediction.
- **Stale data is unknown, never safe.** When a city's data is stale, only `StaleData` is raised; Heat,
  Cold and Humidity are neither raised nor counted as clear for that run.
- The forecast used is the **newest** forecast per hour (`fetched_at_utc`), from the current hour on.
- An alert stores `first_reading_id` and `latest_reading_id` (FKs to the append-only `weather_readings`)
  and a **snapshot** (`snapshot_json`): rule, value, limit, formula, the effective range then, the products
  that made it stricter and the rule values at that moment. The alert detail screen is built only from this snapshot, so later edits cannot
  rewrite history.
- A room set to Maintenance or Offline is skipped; its open alerts are resolved with `RoomNotOperational`.

**Lifecycle** (`AlertLifecycle.Decide`, unit-tested): per room and family, one run gives one decision.

| Finding now | Open alert | Decision | Effect |
|---|---|---|---|
| problem | none | Raise | new alert, event `Raised` |
| problem, higher severity | yes | Escalate | same alert becomes Critical, event `Escalated` |
| problem, same or lower | yes | Repeat | `occurrence_count + 1`, `last_seen_at_utc` (no event) |
| no problem | yes | ClearCheck | `consecutive_clear_checks + 1` |
| no problem for `ClearChecksToResolve` (3) runs in a row | yes | AutoResolve | state Resolved, reason `ConditionCleared`, or `ForecastDidNotOccur` if it was raised from a forecast and never seen in an observation |
| stale | any | None | nothing changes |

Severity never goes down on an open alert. Acknowledged alerts keep being updated by the engine.
People: **acknowledge** (any role, optional note) and **resolve** (Regional manager or Administrator,
note required); both are events with the user's id.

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
   reports **Degraded** with the names of the stale cities. The rule engine does not clear or
   silence alerts based on stale data.

*Example: Open-Meteo is down for 6 hours.* Every hourly run records `Failed` attempts (after the first
failures the circuit opens and later calls fail fast). Nothing crashes; the Worker keeps its schedule.
When the data passes 6 hours old, `/health` turns Degraded and the API marks the data as stale. As soon
as Open-Meteo is back, the next run succeeds and freshness returns to normal automatically.

### 8.2 Alert storms
- **One open alert per room and family**, enforced by the database, not only by code: the stored generated
  column `open_key = CASE WHEN state <> 'Resolved' THEN CONCAT(room_id, ':', family) END` has a UNIQUE
  index. Resolved alerts have `NULL` (MySQL allows many `NULL`s in a unique index), so history is unlimited
  but a second open Heat alert for KHI-02 is impossible, even if two processes raced.
- A repeat updates **one row** (`occurrence_count`, `last_seen_at_utc`, `latest_reading_id`) instead of
  inserting a new alert; the screen shows "Seen ×7".
- Evaluations never overlap: the MySQL lock `alert_evaluation` (`GET_LOCK`); a second run is recorded as
  `Skipped`, and `POST /api/alerts/evaluations` answers 409.
- Weather is loaded **once per city** per run, not per room.
- The frontend toasts only **new or escalated** Critical alerts, never repeats.

*Example:* a heatwave lasts three days and the Worker runs hourly. KHI-02 gets one alert, raised once,
"Seen ×72"; when the observations drop below the limit for three runs it resolves itself.

### 8.3 Forecast vs actual
What is built: `weather_readings` keeps both `Observation` and `Forecast` rows, and every forecast keeps
`valid_at_utc` (the hour it is for) and `fetched_at_utc` (when we downloaded it). So for any past hour we
can compare what was forecast (and how many hours ahead) with what was observed.

How the rule engine uses it: the **observation wins**. Per family the observation rules are checked first; a
forecast can only raise a Warning, never a Critical. An alert raised from a forecast is marked
`forecast_only` with `expected_at_utc` (the hour it predicted). If an observation later confirms the problem,
`forecast_only` becomes false. If the problem never shows up and three clear runs pass, the alert resolves with
reason `ForecastDidNotOccur`, and the detail screen says "The forecast did not come true." This keeps the
forecast's accuracy visible in the audit trail.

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
**Pull, not push.** Clients (our frontend, and any other system) poll
`GET /api/alerts?changedSinceUtc=...`, which returns every alert whose `updated_at_utc` is at or after that
time, plus `serverTimeUtc` to use for the next call.

The flow, end to end:
1. The Worker fetches weather → `WeatherIngestionService` calls `AlertEvaluationService.EvaluateAsync`
   (`AfterFetch`).
2. The engine raises / escalates / repeats / resolves, and stamps `updated_at_utc`.
3. Every 60 s the frontend's `useAlertPolling` asks for the changes since the last `serverTimeUtc`
   (paused while the browser tab is hidden).
4. `mergeAlerts` updates the cached list pages in place (no full reload), and a new or escalated Critical
   gives a toast "Critical: KHI-02 Frozen heat above limit" with a **View** button.

**Why polling:** no webhooks to secure, register or retry; works through any proxy and firewall; a client
that was offline simply asks again from its last time; the server holds no connection per client.
**Cost:** up to 60 s delay. Acceptable here: weather changes hourly.
**The 5-second overlap:** `serverTimeUtc` is the server's clock minus 5 s, so a change committed while a
poll is running is fetched again next time rather than lost. Duplicates are harmless (the merge replaces
by id).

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
- Each alert stores `first_reading_id` and `latest_reading_id`. Because readings are never updated, an
  inspector months later sees exactly the values that raised the alert, plus `fetched_at_utc`
  (how old the forecast was when the decision was made), and the fetch run that brought them.
- `snapshot_json` freezes the rule, value, limit, formula and the room's limits at the moment of raising.
- `alert_events` is append-only: Raised, Escalated (from → to severity), Acknowledged, Resolved, each with
  time, user (`NULL` = the system), note and evaluation run. `alert_evaluation_runs` records every engine
  run (trigger, counters, status).
- The alert page prints to a white "Save as PDF" page for an inspection file.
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
| An Administrator sets a rule too loose (or switches it off) | Real risks are not reported. | Only Administrators can edit; each edit stores who and when (`updated_by_user_id`, `updated_at_utc`); the UI explains every rule; the rule shape is validated (no margin where the rule has none, lookahead 1–168 h). |
| A wrong movement is recorded | Stock is wrong. | Movements are never edited or deleted; a correction is a movement the other way, so the mistake and its fix both stay in the history. |
| Two people take stock out at the same moment | Stock below zero. | `SELECT … FOR UPDATE` on the room row inside the transaction; the second Out sees the first and is refused (422). |
| The frontend computes something differently from the API | Screens and alerts disagree. | Effective range, limits, risk and stock come only from the API (`/conditions`, `/stock`); the frontend only formats them. |
| A crash in one screen | White page. | Error boundaries around the app and every page; the router's error page; API-unreachable page with Retry. |
| Bad configuration | Job fails at night. | Options are validated at startup (`ValidateDataAnnotations` + check on start): the process refuses to start with a clear message. |

## 10. Design changes during the build

Compared with the first commits and the brief. "TO CONFIRM" = the reason is not visible in the code or
commit messages: the team fills it in.

| Area | Planned | Built | Why it changed | Commit |
|---|---|---|---|---|
| Project and domain | Prototype `CoolingSystem.*` solution (`.slnx`) with one `CoolingUnit` entity | `StorageAlerts.*` solution (`.sln`) with Locations + weather, layered projects | TO CONFIRM | `ffe012f` → `66aab32` |
| Database | Prototype kept data in memory (`InMemoryCoolingUnitRepository`) | MySQL 8.4 (InnoDB) through Dapper, schema by DbUp | Dapper is required by the course; choice of MySQL: TO CONFIRM | `66aab32` |
| Target framework | .NET 8 (course brief) | .NET 10 (LTS) — already in the very first commit | The development machines only had the .NET 10 SDK/runtime; .NET 10 is the current LTS. No code changes were needed. | `ffe012f` |
| `Microsoft.Extensions.*` packages | 8.x | 10.0.15, then 10.0.16 | `Microsoft.Extensions.Http.Resilience` 10.x requires them; mixing versions caused package-downgrade errors. Raised to 10.0.16 with auth because `Microsoft.Extensions.Identity.Core` 10.0.15 and its dependency `Microsoft.Bcl.Cryptography` 10.0.2 have published security advisories (NU1902/NU1903); `Microsoft.Bcl.Cryptography` is pinned to 10.0.16. | `c8ce1de`, this change |
| Scheduler | BackgroundService + PeriodicTimer | Same (no Hangfire/Quartz) | No change. | `c8ce1de` |
| Weather readings | Append-only | Append-only, `INSERT IGNORE` + unique key | No change. | `c8ce1de` |
| Retry delay | 2 s base delay, fixed | Setting `Weather:RetryBaseDelaySeconds` (default 2) | Lets the resilience tests run with 0 s delay instead of waiting ~6 s. | `c8ce1de` |
| DbUp connection | Same connection string as the app | DbUp gets a copy with `DateTimeKind` relaxed | DbUp writes a *local* time into its `schemaversions` journal, which `DateTimeKind=Utc` rejects. Application tables still follow the UTC rule. | `66aab32` |
| Tests | Application + Domain only | Tests also reference Infrastructure and Api | The Open-Meteo parser, the Polly pipeline and the error handler live there and must be tested there. | `c8ce1de`, this change |
| Worker configuration | Own settings | Shares the API's `UserSecretsId`; runs in `Development` via `launchSettings.json` | One `dotnet user-secrets set` configures both processes; user secrets are only loaded in Development. | `c8ce1de` |
| API enums | Not specified | Sent as names (`"Succeeded"`), not numbers | Readable for other systems and stable if enum order changes. | `c8ce1de` |
| `/health` | Plain text | JSON with every check | With a second check (`weather-freshness`) the plain word "Degraded" did not say *what* was degraded. | `c8ce1de` |
| Manual trigger | `POST /api/weather/fetch-runs` returns 202 | Runs the job during the request, then returns 202 + summary | Simplest design that still gives 409 on overlap. A queued version is possible later. | `c8ce1de` |
| `http_status` column | Filled for every attempt | Only for failed attempts | The Fake provider has no HTTP; a success needs no status. | `c8ce1de` |
| Polly logging | Default | Polly's log category set to `Error` | Our pipeline logs every retry and circuit change in plain words; Polly's built-in logs added a stack trace per failed attempt. | `c8ce1de` |
| Error handling | Every unhandled exception → 500 | 400/404/409/422/503 (+`Retry-After`)/500 mapping, correlation id, request logging, one error shape incl. model-binding errors | Quality pass before submission: a database outage is not a bug (503, try again), and support needs one id to find a request in the logs. | this change (not yet committed) |
| Authentication | JWT roles, after rooms/alerts | Built first, before rooms/alerts: `users` table, login, `[Authorize]` everywhere (fallback policy), Administrator-only location writes and manual run | The frontend needed a real login and roles; building it with fake users would have meant rewriting it later. | this change (not yet committed) |
| Token lifetime | Not specified | 60 min access token, **no refresh token**; the frontend signs out at expiry | Simplest secure option for the project; a refresh token needs storage and revocation logic. | this change |
| Demo users | Part of one "demo seeder" for users, rooms, products, stock | Users only, `Seed:DemoData` (true only in `appsettings.Development.json`), never in Production; password in `appsettings.Development.json` | The other tables do not exist yet. A committed dev-only password lets the team and examiner sign in; Production never seeds. | this change |
| CORS | Not planned | Policy `Frontend`, origins from `Cors:AllowedOrigins` (default `http://localhost:5173`) | Needed when the frontend is not served through the Vite proxy (e.g. `npm run preview` on another port, or a deployed frontend). | this change |
| Swagger nullability | Every response field optional in the OpenAPI file | Non-nullable C# properties are `required` in Swagger; `Offset` is no longer a query parameter (`PagedQuery.GetOffset()`) | The frontend generates its TypeScript types from Swagger; without this every field was `T | undefined`, and `Offset` was a fake parameter. | this change |
| Frontend | None ("Swagger is the only user interface") | React frontend Part 1 in `frontend/` | Required by the brief's frontend part; see section 13. | this change |
| Room cooling capacity | In the brief | `rooms.cooling_capacity_c`; heat limit = room max + capacity | Simplest model of "how much the unit can cool below the outside air". | Part 2 |
| Alert rules | A configurable rules table | Part 2: rules in code with thresholds in `Alerts` settings. Part 3: the `alert_rules` table holds severity, margin, lookahead and on/off; the logic stays in code (`AlertRules.cs`) | The table gives the Administrator control without a rule interpreter: the *kinds* of rule are fixed and tested, their *numbers* are data. `HeatWarningMarginC`, `ColdToleranceC`, `ColdCriticalDropC`, `HumidityCriticalOverPct` and `ForecastHorizonHours` were removed from `appsettings.json`. | Part 3 |
| Cold limit | Room min − `ColdToleranceC` (a setting) | Effective min − the room's **heating capacity** | Same idea as the heat limit: what the room's own equipment can handle, per room. | Part 3 |
| Humidity limit | Room max (+10 % for Critical) | Effective max + the room's **dehumidify capacity** | Per-room equipment again. The separate "far above" Critical rules were dropped; the Administrator can raise a rule's severity instead. | Part 3 |
| Rule input | Room requirements from products | Effective range = current requirement made stricter by the products in stock | Built in Part 3. | Part 3 |
| Room limits | Columns on `rooms` | `room_requirements` rows with a start time (0013 moved the old values over) | "A requirement change is a new row". | Part 3 |
| Who sees which room | Not specified | `user_room_assignments`; operators see and change only their rooms (403 otherwise); alerts stay visible to all roles | Smallest model of "an operator works in some rooms" that the brief's roles need. | Part 3 |
| Calculations for the screens | — | `GET /api/rooms/{id}/conditions` (with `withProductId` preview) and `GET /api/rooms/{id}/stock?asOfUtc=` | The backend stays the one source of truth: the frontend never repeats the effective-range or limit maths. | Part 3 |
| Re-opening | A resolved alert could be re-opened | No `Reopened` event: the next problem raises a **new** alert | Simpler history; the unique `open_key` allows one open alert per room + family. | Part 2 |
| Optimistic concurrency | Not planned | `row_version` on alerts; acknowledge/resolve send `expectedVersion`, a mismatch → 409 | Two people acting on the same alert must not overwrite each other. Bumped only on state or severity changes, not on repeats, so polling does not cause false conflicts. | Part 2 |
| Engine trigger | Separate scheduled job | Runs right after every weather fetch (`AfterFetch`), plus manual (`POST /api/alerts/evaluations`) and simulation | New data is the only thing that can change a decision; running on fetch avoids a second schedule. | Part 2 |
| Demo data | Seeder for rooms, products, stock | Users, five rooms with a first requirement, three products, operator1 assigned to KHI-01 and KHI-02. **No stock** | Stock must come from real movements; seeding movements would be invented data. | Part 3 |
| Heatwave demo | Not specified | `POST /api/demo/weather-readings` (Administrator, only when `Demo:Enabled`, 404 otherwise); fetch trigger `Simulated`, source `simulation` | Show alerts on demand without faking data: simulated rows are clearly marked and kept apart in the audit trail. | Part 2 |
| Alert delivery | Polling with `changedSinceUtc` (pull, not push) | Built as planned, with a 5 s overlap (`serverTimeUtc` = now − 5 s) | See 8.5. | Part 2 |
| Rooms, requirements, products, stock, admin screens | In the brief and README feature table | Built | — | Part 3 |
| Rule engine classes | One evaluator class per condition (`IRuleConditionEvaluator`, Strategy pattern), `EffectiveRequirementCalculator`, `AlertDecider` | Static pure functions: `AlertRules` (one method per family), `RoomConditions`, `AlertLifecycle`, run by `AlertEvaluationService` | TO CONFIRM (the code comments only say that pure functions are easy to unit-test) | `d243eac` |
| Acknowledgements | Own table `alert_acknowledgements` | A row in `alert_events` with type `Acknowledged`, the user and the note | One append-only timeline per alert (comment in script `0011`) | `d243eac` |
| Roles | Tables `roles` and `user_roles` | ENUM column `users.role`, one role per user | One role per user is enough for the brief (see 5.4) | `3da0865` |
| Stock endpoints | Own `StockController` | Part of `RoomsController` (`/api/rooms/{id}/stock`, `/api/rooms/{id}/stock-movements`) | TO CONFIRM | `d243eac` |
| Names | `rule_evaluation_runs`, `storage_rooms`, lock `rule_evaluation`, `StockMovementRepository`, `MovementDirection`, `WeatherFetchBackgroundService` | `alert_evaluation_runs`, `rooms`, lock `alert_evaluation`, `StockRepository`, `StockDirection`, `WeatherFetchWorker` | TO CONFIRM | `c8ce1de`, `d243eac` |
| Layer rule | The API uses Infrastructure only to register services | `ApiControllerBase` and `AuthController` read claim names from `JwtTokenIssuer`; `GlobalExceptionHandler` calls `DatabaseErrors`; the Worker catches `MySqlException` (red arrow in the architecture diagram shows the API part) | TO CONFIRM | TO CONFIRM |

## 11. Holes we found ourselves
Problems we found while reviewing our own work. Not fixed yet unless stated.

1. **A redundant index.** `ix_weather_lookup (location_id, reading_type, valid_at_utc)` is the left part of
   the unique key `uq_weather_reading`, which MySQL can use for the same lookups. It costs disk and insert
   time for nothing. Fix: a new migration that drops it (never edit `0005`).
2. **Runs can stay `Running` forever.** If a process is killed in the middle of a run, nobody closes its
   row. The lock is freed (MySQL drops it with the connection), but the history shows a run that never ends.
   Fix: on startup, mark old `Running` rows as `Failed`.
3. **Anyone could trigger a manual run.** *Fixed:* `POST /api/weather/fetch-runs` now needs an Administrator
   token. An Administrator could still call it in a loop (the lock prevents overlap, not repetition); a rate
   limit would close that.
4. **The manual trigger keeps the HTTP request open** for the whole run (seconds normally, up to about a
   minute per city batch when Open-Meteo is slow).
5. **Each process has its own circuit breaker.** The API and the Worker do not share the "provider is down"
   knowledge, so both may try a broken provider.
6. **Skipped runs are rows too.** Many overlapping triggers create many `Skipped` rows. Harmless, but noise.
7. **Swagger is only on in Development.** Fine for the demo, but other teams cannot browse the docs on a server.
8. **Database errors used to return 500.** Fixed: they now return 503 with `Retry-After`.
9. **No login rate limit.** `POST /api/auth/login` can be tried without limit, so a weak password could be
   guessed. Fix: ASP.NET Core rate limiting on the login endpoint, plus lockout after N failures.
10. **Tokens cannot be revoked.** Disabling a user (`is_active = false`) stops new logins, but a token already
   issued stays valid until it expires (max. `Jwt:ExpiryMinutes`). Fix: short tokens + refresh tokens, or
   re-check `is_active` per request.
11. **The token is in sessionStorage.** Readable by any script on the page if an XSS bug ever appears. We use
   no third-party scripts and never inject API text as HTML; an httpOnly cookie would be safer (needs CSRF
   protection). See the frontend README.
12. **One request per city.** The Overview calls `/weather/latest` once per location (4 now). Fine for tens of
   cities; for hundreds a batch endpoint (`GET /api/weather/latest?locationIds=...`) would be needed.

## 12. What we would do with another month
- **Live push (SignalR):** today the Alerts center polls every 60 s. A SignalR hub could push "alert raised"
  and "stock changed" at once, with polling kept as the fallback.
- **Offline use for operators:** a service worker and a queue of movements recorded without network, sent
  when the connection returns (the server would still refuse an Out larger than the stock).
- **Translations (i18n):** all texts are English strings in the components; Urdu would need a message
  catalogue (e.g. `react-intl`) and right-to-left layout checks.
- **Globe clustering:** with hundreds of cities the markers overlap; group nearby cities into one marker with
  a count and split them when zooming in.
- Fix the holes in section 11 (drop the redundant index, close abandoned runs, rate-limit login and the
  trigger, refresh tokens or an httpOnly cookie).
- A retention job for old forecast rows that no alert uses.
- Integration tests that start the real API against a throw-away MySQL (WebApplicationFactory + a test container),
  and Playwright tests against a fresh database instead of the development one.
- Dockerfiles for the API and the Worker, and a CI pipeline that builds and tests every pull request.

## 13. Frontend architecture

The frontend (`frontend/`, details in [frontend/README.md](../frontend/README.md)) is a single-page React app.
It is a separate client of the same REST API, with no special backend access.

**Layers inside the frontend** (same idea as the backend: each layer has one job):

| Layer | Folder | Job |
|---|---|---|
| Pages / features | `src/features/*` | What a screen shows and how it reacts. No `fetch` here. |
| Query hooks | `src/api/queries/*` | One hook per endpoint (TanStack Query): caching, polling, retries, loading/error state. |
| HTTP client | `src/api/client.ts`, `errors.ts` | Base URL, Bearer token, 20 s timeout, ProblemDetails → `ApiError`, central 401/403 handling. |
| Types | `src/api/generated/schema.ts` | Generated from the API's Swagger (`npm run gen:api`), never written by hand (except `/health`, which is not in Swagger). |
| Auth | `src/auth/*` | Session (memory + sessionStorage), expiry timer, route guards, role checks for display. |
| Design system | `src/components/ui`, `src/styles/tokens.css` | Glass components and tokens; colours defined once as CSS variables. |

**Request path:** `OverviewPage → useLocations / useLatestWeatherForLocations → apiFetch → Vite proxy (dev) → API`.

**Decisions**

| Decision | Reason |
|---|---|
| Vite dev proxy for `/api` and `/health` | Browser and API look like one origin in development, so no CORS is needed. CORS is configured anyway for other set-ups. |
| Types generated from Swagger | A renamed or removed field in the API breaks `npm run build` instead of failing silently in the browser. |
| Server state in TanStack Query, no global store | Almost all state is server data; Query already caches it, refreshes it (weather every 5 min, run strip and health every 60 s) and gives loading/error states. Local UI state (layer, day, selected city) is plain `useState`. |
| Roles checked in the UI **and** the API | The UI hides what a role cannot do (better experience); the API enforces it (security). |
| Token in sessionStorage, 401 → sign out | See hole 11 and the frontend README for the trade-off. |
| Times: UTC from the API, converted only for display with `Intl` + the city's IANA zone | Same UTC rule as the backend (8.4). The day strip groups readings by the city's **local** day. |
| Stale data shown as "unknown" | Same rule as the API: stale markers are grey, dashed and labelled STALE, never coloured as if fresh. |
| 3D globe lazy-loaded, 2D map fallback | three.js is ~2 MB; it is only downloaded on screens that show the globe. Without WebGL, or if the user picks 2D, an equirectangular 2D map shows the same data. |
| No placeholder data | Every number on screen comes from the API. Effective range, outside limits, 48 h risk and stock "as of" are computed only by the backend (`/conditions`, `/stock`); the frontend formats them. |
| Forms: react-hook-form + zod, server errors mapped to fields | The zod schema gives instant messages (e.g. an Out larger than the stock); the API still checks everything, and its 400/409/422 answers are shown on the field or as the form message (`lib/forms.ts`). |
| Dialogs fill their form once when they open (`useOnOpen`) | A background refetch gives the dialog a new object; resetting the form then would wipe what the user typed. Found by the Playwright tests. |
| "Discard changes?" before closing a changed form | No silent loss of input. |
| Error boundaries per page + 403 / 404 / API-unreachable pages | A crash or an outage shows a clear page with a way back instead of a white screen. |
| Playwright smoke + axe tests against the running app | Unit tests cannot prove that the real API, proxy and browser work together; axe catches accessibility mistakes we would not see. |
| Filters in the URL (`useUrlState`) | A filtered alert view is a shareable link, survives refresh, and Back/Forward undo filter changes. |
| Polling + merge instead of refetching the whole list | `useAlertPolling` asks only for changes (`changedSinceUtc`) every 60 s and `mergeAlerts` patches every cached page; the list never flickers and the server sends a few rows instead of 50. Paused while the tab is hidden. |
| Optimistic acknowledge / resolve | The badge and timeline change at once; on error the old cache is put back. A 409 (someone else changed it, or `expectedVersion` is old) reloads the alert and says so. The API decides; the UI only predicts. |
| Every page lazy-loaded | Each feature (Alerts, Weather tabs, Overview globe) is its own chunk, so the first page loads only what it shows. |

**Part 3 request path (record a movement):** `RecordMovementDialog → useRecordMovement → apiFetch →
POST /api/rooms/{id}/stock-movements → StockService (role + assignment check, lock, sum, insert) → 201` →
the hook refreshes rooms, stock, movements, products and alerts.

The backend endpoints are listed in the root README (*API overview*). The globe's Alerts layer sums the
`openCritical` / `openWarning` counts that `GET /api/rooms` returns per room.
