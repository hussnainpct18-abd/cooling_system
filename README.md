# Storage Management with Weather Alerts

**DI-322 Web Technologies — Project 2**

A company runs cold storage rooms in several cities. Each room must keep its stock within a
temperature and humidity range. This system tracks **locations**, **storage rooms**, **room
requirements**, **products** and **stock movements**. A scheduled job pulls weather observations
and forecasts for each location from the public [Open-Meteo](https://open-meteo.com/) API (no API
key needed). A rule engine compares the weather with each room's requirements and raises
**Warning** or **Critical** alerts. Alerts are exposed through a REST API so other systems can
consume them, and users can acknowledge and resolve them.

---

## 1. Features

| Feature | Status |
|---|---|
| Locations CRUD (create, list, get, update, soft delete) | ✅ Done |
| Database migrations on startup (DbUp, plain SQL) | ✅ Done |
| Swagger / OpenAPI documentation | ✅ Done |
| Health check (`/health`: MySQL + weather freshness, JSON) | ✅ Done |
| Global error handling (ProblemDetails, RFC 7807) | ✅ Done |
| Storage rooms | 🕒 Planned |
| Room requirements (temperature / humidity ranges) | 🕒 Planned |
| Products | 🕒 Planned |
| Stock movements (stock derived from movements, never edited directly) | 🕒 Planned |
| Weather ingestion from Open-Meteo (Worker service, Polly resilience, DB lock, run history) | ✅ Done |
| Weather API: readings, latest + freshness, fetch-run history, manual trigger | ✅ Done |
| Rule engine (weather vs. room requirements) | 🕒 Planned |
| Alerts API (list, acknowledge, resolve) | 🕒 Planned |
| JWT authentication with roles (Room Operator, Regional Manager, Administrator) | 🕒 Planned |

---

## 2. Tech stack and why each was chosen

| Technology | Why |
|---|---|
| **.NET 10 (LTS)** | Current long-term support release (supported until Nov 2028); fast, strongly typed. |
| **ASP.NET Core Web API (controllers)** | Controllers give a clear, conventional structure that is easy to document and test. |
| **MySQL 8.4 (LTS)** | Free, widely used relational database; LTS release gets fixes without breaking changes. |
| **InnoDB engine** | Supports foreign keys and transactions, which later tables (rooms, stock, alerts) need. |
| **Dapper** | Course requirement. A micro-ORM: we write the SQL ourselves (full control, easy to explain) and Dapper maps rows to C# objects. No Entity Framework. |
| **MySqlConnector** | Fully async, open-source MySQL driver with better performance and correctness than the older `MySql.Data`. |
| **DbUp (`dbup-mysql`)** | Runs plain numbered `.sql` scripts exactly once. Fits Dapper (we already write SQL) and keeps schema changes in Git. |
| **FluentValidation** | Keeps validation rules in the Application layer, in one readable class per request. |
| **Swashbuckle (Swagger)** | Generates interactive API docs from the controllers and XML comments. |
| **xUnit + NSubstitute** | Standard .NET test framework plus a simple mocking library to fake repositories. |
| **Docker Compose** | Everyone on the team gets the same MySQL version with one command. |
| **Open-Meteo** | Free weather API with no API key, current + hourly forecast, and UTC unix times on request. |
| **Microsoft.Extensions.Http.Resilience (Polly v8)** | Microsoft's supported way to add retry, circuit breaker and timeouts to an `HttpClient`. |
| **BackgroundService + PeriodicTimer** | Built into .NET, no extra scheduler library; ticks never overlap. |
| **MySQL `GET_LOCK`** | A lock every process can see (API + Worker), so two weather runs never overlap; freed automatically if a process dies. |

---

## 3. Architecture

The solution uses a **layered (clean) architecture**. Each layer has one job, and
**dependencies only point inward** (towards the Domain):

