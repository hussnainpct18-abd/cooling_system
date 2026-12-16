# Storage Management with Weather Alerts — Specification

DI-322 Web Technologies, Project 2. Plain-language design document. Status as of 16 Dec 2026.

![Component diagram](diagrams/png/component-diagram.png)

## 1. Purpose and users
A company runs cold storage rooms in several cities. Outside heat and humidity put the stock in those
rooms at risk. The system collects weather for every city on a schedule, stores it safely, and (in the
planned rule engine) compares it with what each room needs, so staff are warned in time.

Planned users (roles): **Room Operator** (looks after rooms, acknowledges alerts), **Regional Manager**
(resolves alerts for a region), **Administrator** (manages master data and settings, triggers runs).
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

Planned in the brief but **not built**: storage rooms, room requirements, products, stock movements,
users with JWT roles, the rule engine, alerts and the alerts API, demo seed data.

## 3. Out of scope
We do **not**:
- read sensors inside the rooms. "Weather" means the outside weather of the city.
- control cooling machines. The system only warns.
- send e-mail, SMS or push messages. Other systems must ask the API (pull).
- build a web or mobile front end. Swagger is the only user interface.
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

Full picture of the tables, generated from the real database: [ERD](diagrams/erd.md).

![ERD](diagrams/png/erd.png)

## 6. Technology choices

| Choice | Why (one sentence) |
|---|---|
| **Open-Meteo** | Free for non-commercial use, needs no API key, gives current + hourly forecast in one call, and can return every time as UTC unix seconds. |
| **Polly v8 via `Microsoft.Extensions.Http.Resilience`** | Microsoft's supported way to add retry, circuit breaker and timeouts to a typed `HttpClient`, configured in one readable place. |
| **`BackgroundService` + `PeriodicTimer`** | Built into .NET (no Hangfire/Quartz, so nothing hidden to explain), and `PeriodicTimer` never starts a tick while the previous one is still running. |
| **MySQL `GET_LOCK`** | A lock that every process connected to the database can see (API + Worker, or two Workers), and MySQL frees it automatically if the process holding it dies. |
| **Layered projects (Api, Application, Domain, Infrastructure, Worker)** | Business rules do not depend on MySQL or HTTP, so they can be unit-tested with fakes and each layer can be explained on its own. See [application architecture](diagrams/application-architecture.md). |
| **Dapper + hand-written SQL** | Course requirement; we see and control every query. |
| **DbUp** | Plain numbered `.sql` files run exactly once, in order, and are kept in Git. |
| **ProblemDetails (RFC 7807) for every error** | One error shape for all clients, with `traceId` and `correlationId` so a reported error can be found in the logs. |
| **`ServiceResult` instead of exceptions for normal outcomes** | "Not found" or "duplicate" are expected answers, not crashes; exceptions are kept for real failures and mapped once in `GlobalExceptionHandler`. |
| **Provider interface (`IWeatherProvider`) + Fake provider** | The Application layer never sees Open-Meteo JSON, so the provider can be swapped with one config value; the Fake provider allows demos and tests with no internet. |

## 7. Alerting rules
> **TO WRITE (team).** Not built yet. Write the exact rules as *condition → severity*, for example
> "observation outside the room's range → Critical; forecast outside the range within the next N hours →
> Warning; data stale → ...". Say which reading (observation or forecast) each rule uses and how the alert
> stores `weather_reading_id`.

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
> **TO WRITE (team).** The rule engine is not built. Explain how repeated runs will avoid creating the
> same alert again (e.g. one open alert per room + rule, update a counter / "last seen" instead of a new row).

### 8.3 Forecast vs actual
What is built: `weather_readings` keeps both `Observation` and `Forecast` rows, and every forecast keeps
`valid_at_utc` (the hour it is for) and `fetched_at_utc` (when we downloaded it). So for any past hour we
can compare what was forecast (and how many hours ahead) with what was observed.

