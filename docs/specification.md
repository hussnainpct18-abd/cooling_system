# Storage Management with Weather Alerts — Specification

DI-322 Web Technologies, Project 2. Plain-language design document. Status as of 16 Dec 2026 (auth + frontend Part 1 added).

![Component diagram](diagrams/png/component-diagram.png)

## 1. Purpose and users
A company runs cold storage rooms in several cities. Outside heat and humidity put the stock in those
rooms at risk. The system collects weather for every city on a schedule, stores it safely, and (in the
planned rule engine) compares it with what each room needs, so staff are warned in time.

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

Planned in the brief but **not built**: storage rooms, room requirements, products, stock movements,
the rule engine, alerts and the alerts API, demo data for rooms/stock, the frontend's alert and room screens.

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

The `users` table (script `0006_create_users.sql`) is not linked to other tables yet, so it is not in the ERD picture.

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
| **JWT bearer tokens, HMAC-SHA256** | Stateless: the API checks the signature and role on every request without a session table; one secret key (`Jwt:SigningKey`, user-secrets) because only our own API issues and reads the tokens. |
| **React + Vite + TypeScript frontend** | See section 13 and [frontend/README.md](../frontend/README.md). |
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
| Room cooling capacity | In the brief | Not built (no rooms table) | TO CONFIRM | — |
| Rooms, requirements, products, stock, rule engine, alerts, demo data for them | In the brief and README feature table | Not built | TO CONFIRM | — |
| Alert delivery | Polling with `changedSinceUtc` (pull, not push) | Not built | TO CONFIRM | — |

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
- Build the missing parts of the brief: rooms (with cooling capacity), requirements with history,
  products, stock movements, the rule engine with storm protection, the alerts API with
  acknowledge/resolve and an audit trail, and the frontend screens for them (Part 2).
- Fix the holes in section 11 (drop the redundant index, close abandoned runs, rate-limit login and the
  trigger, refresh tokens).
- A retention job for old forecast rows that no alert uses.
- Integration tests that start the real API against a throw-away MySQL (WebApplicationFactory + a test container).
- Dockerfiles for the API and the Worker, and a CI pipeline that builds and tests every pull request.

![Application architecture](diagrams/png/application-architecture.png)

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
| No placeholder data | Alerts and Rooms screens say "needs backend" instead of showing invented rows, so a demo never shows numbers the system did not produce. |

**What Part 2 needs from the backend:** an `alerts` table and rule engine; `GET /api/alerts` with
`changedSinceUtc` and a `serverTimeUtc` in the response (for polling without missing changes); `GET /api/alerts/summary`
(counts per severity for the KPI chips and dock badge); `POST /api/alerts/{id}/acknowledge` and `/resolve`; rooms
endpoints (`GET /api/rooms?locationId=`, requirements with history).