```
            ┌──────────────┐        ┌───────────────┐
            │     Api      │        │    Worker     │   (entry points)
            └──────┬───────┘        └───────┬───────┘
                   │  uses interfaces        │
            ┌──────▼─────────────────────────▼──────┐
            │             Application               │   services, DTOs, validators,
            │                                       │   interfaces (ILocationRepository)
            └──────────────────┬────────────────────┘
                               │
                        ┌──────▼──────┐
                        │   Domain    │   entities + enums, NO dependencies
                        └─────────────┘
            ┌───────────────────────────────────────┐
            │            Infrastructure             │   implements Application interfaces
            │   Dapper, MySQL, DbUp, health check   │   (depends on Application + Domain)
            └───────────────────────────────────────┘
```

| Project | Responsibility | References |
|---|---|---|
| `StorageAlerts.Domain` | Business entities (`Location`, `WeatherReading`, `WeatherFetchRun`, `WeatherFetchAttempt`) and enums. | nothing |
| `StorageAlerts.Application` | Use cases (`LocationService`, `WeatherIngestionService`, `WeatherQueryService`), DTOs, validators, **interfaces** (`ILocationRepository`, `IWeatherProvider`, `IDistributedLock`, ...), `WeatherOptions`. | Domain |
| `StorageAlerts.Infrastructure` | Dapper repositories, `DbConnectionFactory`, DbUp migrator, SQL scripts, Open-Meteo + Fake weather providers, Polly pipeline, MySQL lock, health checks. | Application, Domain |
| `StorageAlerts.Api` | Controllers, error handling, Swagger, `Program.cs`. | Application, Infrastructure (*only* for DI registration) |
| `StorageAlerts.Worker` | Scheduled weather fetch (`WeatherFetchWorker`). A second process next to the API. | Application, Infrastructure |
| `StorageAlerts.Tests` | Unit tests: services with faked repositories, Open-Meteo parser, the real Polly pipeline with a fake network. | Application, Domain, Infrastructure |

**Request flow (always):**
`Controller → Service (interface) → Repository (interface) → Dapper → MySQL`.
Controllers never touch repositories or SQL.

**Why this design?**
- *Dependency inversion:* the Application layer defines `ILocationRepository`; Infrastructure
  implements it. Business logic does not depend on MySQL, so it can be unit-tested with a fake.
- *Separation of concerns:* HTTP details live only in Api, SQL only in Infrastructure, rules only in Application.
- *Each layer registers itself:* `services.AddApplication()`, `services.AddInfrastructure(configuration)`
  and `services.AddApi()` (each in a `DependencyInjection.cs`) keep `Program.cs` short.
- *Service results instead of exceptions:* services return `ServiceResult` (Success / NotFound /
  Conflict / ValidationFailed); the controller maps that to 200/404/409/400.

### Folder tree

```
StorageWeatherAlerts/
├── src/
│   ├── StorageAlerts.Api/             Controllers, Program.cs, error handling, Swagger setup
│   ├── StorageAlerts.Application/     Services, DTOs, validators, interfaces
│   ├── StorageAlerts.Domain/          Entities (Location) and enums
│   ├── StorageAlerts.Infrastructure/  Dapper repositories, DbConnectionFactory, DbUp, Scripts/*.sql
│   └── StorageAlerts.Worker/          Scheduled weather fetch (BackgroundService)
├── tests/
│   └── StorageAlerts.Tests/           xUnit tests (Locations, Weather) + TestData/
├── docs/
│   ├── diagrams/                      Architecture / ER / sequence diagrams (added later)
│   └── specification.md               Design specification
├── docker-compose.yml                 MySQL 8.4 for local development
├── .env.example                       Template for the git-ignored .env file
├── Directory.Build.props              Settings shared by all projects (net10.0, nullable)
├── CONTRIBUTIONS.md
├── README.md
└── StorageWeatherAlerts.sln
```

Diagrams: see [`docs/diagrams/`](docs/diagrams/) (to be added).

---

## 4. Prerequisites

