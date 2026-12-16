# Storage Management with Weather Alerts

**DI-322 Web Technologies — Project 2**

A company runs cold storage rooms in several cities, and outside heat and humidity put the stock
at risk. This system keeps the list of **locations** (cities) and, on a schedule, pulls the current
weather and the hourly forecast for every city from the free [Open-Meteo](https://open-meteo.com/) API
(no API key). Every reading is stored safely (never overwritten), every fetch run is recorded, and a
REST API shows the data, its freshness and the run history. Users sign in (JWT, three roles), and a web
frontend (**ColdWatch**) shows every city on a 3D globe. The rule engine that will turn weather into
**Warning/Critical alerts** for each room is designed but **not built yet** (see the feature table).

**What it does**
- Manages locations (cities with coordinates and time zone) through a REST API.
- Fetches weather for every active city on a schedule (a separate Worker process), survives provider
  outages (retry, circuit breaker, timeouts) and never runs two fetches at the same time.
- Stores observations and forecasts append-only, with a record of every run and every city attempt.
- Shows the latest weather per city with a "stale / fresh" verdict, and reports stale data on `/health`.
- Returns every error in one format (ProblemDetails) with a correlation id you can find in the logs.
- Login with JWT and three roles; only Administrators may change locations or trigger a fetch.
- A React frontend: login, and an Overview globe with each city's day high/low, freshness, a 48 h chart
  and the last fetch run.

---

## 1. Features

| Feature | Status |
|---|---|
| Locations CRUD (create, list, get, update, soft delete) | ✅ Done |
| Database migrations on startup (DbUp, plain SQL) | ✅ Done |
| Weather ingestion from Open-Meteo (Worker service, Polly resilience, DB lock, run history) | ✅ Done |
| Weather API: readings, latest + freshness, fetch-run history, manual trigger | ✅ Done |
| Health check (`/health`: MySQL + weather freshness, JSON) | ✅ Done |
| Error handling: ProblemDetails for every error, correlation id, request logging, 400/404/409/422/503/500 mapping | ✅ Done |
| Swagger / OpenAPI documentation (with **Authorize** button, required/nullable fields exact) | ✅ Done |
| JWT authentication with roles (Room Operator, Regional Manager, Administrator); Administrator-only location writes and manual fetch | ✅ Done |
| Demo users seeder (development only) | ✅ Done (users only; rooms/products/stock need their tables) |
| CORS for the frontend (configurable origins) | ✅ Done |
| Frontend Part 1: login, app shell, Overview globe (temperature / humidity / freshness layers, day strip, city panel with 48 h chart, list view, 2D fallback), fetch-run strip + admin "Fetch weather now" | ✅ Done |
| Frontend: Alerts, Rooms screens and the globe's Alerts layer | ❌ Not built — need the alerts/rooms backend |
| Frontend: Weather history and Admin screens | ⏳ Part 2 (the API endpoints exist) |
| Diagrams (component, ERD from the real database, application architecture, weather flow) | ✅ Done |
| Storage rooms (incl. cooling capacity) | ❌ Not built |
| Room requirements with history (temperature / humidity ranges) | ❌ Not built |
| Products | ❌ Not built |
| Stock movements (stock derived from movements) | ❌ Not built |
| Rule engine (weather vs. room requirements) and alerts API (list, acknowledge, resolve, simulate) | ❌ Not built |
| Demo data for rooms, products, stock | ❌ Not built — needs the tables above |
| Retention job for old forecast rows | 🔮 Future |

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
| **JWT bearer tokens (`Microsoft.AspNetCore.Authentication.JwtBearer`)** | Stateless login that the API checks on every request; roles travel inside the token as a `role` claim. |
| **ASP.NET Core Identity `PasswordHasher`** | Proven PBKDF2 password hashing with a random salt per user, without pulling in the full Identity database schema. |
| **React + Vite frontend** | See [frontend/README.md](frontend/README.md) for each frontend tool and why it was chosen. |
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
| `StorageAlerts.Domain` | Business entities (`Location`, `WeatherReading`, `WeatherFetchRun`, `WeatherFetchAttempt`, `User`) and enums (incl. `UserRole`). | nothing |
| `StorageAlerts.Application` | Use cases (`LocationService`, `WeatherIngestionService`, `WeatherQueryService`, `AuthService`), DTOs, validators, **interfaces** (`ILocationRepository`, `IWeatherProvider`, `IDistributedLock`, `IUserRepository`, `IPasswordHasher`, `IAccessTokenIssuer`, ...), `WeatherOptions`. | Domain |
| `StorageAlerts.Infrastructure` | Dapper repositories, `DbConnectionFactory`, DbUp migrator, SQL scripts, Open-Meteo + Fake weather providers, Polly pipeline, MySQL lock, health checks, JWT token issuer, password hasher, demo-user seeder. | Application, Domain |
| `StorageAlerts.Api` | Controllers, error handling, Swagger, JWT validation + roles + CORS (`Auth/AuthSetup.cs`), `Program.cs`. | Application, Infrastructure (*only* for DI registration) |
| `StorageAlerts.Worker` | Scheduled weather fetch (`WeatherFetchWorker`). A second process next to the API. | Application, Infrastructure |
| `StorageAlerts.Tests` | Unit tests: services with faked repositories, Open-Meteo parser, the real Polly pipeline with a fake network, auth. | Application, Domain, Infrastructure |
| `frontend/` | React web app (not a .NET project). Talks to the Api over HTTP only. | — |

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
│   ├── StorageAlerts.Api/             Controllers, Program.cs, ErrorHandling/, Middleware/, Health/, Swagger setup
│   ├── StorageAlerts.Application/     Services, DTOs, validators, interfaces
│   ├── StorageAlerts.Domain/          Entities (Location, WeatherReading, ...) and enums
│   ├── StorageAlerts.Infrastructure/  Dapper repositories, DbConnectionFactory, DbUp, Scripts/*.sql
│   └── StorageAlerts.Worker/          Scheduled weather fetch (BackgroundService)
├── frontend/                          React + Vite web app (ColdWatch), own README
├── tests/
│   └── StorageAlerts.Tests/           xUnit tests (Locations, Weather, ErrorHandling, Auth) + TestData/
├── docs/
│   ├── diagrams/                      .drawio + Mermaid .md diagrams, png/ exports
│   └── specification.md               Design specification
├── docker-compose.yml                 MySQL 8.4 for local development
├── .env.example                       Template for the git-ignored .env file
├── Directory.Build.props              Settings shared by all projects (net10.0, nullable)
├── CONTRIBUTIONS.md
├── README.md
└── StorageWeatherAlerts.sln
```

### Diagrams

| Diagram | Picture | Editable (draw.io) | Text (Mermaid) |
|---|---|---|---|
| Component diagram | [PNG](docs/diagrams/png/component-diagram.png) | [component-diagram.drawio](docs/diagrams/component-diagram.drawio) | [component-diagram.md](docs/diagrams/component-diagram.md) |
| ERD (generated from the real database) | [PNG](docs/diagrams/png/erd.png) | [erd.drawio](docs/diagrams/erd.drawio) | [erd.md](docs/diagrams/erd.md) |
| Application architecture (layers + classes) | [PNG](docs/diagrams/png/application-architecture.png) | [application-architecture.drawio](docs/diagrams/application-architecture.drawio) | [application-architecture.md](docs/diagrams/application-architecture.md) |
| Weather ingestion flow (sequence) | [PNG](docs/diagrams/png/weather-ingestion-flow.png) | — | [weather-ingestion-flow.md](docs/diagrams/weather-ingestion-flow.md) |

![Component diagram](docs/diagrams/png/component-diagram.png)

![Application architecture](docs/diagrams/png/application-architecture.png)

The PNGs in `docs/diagrams/png/` are rendered from the Mermaid versions. To export the draw.io versions
instead (same file names, they replace the PNGs): open the `.drawio` file in [draw.io / diagrams.net](https://app.diagrams.net/)
or draw.io Desktop and use **File → Export as → PNG**, or with draw.io Desktop's command line:

```bash
drawio -x -f png -o docs/diagrams/png docs/diagrams/*.drawio
```

---

## 4. Prerequisites

| Tool | Check the version |
|---|---|
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | `dotnet --list-sdks` (must list a `10.0.x` SDK) |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) (Windows/macOS) or Docker Engine (Linux) | `docker --version` and `docker compose version` |
| [Git](https://git-scm.com/) | `git --version` |
| [Node.js](https://nodejs.org/) **20.19+ or 22.12+** (frontend only) | `node -v` |

Optional, to browse the database: [MySQL Workbench](https://www.mysql.com/products/workbench/) or [DBeaver](https://dbeaver.io/).

> An older SDK (e.g. .NET 8) cannot build the app: all projects target `net10.0` (the course brief
> says .NET 8; see *Design changes* in the specification for why .NET 10 is used).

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

**5b. Give the API a JWT signing key** (required: the API refuses to start without one).
It signs the login tokens, so it is a secret: at least 32 characters, random, never committed.

```bash
# Linux / macOS
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)" --project src/StorageAlerts.Api
```

```powershell
# Windows PowerShell
$bytes = New-Object byte[] 48; [System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($bytes)) --project src/StorageAlerts.Api
```

(Environment-variable alternative: `Jwt__SigningKey=...`.) Changing the key later signs everyone out.

> **`SslMode=None` is only acceptable for the local Docker database.** For any shared or hosted
> database use `SslMode=Required` (or stricter) and remove `AllowPublicKeyRetrieval=True`.

**6. Restore, build and run**

```bash
dotnet restore
dotnet build
dotnet run --project src/StorageAlerts.Api
```

On startup the API creates the tables, seeds four cities and (in Development only) the demo users. You should see
`Database migrated successfully (6 script(s) applied).`, `Demo data: 4 user(s) created` and
`Now listening on: http://localhost:5080`.

**7. Open Swagger:** <http://localhost:5080/swagger>

Every endpoint except login and `/health` needs a token. In Swagger: run `POST /api/auth/login` with
`{"username": "admin", "password": "<demo password>"}` (see *Demo accounts*), copy `accessToken`, click
**Authorize** and paste it. Then try `GET /api/locations`: it returns Karachi, Lahore, Islamabad and Quetta.
Health check: <http://localhost:5080/health>

**8. Start the weather Worker in a SECOND terminal** (keep the API running in the first):

```bash
dotnet run --project src/StorageAlerts.Worker
```

The Worker uses the same user-secret as the API (both projects share one `UserSecretsId`). If you used
the environment-variable option, set `ConnectionStrings__Default` in this terminal too.
Within a few seconds you should see lines like `Weather run 1: Karachi OK in 750 ms, 59 readings stored.`
(the number of readings is 1 observation + the forecast hours left in the next `ForecastDays` days, so it changes during the day).
More in [Weather ingestion](#6-weather-ingestion).

**9. Start the frontend in a THIRD terminal:**

```bash
cd frontend
npm ci
npm run dev
```

Open <http://localhost:5173> and sign in with a demo account. The dev server forwards `/api` to the API on
port 5080. Details: [frontend/README.md](frontend/README.md).

**Summary: three terminals**

| Terminal | Command | Address |
|---|---|---|
| 1 | `dotnet run --project src/StorageAlerts.Api` | <http://localhost:5080/swagger> |
| 2 | `dotnet run --project src/StorageAlerts.Worker` | (no web address; writes weather) |
| 3 | `cd frontend && npm run dev` | <http://localhost:5173> |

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
3. **Demo data:** the four cities come from script `0002_seed_locations.sql`. A C# demo seeder (users,
   rooms, products, stock) is **not built**, because those tables do not exist yet.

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

## 9. Error handling and logging

**One error shape.** Every error, from every source, is a ProblemDetails (RFC 7807) JSON body with
`status`, `title`, `detail`, a `traceId` and a `correlationId`:

```json
{ "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5", "title": "Not found", "status": 404,
  "detail": "Location with id 999 was not found.",
  "traceId": "00-4bf9...-01", "correlationId": "demo-123" }
```

| Situation | HTTP | Where it is decided |
|---|---|---|
| Validation failed (FluentValidation), bad JSON, wrong type (`?type=Bogus`) | 400 + `errors` per field (camelCase) | Service result / `ProblemDetailsSetup.InvalidModelState` / `GlobalExceptionHandler` |
| Not found | 404 | Service result, or `NotFoundException` |
| Duplicate / conflict, weather run already running | 409 | Service result, or `ConflictException` / `DuplicateEntityException` |
| Business rule broken | 422 | `BusinessRuleException` (ready for stock/alert rules) |
| MySQL unreachable or timed out | 503 + `Retry-After: 30` | `GlobalExceptionHandler` + `DatabaseErrors.IsUnavailable` |
| Client closed the request | nothing sent, logged at Information | `GlobalExceptionHandler` |
| Anything else | 500, generic message | `GlobalExceptionHandler` |
| Unknown URL | 404 ProblemDetails | `UseStatusCodePages` |
| No / invalid / expired token | 401 ProblemDetails + `WWW-Authenticate: Bearer` ("Your session has expired…" when expired) | `AuthSetup` (JwtBearer `OnChallenge`) |
| Wrong username or password | 401 "Invalid username or password." (same text for unknown user, so names cannot be guessed) | `AuthService` |
| Signed in but wrong role | 403 ProblemDetails "Your role does not allow this action." | `AuthSetup` (`OnForbidden`) |

Normal outcomes (not found, duplicate, invalid input) are **not** exceptions: services return a
`ServiceResult` and the controller maps it. The exception types are the safety net.
The full exception text (`exception` field) is added **only in Development**; in Production the client
never sees stack traces, SQL or file paths.

**Correlation id.** Send `X-Correlation-Id: my-id` (letters, digits, `-_.:`, max 64) or let the API create one.
It comes back in the `X-Correlation-Id` response header and in every error body, and every log line of
that request carries it. **Request log:** one line per request with method, path, status, duration,
correlation id and user (the token's `sub` user id, or `anonymous`). The query string, headers and body are never
logged, so passwords and tokens cannot end up in logs.

```
info: StorageAlerts.Api.Middleware.RequestLoggingMiddleware[0]
      HTTP GET /api/locations responded 200 in 65 ms (correlationId demo-123, user anonymous)
```

**Worker.** One failing city never stops a run; one failing run never stops the loop (it is logged with
its run id and the Worker waits for the next tick); `Ctrl+C` finishes cleanly and closes an interrupted
run as `Failed`.

---

## 10. Running tests

```bash
dotnet test
```

The tests in `tests/StorageAlerts.Tests` need no database and no internet (35 tests):

| Test class | What it proves |
|---|---|
| `LocationServiceTests` | Location validation, duplicates, not found (fake repository). |
| `OpenMeteoParserTests` | Saved sample JSON (`TestData/open-meteo-sample.json`): unix times → correct UTC, null hours skipped, past forecast hours dropped, impossible values rejected, decimal point in URLs on any culture. |
| `WeatherResilienceTests` | The **real** Polly pipeline with a fake network: 503, 503, 200 → succeeds after retries; 400 → exactly one call (no retry). |
| `WeatherIngestionServiceTests` | One city fails, two succeed → `PartialFailure` and the good cities are still saved; lock not acquired → `Skipped`, provider never called. |
| `GlobalExceptionHandlerTests` | One test per mapping: validation 400, not found 404, duplicate 409, business rule 422, timeout 503 + `Retry-After`, client cancel (no body), unknown 500 (no internals in Production, stack trace only in Development, `correlationId` present). |
| `AuthTests` | Password hashing is salted and verifies; login returns a token with the `role` claim and ~60 min expiry; unknown user, inactive user and wrong password all give the same 401 message; empty fields → validation; demo seeder is idempotent and does nothing when disabled. |
| `CorrelationIdAndDatabaseErrorTests` | Correlation id reused / created / unsafe value replaced; a real "cannot connect" `MySqlException` counts as unavailable (503). |

Frontend tests (36, Vitest): `cd frontend && npm test` — see [frontend/README.md](frontend/README.md#8-tests).

---

## 11. API overview

Send the token from login as `Authorization: Bearer <token>`. **Any signed-in user** = any of the three roles.
Without a valid token every protected endpoint answers **401**; with the wrong role, **403**.

| Method | URL | Who | Success | Errors |
|---|---|---|---|---|
| POST | `/api/auth/login` | anyone | 200 — `accessToken`, `expiresAtUtc`, `user` | 400 empty fields, 401 wrong username/password |
| GET | `/api/auth/me` | any signed-in user | 200 — id, username, displayName, role | 401 |
| GET | `/api/locations` | any signed-in user | 200 — list of active locations | 401 |
| GET | `/api/locations/{id}` | any signed-in user | 200 — one location | 401, 404 |
| POST | `/api/locations` | **Administrator** | 201 — created, with `Location` header | 400 validation, 401, 403, 409 duplicate name+country |
| PUT | `/api/locations/{id}` | **Administrator** | 200 — updated location | 400, 401, 403, 404, 409 |
| DELETE | `/api/locations/{id}` | **Administrator** | 204 — soft deleted (`is_active = false`) | 401, 403, 404 |
| GET | `/api/weather/readings?locationId=&type=&fromUtc=&toUtc=&page=1&pageSize=50` | any signed-in user | 200 — paged readings, newest first | 400 (pageSize > 200, fromUtc > toUtc, bad type), 401 |
| GET | `/api/locations/{id}/weather/latest` | any signed-in user | 200 — latest observation, current forecast, freshness, local times | 401, 404 |
| GET | `/api/weather/fetch-runs?page=&pageSize=` | any signed-in user | 200 — run history, newest first | 400, 401 |
| GET | `/api/weather/fetch-runs/{id}` | any signed-in user | 200 — one run + per-location attempts | 401, 404 |
| POST | `/api/weather/fetch-runs` | **Administrator** | 202 — manual run executed, body = summary | 401, 403, 409 (a run is already in progress) |
| GET | `/health` | anyone | 200 `Healthy` or `Degraded` (JSON per check) | 503 `Unhealthy` (MySQL unreachable) |

All errors use the **ProblemDetails** format (RFC 7807) and include `traceId` and `correlationId`
(see *Error handling*). Any endpoint can also answer **503** (database down) or **500**. Validation errors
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

## 12. Configuration reference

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
| `Jwt:Issuer` / `Jwt:Audience` | Written into every token and checked on every request (`StorageAlerts.Api` / `StorageAlerts.Clients`). |
| `Jwt:SigningKey` | **Secret**, min. 32 characters. Empty in the committed file; set it with user-secrets or `Jwt__SigningKey` (Getting started, step 5b). The API will not start without it. |
| `Jwt:ExpiryMinutes` | Token lifetime, 5–1440 (default 60). There is no refresh token: after this, sign in again. |
| `Cors:AllowedOrigins` | Browser origins allowed to call the API directly (default `http://localhost:5173`). Not needed with the Vite proxy; needed when the frontend is served from another address. |
| `Seed:DemoData` | `true` = create the demo users on startup if missing. `false` in `appsettings.json`, `true` in `appsettings.Development.json`. Never runs in the Production environment. |
| `Seed:DemoPassword` | Password given to the demo users (min. 8 characters). Only set in `appsettings.Development.json`. |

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

There is **no `Alerts` section**: alerts are not built, so the app reads no such settings.
The Worker has no `Jwt` section: it does not sign in to anything.

Error handling has no settings: the `Retry-After` value for 503 is the constant
`GlobalExceptionHandler.RetryAfterSeconds` (30 s), and stack traces are shown only when the environment is `Development`.

---

## 13. Demo accounts (development only)

Created on startup by `DemoDataSeeder` **only** when `Seed:DemoData` is `true` (it is, in
`appsettings.Development.json`) and the environment is not Production. Existing users are never changed.

| Username | Role | Can |
|---|---|---|
| `admin` | Administrator | everything, incl. location changes and "Fetch weather now" |
| `manager` | Regional manager | read everything |
| `operator1` | Room operator | read everything |
| `operator2` | Room operator | read everything |

Password for all four: **`ColdWatch-Demo-2026`** (from `Seed:DemoPassword` in `appsettings.Development.json`).
This is a **development-only** password, committed on purpose so the team and the examiner can sign in.
It is never used in Production: there, `Seed:DemoData` is `false` and the seeder does not run.

---

## 14. Demo walkthrough (about 5 minutes, what works today)

Start MySQL, the API (terminal 1), the Worker (terminal 2) and the frontend (terminal 3) as in *Getting started*.

0. **Frontend** — open <http://localhost:5173>. Sign in as `operator1` with a wrong password: "Invalid username or
   password." with a reference id. Sign in correctly: the Overview globe shows the four cities with today's high/low,
   coloured by temperature. Switch Layers to Humidity and Data freshness, pick another day, click Karachi for the
   48 h chart. There is no Admin item and no "Fetch weather now". Sign out and sign in as `admin`: Admin appears;
   "Fetch weather now" → confirm → toast "Weather fetched: 4 of 4 locations".
1. **Swagger login** — open <http://localhost:5080/swagger>, `POST /api/auth/login` as `operator1`, **Authorize** with
   the token. `POST /api/weather/fetch-runs` → **403**. Log in as `admin` and authorize again for the next steps.
2. **Locations** — `GET /api/locations`: Karachi, Lahore, Islamabad, Quetta. `POST /api/locations` with
   `"countryCode": "P"` → **400** with field errors; post Karachi again → **409**.
3. **The scheduled run** — in the Worker terminal: `Weather run N (Scheduled) started`, one line per city
   with duration and readings stored, then `finished: Succeeded`.
4. **Latest weather** — `GET /api/locations/1/weather/latest`: observation, forecast, `validAtLocal`
   (+05:00) next to UTC, and `freshness.isStale = false`.
5. **Manual run + overlap** — click **Execute** on `POST /api/weather/fetch-runs` twice quickly (or two
   browser tabs): one **202**, the other **409** (recorded as a `Skipped` run).
6. **Audit trail** — `GET /api/weather/fetch-runs` then `GET /api/weather/fetch-runs/{id}`: each city's
   attempt, duration and row count. `GET /api/weather/readings?locationId=1&type=Forecast`: older forecasts
   for the same hour are still there (append-only).
7. **Provider down** — stop the Worker, restart it with a broken URL:
   `Weather__BaseUrl=http://127.0.0.1:9/ Weather__RetryBaseDelaySeconds=0 dotnet run --project src/StorageAlerts.Worker`
   (PowerShell: `$env:Weather__BaseUrl="http://127.0.0.1:9/"; $env:Weather__RetryBaseDelaySeconds="0"; dotnet run --project src/StorageAlerts.Worker`).
   Retries are logged, the circuit **opens**, every city is recorded as failed, nothing crashes.
8. **Health** — <http://localhost:5080/health>: `mysql` Healthy, `weather-freshness` Healthy (or Degraded
   with the city names once data is older than `StaleAfterMinutes`).
9. **Errors and correlation id** — call `GET /api/locations/999` with header `X-Correlation-Id: demo-1`
   (e.g. `curl -i -H "Authorization: Bearer $TOKEN" -H "X-Correlation-Id: demo-1" http://localhost:5080/api/locations/999`): 404
   ProblemDetails with `"correlationId": "demo-1"`, and the same id in the API's request log line.
10. **Bad config** — `Weather__IntervalMinutes=0 dotnet run --project src/StorageAlerts.Worker` stops at
   once with `The field IntervalMinutes must be between 5 and 1440`.

Not possible yet (not built): rooms and stock, heatwave simulation, alerts, acknowledge/resolve.

---

## 15. Troubleshooting

| Problem | Cause and fix |
|---|---|
| `docker compose up` fails: **port 3306 is already allocated / address already in use** | A local MySQL is already running on 3306. Either stop it (`sudo systemctl stop mysql` on Linux, or stop the *MySQL80* service on Windows), **or** set `MYSQL_HOST_PORT=3307` in `.env`, run `docker compose up -d` again, and use `Port=3307` in your connection string. |
| API does not start: **address already in use** on port 5080 | Another program (or an older API) uses 5080. Stop it, or start on another port: `dotnet run --project src/StorageAlerts.Api --urls http://localhost:5090`. |
| `Cannot connect to the Docker daemon` / `docker: command not found` / `permission denied ... docker.sock` | Docker is not running: start Docker Desktop (or `sudo systemctl start docker`). On Linux, "permission denied" means your user is not in the `docker` group: `sudo usermod -aG docker $USER`, then log out and in. |
| `Unable to connect to any of the specified MySQL hosts` (or an API call returns **503** with `Retry-After`) | The container is still starting, or stopped, or the port is wrong. Run `docker compose ps` and wait for `(healthy)`. The API already retries 10 times; if it still fails, check `Server`/`Port` in the connection string. |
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
| API stops with `Jwt:SigningKey ... at least 32 characters` / `The SigningKey field is required` | The JWT key is not set. Run step 5b of *Getting started*. |
| Every request returns **401** although you logged in | Token expired (60 min) or the signing key changed. Log in again (in Swagger: **Authorize** with the new token). |
| **403** on POST/PUT/DELETE locations or `POST /api/weather/fetch-runs` | Only `Administrator` may do that. Log in as `admin`. |
| Login: `Invalid username or password` with the demo accounts | The demo users are created only in Development with `Seed:DemoData=true`. Check the API log for `Demo data: ...`. The password is in *Demo accounts*. |
| Frontend problems (blank globe, CORS, port 5173 busy) | See [frontend/README.md](frontend/README.md#11-troubleshooting). |
| `You must install or update .NET to run this application ... Microsoft.NETCore.App 10.0` or `NETSDK1045: The current .NET SDK does not support targeting .NET 10.0` | Install the .NET 10 SDK (see Prerequisites). |

---

## 16. Project documents

- [Specification](docs/specification.md)
- [Diagrams](docs/diagrams/) — [component](docs/diagrams/component-diagram.md), [ERD](docs/diagrams/erd.md),
  [application architecture](docs/diagrams/application-architecture.md), [weather ingestion flow](docs/diagrams/weather-ingestion-flow.md)
  (each also as `.drawio` and in `png/`)
- [Frontend README](frontend/README.md)
- [Contribution statement](CONTRIBUTIONS.md)

---

## 17. Team

| Member | Roll No |
|---|---|
| _Name_ | _Roll number_ |
| _Name_ | _Roll number_ |
| _Name_ | _Roll number_ |