> **TO WRITE (team).** How the rule engine will use this: which source wins when forecast and observation
> disagree, and whether a Warning raised from a forecast is closed when the observation is fine.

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
> **TO WRITE (team).** Not built. The plan in the component diagram is **pull**: other systems poll the
> alerts API with `changedSinceUtc` instead of the system pushing messages. Explain why (no webhooks to
> secure or retry, consumers decide their own pace) and the cost (delay up to the polling interval).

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

Compared with the first commits and the brief. "TO CONFIRM" = the reason is not visible in the code or
commit messages: the team fills it in.

| Area | Planned | Built | Why it changed | Commit |
|---|---|---|---|---|
| Project and domain | Prototype `CoolingSystem.*` solution (`.slnx`) with one `CoolingUnit` entity | `StorageAlerts.*` solution (`.sln`) with Locations + weather, layered projects | TO CONFIRM | `ffe012f` → `66aab32` |
| Database | Prototype kept data in memory (`InMemoryCoolingUnitRepository`) | MySQL 8.4 (InnoDB) through Dapper, schema by DbUp | Dapper is required by the course; choice of MySQL: TO CONFIRM | `66aab32` |
| Target framework | .NET 8 (course brief) | .NET 10 (LTS) — already in the very first commit | The development machines only had the .NET 10 SDK/runtime; .NET 10 is the current LTS. No code changes were needed. | `ffe012f` |
| `Microsoft.Extensions.*` packages | 8.x | 10.0.15 | `Microsoft.Extensions.Http.Resilience` 10.x requires them; mixing versions caused package-downgrade errors. | `c8ce1de` |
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
| Room cooling capacity | In the brief | Not built (no rooms table) | TO CONFIRM | — |
| Rooms, requirements, products, stock, JWT roles, rule engine, alerts, demo seeder | In the brief and README feature table | Not built | TO CONFIRM | — |
| Alert delivery | Polling with `changedSinceUtc` (pull, not push) | Not built | TO CONFIRM | — |

## 11. Holes we found ourselves
Problems we found while reviewing our own work. Not fixed yet unless stated.

1. **A redundant index.** `ix_weather_lookup (location_id, reading_type, valid_at_utc)` is the left part of
   the unique key `uq_weather_reading`, which MySQL can use for the same lookups. It costs disk and insert
   time for nothing. Fix: a new migration that drops it (never edit `0005`).
2. **Runs can stay `Running` forever.** If a process is killed in the middle of a run, nobody closes its
   row. The lock is freed (MySQL drops it with the connection), but the history shows a run that never ends.
   Fix: on startup, mark old `Running` rows as `Failed`.
3. **Anyone can trigger a manual run.** There is no authentication yet, so `POST /api/weather/fetch-runs`
   could be called in a loop and use up the Open-Meteo quota. The lock prevents overlap, not repetition.
4. **The manual trigger keeps the HTTP request open** for the whole run (seconds normally, up to about a
   minute per city batch when Open-Meteo is slow).
5. **Each process has its own circuit breaker.** The API and the Worker do not share the "provider is down"
   knowledge, so both may try a broken provider.
6. **Skipped runs are rows too.** Many overlapping triggers create many `Skipped` rows. Harmless, but noise.
7. **Swagger is only on in Development.** Fine for the demo, but other teams cannot browse the docs on a server.
8. **Database errors used to return 500.** Fixed in this change: they now return 503 with `Retry-After`.

## 12. What we would do with another month
- Build the missing parts of the brief: rooms (with cooling capacity), requirements with history,
  products, stock movements, JWT roles, the rule engine with storm protection, and the alerts API with
  acknowledge/resolve and an audit trail.
- Fix the holes in section 11 (drop the redundant index, close abandoned runs, protect the trigger).
- A retention job for old forecast rows that no alert uses.
- Integration tests that start the real API against a throw-away MySQL (WebApplicationFactory + a test container).
- Dockerfiles for the API and the Worker, and a CI pipeline that builds and tests every pull request.

![Application architecture](diagrams/png/application-architecture.png)