| Tool | Check the version |
|---|---|
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | `dotnet --list-sdks` (must list a `10.0.x` SDK) |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) (Windows/macOS) or Docker Engine (Linux) | `docker --version` and `docker compose version` |
| [Git](https://git-scm.com/) | `git --version` |

Optional, to browse the database: [MySQL Workbench](https://www.mysql.com/products/workbench/) or [DBeaver](https://dbeaver.io/).

> An older SDK (e.g. .NET 8) cannot build the app: all projects target `net10.0`.

---

## 5. Getting started on a clean machine

**1. Clone the repository**

```bash
git clone <your-repo-url> StorageWeatherAlerts
cd StorageWeatherAlerts
```

**2. Create your `.env` file and set passwords**

```bash
cp .env.example .env            # Windows PowerShell: Copy-Item .env.example .env
```

Open `.env` and replace `change_me_root_password` and `change_me_app_password` with your own passwords.

**3. Start MySQL**

```bash
docker compose up -d
```

**4. Wait until the database is healthy** (the first start takes 20–60 seconds)

```bash
docker compose ps
```

Repeat until the `STATUS` column shows `(healthy)`.

**5. Give the API the real connection string** — choose **one** option.
Use the same password you put in `MYSQL_PASSWORD` in `.env`.

*Option A — user secrets (recommended for development; stored outside the repo):*

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost;Port=3306;Database=storage_alerts;User ID=storage_user;Password=YOUR_APP_PASSWORD;SslMode=None;AllowPublicKeyRetrieval=True;DateTimeKind=Utc;" --project src/StorageAlerts.Api
```

*Option B — environment variable (good for CI, servers, containers).*
The double underscore `__` means "nested section" (`ConnectionStrings:Default`):

```bash
# Linux / macOS
export ConnectionStrings__Default="Server=localhost;Port=3306;Database=storage_alerts;User ID=storage_user;Password=YOUR_APP_PASSWORD;SslMode=None;AllowPublicKeyRetrieval=True;DateTimeKind=Utc;"
```

```powershell
# Windows PowerShell
$env:ConnectionStrings__Default="Server=localhost;Port=3306;Database=storage_alerts;User ID=storage_user;Password=YOUR_APP_PASSWORD;SslMode=None;AllowPublicKeyRetrieval=True;DateTimeKind=Utc;"
```

The environment variable only lives in that terminal window, so run the next steps in the same window.

> **`SslMode=None` is only acceptable for the local Docker database.** For any shared or hosted
> database use `SslMode=Required` (or stricter) and remove `AllowPublicKeyRetrieval=True`.

**6. Restore, build and run**

```bash
dotnet restore
dotnet build
dotnet run --project src/StorageAlerts.Api
```

On startup the API creates the tables and seeds four cities. You should see
`Database migrated successfully (5 script(s) applied).` and `Now listening on: http://localhost:5080`.

**7. Open Swagger:** <http://localhost:5080/swagger>

Try `GET /api/locations`: it returns Karachi, Lahore, Islamabad and Quetta.
Health check: <http://localhost:5080/health>

**8. Start the weather Worker in a SECOND terminal** (keep the API running in the first):

```bash
dotnet run --project src/StorageAlerts.Worker
```

The Worker uses the same user-secret as the API (both projects share one `UserSecretsId`). If you used
the environment-variable option, set `ConnectionStrings__Default` in this terminal too.
Within a few seconds you should see `Weather run 1: Karachi OK in ... ms, 60 readings stored.`
More in [Weather ingestion](#6-weather-ingestion).

---

## 6. Weather ingestion

### How it works (one run)
1. The **Worker** wakes up (on startup if `RunOnStartup`, then every `IntervalMinutes`) and calls
   `IWeatherIngestionService.RunAsync`.
2. The service takes the MySQL lock `weather_ingestion` (`GET_LOCK`). If another run holds it, the run
   is recorded as **Skipped** and nothing is fetched.
3. A `weather_fetch_runs` row is created with status **Running**.
4. All **active locations** are loaded and fetched in parallel (max `MaxParallelLocations` at once):
   **one call per location**, not per room.
5. Per location: the provider is called through the Polly pipeline (timeouts, retry, circuit breaker);
   the observation + forecast hours are saved in **one transaction**; a `weather_fetch_attempts` row
   records success/failure, HTTP status, duration and row count. One failing city never stops the others.
6. The run is closed as **Succeeded**, **PartialFailure** or **Failed**.

Readings are **append-only**: a newer forecast for the same hour is a new row, never an update, so a
future alert can point at the exact numbers that caused it. See [docs/diagrams/weather-ingestion-flow.md](docs/diagrams/weather-ingestion-flow.md).

### Running both processes

| Terminal 1 (API, owns the database schema) | Terminal 2 (Worker, fetches weather) |
|---|---|
| `dotnet run --project src/StorageAlerts.Api` | `dotnet run --project src/StorageAlerts.Worker` |

Start the API first the very first time, so the migrations create the weather tables. Stop either with `Ctrl+C`.

### Trigger a fetch manually (Swagger)
1. Open <http://localhost:5080/swagger>.
2. `POST /api/weather/fetch-runs` → **Try it out** → **Execute**. The run executes immediately
   (a few seconds); the response is **202** with the run summary (`status`, `readingsStored`, ...).
   If a run is already in progress you get **409** (and a `Skipped` run is recorded).
3. `GET /api/locations/1/weather/latest` shows the newest observation, the forecast, local times
   (`validAtLocal`) and the freshness verdict (`isStale`).
4. `GET /api/weather/fetch-runs/{id}` shows what happened for each location in that run.

### Offline demo: the Fake provider
Set `"Provider": "Fake"` in the `Weather` section of **both** `appsettings.json` files, or for one run:

```bash
# Linux / macOS
Weather__Provider=Fake dotnet run --project src/StorageAlerts.Worker
```
```powershell
# Windows PowerShell
$env:Weather__Provider="Fake"; dotnet run --project src/StorageAlerts.Worker
```

The Fake provider generates believable values (daily temperature cycle + noise) with `source = 'fake'`.
No Application code changes: only the registered `IWeatherProvider` differs.

---

## 7. Database

### How it is created
1. **Docker** creates the empty `storage_alerts` database and the `storage_user` account (from `.env`).
2. **DbUp** creates the tables when the **API** starts (the Worker never migrates) (`DatabaseMigrator`, called from `Program.cs`).
   It first waits for MySQL (up to 10 tries, 3 seconds apart), then runs any scripts that have not run yet.
   If a script fails, the API logs a clear error and **stops** (exit code 1) instead of running on a broken schema.

### Where the scripts live
`src/StorageAlerts.Infrastructure/Scripts/*.sql`. They are compiled into the Infrastructure DLL
as *embedded resources* and run in **name order**:

| Script | Purpose |
|---|---|
| `0001_create_locations.sql` | Creates the `locations` table |
| `0002_seed_locations.sql` | Inserts Karachi, Lahore, Islamabad, Quetta (`INSERT IGNORE`, safe to re-run) |
| `0003_create_weather_fetch_runs.sql` | One row per weather run (status, counters, error summary) |
| `0004_create_weather_fetch_attempts.sql` | One row per location per run (success, HTTP status, duration) |
| `0005_create_weather_readings.sql` | Append-only readings (observation + forecast), linked to their run |

### Adding a new migration
1. Create the next number, e.g. `Scripts/0006_create_storage_rooms.sql`.
2. Write plain MySQL. Use `ENGINE=InnoDB`, `utf8mb4`, and `UTC_TIMESTAMP(6)` for time defaults.
3. Run the API — DbUp applies only the new script.

> **Never edit a script after it has run** (on any machine). DbUp remembers scripts by name and
> will not run a changed script again. To change the schema, add a new script (e.g. `0004_alter_...sql`).

### The tracking table
DbUp records every applied script in the `schemaversions` table (`scriptname`, `applied`).
This is how it knows what is left to run.

### Reset the database (deletes ALL data)

```bash
docker compose down -v     # -v also deletes the data volume
docker compose up -d       # fresh, empty database; tables are recreated on next API start
```

### Connect to the database
Command line inside the container (asks for `MYSQL_PASSWORD`):

```bash
docker exec -it storage_alerts_db mysql -u storage_user -p storage_alerts
```

Useful queries: `SHOW TABLES;`, `SELECT * FROM locations;`, `SELECT * FROM schemaversions;`

**MySQL Workbench / DBeaver settings:**

| Setting | Value |
|---|---|
| Hostname | `127.0.0.1` |
| Port | `3306` (or your `MYSQL_HOST_PORT`) |
| Username | `storage_user` |
| Password | your `MYSQL_PASSWORD` |
| Default schema | `storage_alerts` |
| SSL | off / "If available" (local only). In DBeaver set driver property `allowPublicKeyRetrieval=true`. |

### Option B: without Docker (locally installed MySQL 8)
Run once as an admin user (e.g. `sudo mysql` or `mysql -u root -p`):

```sql
CREATE DATABASE storage_alerts CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER 'storage_user'@'localhost' IDENTIFIED BY 'YOUR_APP_PASSWORD';
GRANT ALL PRIVILEGES ON storage_alerts.* TO 'storage_user'@'localhost';
FLUSH PRIVILEGES;
```

Then continue from step 5 of *Getting started*. The app does not depend on the server's time
zone setting, because it always uses `UTC_TIMESTAMP()` in SQL and `DateTime.UtcNow` in C#.

---

## 8. Time handling (UTC rule)

The cold rooms are in different places, and weather data arrives with timestamps. Mixing local
times would make alerts wrong (e.g. comparing a forecast in one zone with a reading in another).
So the rule is simple:

- **Everything is stored in UTC.** MySQL `DATETIME` has no time zone, so we agree on one: UTC.
- **In C#** always use `DateTime.UtcNow`, never `DateTime.Now`.
- **In SQL** use `UTC_TIMESTAMP(6)` for defaults, never `NOW()`.
- **`DateTimeKind=Utc`** in the connection string makes values read back from MySQL marked as UTC,
  so the API returns them with a `Z` at the end (e.g. `2026-12-14T07:45:22.104138Z`).
  It also makes MySqlConnector *refuse* to save a local time by mistake.
- Every location stores its **IANA time zone** (e.g. `Asia/Karachi`). The app converts to local
  time **only for display**, never for storage or comparisons.

---

## 9. Running tests

```bash
dotnet test
```

The tests in `tests/StorageAlerts.Tests` need no database and no internet:

| Test class | What it proves |
|---|---|
| `LocationServiceTests` | Location validation, duplicates, not found (fake repository). |
| `OpenMeteoParserTests` | Saved sample JSON (`TestData/open-meteo-sample.json`): unix times → correct UTC, null hours skipped, past forecast hours dropped, impossible values rejected, decimal point in URLs on any culture. |
| `WeatherResilienceTests` | The **real** Polly pipeline with a fake network: 503, 503, 200 → succeeds after retries; 400 → exactly one call (no retry). |
| `WeatherIngestionServiceTests` | One city fails, two succeed → `PartialFailure` and the good cities are still saved; lock not acquired → `Skipped`, provider never called. |

---

## 10. API overview

| Method | URL | Success | Errors |
|---|---|---|---|
| GET | `/api/locations` | 200 — list of active locations | — |
| GET | `/api/locations/{id}` | 200 — one location | 404 |
| POST | `/api/locations` | 201 — created, with `Location` header | 400 validation, 409 duplicate name+country |
| PUT | `/api/locations/{id}` | 200 — updated location | 400, 404, 409 |
| DELETE | `/api/locations/{id}` | 204 — soft deleted (`is_active = false`) | 404 |
| GET | `/api/weather/readings?locationId=&type=&fromUtc=&toUtc=&page=1&pageSize=50` | 200 — paged readings, newest first | 400 (pageSize > 200, fromUtc > toUtc, bad type) |
| GET | `/api/locations/{id}/weather/latest` | 200 — latest observation, current forecast, freshness, local times | 404 |
| GET | `/api/weather/fetch-runs?page=&pageSize=` | 200 — run history, newest first | 400 |
| GET | `/api/weather/fetch-runs/{id}` | 200 — one run + per-location attempts | 404 |
| POST | `/api/weather/fetch-runs` | 202 — manual run executed, body = summary | 409 (a run is already in progress) |
| GET | `/health` | 200 `Healthy` or `Degraded` (JSON per check) | 503 `Unhealthy` (MySQL unreachable) |

All errors use the **ProblemDetails** format (RFC 7807) and include a `traceId`. Validation errors
list each field:

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "countryCode": ["Country code must be exactly 2 letters, e.g. 'PK'."] },
  "traceId": "00-..."
}
```

`/health` returns each check, e.g. `{"status":"Degraded","checks":[{"name":"mysql","status":"Healthy",...},
{"name":"weather-freshness","status":"Degraded","description":"No successful weather fetch in the last 360 minutes for: Quetta"}]}`.
**Degraded** means the API works but some city's weather is stale (unknown); HTTP is still 200.

Enum values are sent as names (`"status": "Succeeded"`, `"readingType": "Forecast"`). All times are UTC (`Z`);
`validAtLocal` is the same instant in the location's time zone, for display.

Full, live documentation (try requests in the browser): **<http://localhost:5080/swagger>**
(Development environment only).

---

## 11. Configuration reference

`src/StorageAlerts.Api/appsettings.json`:

| Setting | Meaning |
|---|---|
| `ConnectionStrings:Default` | MySQL connection string. The committed value has a **placeholder** password (`CHANGE_ME`); the real one comes from user-secrets or the `ConnectionStrings__Default` environment variable, which override this file. |
| ↳ `Server`, `Port`, `Database`, `User ID`, `Password` | Where MySQL is and how to log in. |
| ↳ `SslMode=None` | No TLS. Local Docker only. |
| ↳ `AllowPublicKeyRetrieval=True` | MySQL 8's default login method needs this when TLS is off. Local only. |
| ↳ `DateTimeKind=Utc` | Dates read from MySQL are marked UTC (see *Time handling*). |
| `Database:MigrationMaxAttempts` | How many times to try reaching MySQL on startup (default 10). |
| `Database:MigrationRetryDelaySeconds` | Seconds between those tries (default 3). |
| `Logging:LogLevel:*` | Minimum log level per category (`Information`, `Warning`, ...). |
| `AllowedHosts` | Host names the server answers to (`*` = any). |

**`Weather` section** (in `src/StorageAlerts.Api/appsettings.json` **and** `src/StorageAlerts.Worker/appsettings.json`;
each process reads its own file). Every value is checked at startup: a value outside its range stops
the process with a clear message, e.g. `The field IntervalMinutes must be between 5 and 1440`.

| Setting | Default | Allowed | Meaning |
|---|---|---|---|
| `Enabled` | `true` | | Worker only: `false` = the Worker starts but fetches nothing. |
| `Provider` | `OpenMeteo` | `OpenMeteo`, `Fake` | Where weather comes from. `Fake` works offline. |
| `BaseUrl` | `https://api.open-meteo.com/` | URL | Open-Meteo address. |
| `IntervalMinutes` | `60` | 5–1440 | Worker only: minutes between scheduled runs. |
| `RunOnStartup` | `true` | | Worker only: run once immediately when it starts. |
| `ForecastDays` | `3` | 1–7 | Days of hourly forecast to request. |
| `MaxParallelLocations` | `4` | 1–16 | Locations fetched at the same time (be gentle with the provider). |
| `TotalTimeoutSeconds` | `60` | 5–300 | Max time for one provider call **including** all retries. |
| `AttemptTimeoutSeconds` | `10` | 1–120 | Max time for **one** HTTP attempt (must be ≤ `TotalTimeoutSeconds`). |
| `RetryCount` | `3` | 0–10 | Extra attempts after a temporary failure (network, timeout, 5xx, 408, 429). |
| `RetryBaseDelaySeconds` | `2` | 0–60 | First retry delay; doubles each retry, plus random jitter. |
| `StaleAfterMinutes` | `360` | 10–10080 | Data older than this is **stale**: treated as unknown (`isStale`, `/health` Degraded). |

Circuit-breaker values are fixed in code (`WeatherHttpClientRegistration`): opens when ≥ 50 % of at
least 5 attempts in 60 s fail, then stays open for 120 s.

Override any value without editing files with an environment variable, e.g. `Weather__IntervalMinutes=15`.

`Logging:LogLevel:Polly` is `Error` because our own pipeline already logs every retry and circuit change
in plain words; Polly's built-in logs would add a stack trace per failed attempt.

`appsettings.Development.json` overrides values when `ASPNETCORE_ENVIRONMENT=Development`
(set automatically by `dotnet run` through `Properties/launchSettings.json`).

`.env` (Docker only): `MYSQL_ROOT_PASSWORD`, `MYSQL_DATABASE`, `MYSQL_USER`, `MYSQL_PASSWORD`, `MYSQL_HOST_PORT`.

---

## 12. Troubleshooting

| Problem | Cause and fix |
|---|---|
| `docker compose up` fails: **port 3306 is already allocated / address already in use** | A local MySQL is already running on 3306. Either stop it (`sudo systemctl stop mysql` on Linux, or stop the *MySQL80* service on Windows), **or** set `MYSQL_HOST_PORT=3307` in `.env`, run `docker compose up -d` again, and use `Port=3307` in your connection string. |
| `Cannot connect to the Docker daemon` / `docker: command not found` / `permission denied ... docker.sock` | Docker is not running: start Docker Desktop (or `sudo systemctl start docker`). On Linux, "permission denied" means your user is not in the `docker` group: `sudo usermod -aG docker $USER`, then log out and in. |
| `Unable to connect to any of the specified MySQL hosts` | The container is still starting, or the port is wrong. Run `docker compose ps` and wait for `(healthy)`. The API already retries 10 times; if it still fails, check `Server`/`Port` in the connection string. |
| `Access denied for user 'storage_user'` | Wrong password in the connection string, **or** `.env` was changed *after* the database was first created (MySQL only reads these variables on the very first start). Fix the connection string, or reset with `docker compose down -v` and `docker compose up -d`. |
| `Public Key Retrieval is not allowed` | Add `AllowPublicKeyRetrieval=True` to the connection string (needed with `SslMode=None`). |
| `Connection string 'ConnectionStrings:Default' is missing` | Set it via user-secrets or the environment variable (Getting started, step 5). |
| API stops with `Database migration failed in script '...'` | Read the MySQL error in the log and fix the script. MySQL cannot roll back `CREATE`/`ALTER TABLE`, so a half-run script may have left objects behind: drop them manually, or reset with `docker compose down -v`. Never edit a script that has already run successfully. |
| Worker logs `Could not reach Open-Meteo` / runs end `Failed` | No internet or Open-Meteo is down. Nothing crashes: each city's failure is recorded in `weather_fetch_attempts`, the Worker tries again at the next interval, and `/health` turns **Degraded** once data is older than `StaleAfterMinutes`. For a demo without internet use `Provider = Fake`. |
| `Open-Meteo circuit OPENED for 120 s` / attempts fail with `Circuit breaker is open` | Many recent calls failed, so calls are paused for 120 s to stop hammering a broken provider. It closes by itself after a successful trial call. A manual run during those 120 s fails fast; wait two minutes. |
| Runs with status **Skipped** / `POST /api/weather/fetch-runs` returns 409 | Another run (the Worker's or another manual one) held the lock at that moment. Expected; just try again when it has finished. |
| Worker logs `Weather tables are missing ... Start the API once` | The Worker started before the API had migrated the database. Start the API once; the Worker retries at its next interval (or restart it). |
| `Startup stopped, invalid configuration: ... Weather ...` | A `Weather` value is outside its allowed range (see the Weather table in *Configuration*). Fix it in `appsettings.json` or the environment variable. |
| `DateTime.Kind must not be Local when DateTimeKind setting is Utc` | Some code used `DateTime.Now`. Use `DateTime.UtcNow`. |
| `You must install or update .NET to run this application ... Microsoft.NETCore.App 10.0` or `NETSDK1045: The current .NET SDK does not support targeting .NET 10.0` | Install the .NET 10 SDK (see Prerequisites). |

---

## 13. Project documents

- [Specification](docs/specification.md)
- [Diagrams](docs/diagrams/) — [weather ingestion flow](docs/diagrams/weather-ingestion-flow.md)
- [Contributions](CONTRIBUTIONS.md)

---

## 14. Team

| Member | Roll No |
|---|---|
| _Name_ | _Roll number_ |
| _Name_ | _Roll number_ |
| _Name_ | _Roll number_ |
