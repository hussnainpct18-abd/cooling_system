# Storage Management with Weather Alerts

**DI-322 Web Technologies — Project 2**

A company runs cold storage rooms in several cities, and outside heat and humidity put the stock
at risk. This system keeps the list of **locations** (cities) and, on a schedule, pulls the current
weather and the hourly forecast for every city from the free [Open-Meteo](https://open-meteo.com/) API
(no API key). Every reading is stored safely (never overwritten), every fetch run is recorded, and a
REST API shows the data, its freshness and the run history. Users sign in (JWT, three roles), and a web
frontend (**ColdWatch**) shows every city on a 3D globe. Each cold room has a **requirement** (temperature and
humidity range, kept as history), holds **products** whose stock is **derived from movements**, and a rule engine
turns weather into **Warning/Critical alerts** per room, using limits that an Administrator can edit.

**What it does**
- Manages locations (cities with coordinates and time zone) through a REST API.
- Fetches weather for every active city on a schedule (a separate Worker process), survives provider
  outages (retry, circuit breaker, timeouts) and never runs two fetches at the same time.
- Stores observations and forecasts append-only, with a record of every run and every city attempt.
- Shows the latest weather per city with a "stale / fresh" verdict, and reports stale data on `/health`.
- Returns every error in one format (ProblemDetails) with a correlation id you can find in the logs.
- Login with JWT and three roles; only Administrators may change locations or trigger a fetch.
- Rooms with a requirement history, products, stock IN/OUT movements (stock can never go below zero), and
  an "effective range": the room requirement made stricter by the products in stock.
- A rule engine: outside limits per room (heat = effective max + cooling capacity, cold = effective min −
  heating capacity, humidity = effective max + dehumidify capacity), product conflicts, stale data,
  auto-resolve. Rule margins and lookahead live in the `alert_rules` table; past alerts keep their snapshot.
- A React frontend: Overview globe, Alerts center, Weather pages, Rooms (stock, movements, requirements),
  Master data (locations, rooms, products) and Admin (alert rules, users).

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
| Demo users + demo rooms seeder (development only) | ✅ Done (products/stock need their tables) |
| CORS for the frontend (configurable origins) | ✅ Done |
| Frontend Part 1: login, app shell, Overview globe (temperature / humidity / freshness layers, day strip, city panel with 48 h chart, list view, 2D fallback), fetch-run strip + admin "Fetch weather now" | ✅ Done |
| Frontend Part 2: Alerts center (filters in the URL, 60 s polling with merge, Critical toasts, dock badge), alert detail with "why it fired", timeline and print view, acknowledge / resolve with optimistic update and 409 handling | ✅ Done |
| Frontend Part 2: Weather pages (cities with 48 h chart + heat limit, readings explorer, fetch runs + detail, evaluations, demo simulator) | ✅ Done |
| Frontend Part 3: Rooms list + room detail (effective range, outside limits with formulas, 48 h risk, stock with "as of", movement history, record IN/OUT, requirement history + add requirement, change status) | ✅ Done |
| Frontend Part 3: Master data (locations with time zone + map preview, rooms with heat-limit preview, products with the rooms that hold them), Admin (alert rules, users), globe Alerts layer | ✅ Done |
| Frontend Part 3: error boundaries, 403 / 404 / API-unreachable pages, axe checks, Playwright smoke tests and screenshots | ✅ Done |
| Diagrams (component, ERD from the real database, application architecture, weather flow) | ✅ Done |
| Storage rooms: CRUD, status (Active / Maintenance / Offline), cooling / heating / dehumidify capacity | ✅ Done |
| Room requirements with history (a change is a new row; future rows are "Upcoming") | ✅ Done |
| Products (with their own temperature / humidity needs) | ✅ Done |
| Stock movements (stock derived from movements, "as of" any time, OUT never below zero) | ✅ Done |
| Operator ↔ room assignments (operators see and change only their rooms) | ✅ Done |
| Rule engine (heat, cold, humidity, stale data, product `RequirementConflict`), storm protection, auto-resolve | ✅ Done |
| Alert rules editable by an Administrator (`alert_rules` table); past alerts keep their snapshot | ✅ Done |
| Alerts API (list + `changedSinceUtc`, summary, detail with snapshot + timeline, acknowledge, resolve, evaluation runs) | ✅ Done |
| User administration (create, change role, deactivate, reset password, room assignments) | ✅ Done |
| Heatwave simulator (Administrator, development only, `Demo:Enabled`) | ✅ Done |
| Demo data: users, rooms with requirements, 3 products, operator1 assigned to the Karachi rooms | ✅ Done |
| Retention job for old forecast rows | 🔮 Future |

---

### Screenshots

Made by `cd frontend && npm run screenshots` (Playwright, real data from the development database).

| Desktop (1440 px) | Phone (390 px) |
|---|---|
| ![Overview globe](docs/screenshots/overview-desktop.png) | ![Overview on a phone](docs/screenshots/overview-phone.png) |
| ![Alerts center](docs/screenshots/alerts-desktop.png) | ![Alerts on a phone](docs/screenshots/alerts-phone.png) |
| ![Rooms list](docs/screenshots/rooms-desktop.png) | ![Rooms on a phone](docs/screenshots/rooms-phone.png) |
| ![Room detail](docs/screenshots/room-detail-desktop.png) | ![Room detail on a phone](docs/screenshots/room-detail-phone.png) |
| ![Master data: products](docs/screenshots/master-data-desktop.png) | ![Master data on a phone](docs/screenshots/master-data-phone.png) |
| ![Admin: alert rules](docs/screenshots/admin-rules-desktop.png) | ![Admin on a phone](docs/screenshots/admin-rules-phone.png) |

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
| `StorageAlerts.Api` | Controllers, error handling, Swagger, JWT validation + roles + CORS (`Auth/AuthSetup.cs`), `Program.cs`. | Application, Infrastructure (for DI registration; three classes also use its types directly: `ApiControllerBase`, `AuthController`, `GlobalExceptionHandler`) |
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
│   ├── diagrams/                      .drawio, .png and .svg diagrams, Mermaid sources, class diagrams, own README
│   ├── screenshots/                   README screenshots (npm run screenshots)
│   └── specification.md               Design specification
├── docker-compose.yml                 MySQL 8.4 for local development
├── .env.example                       Template for the git-ignored .env file
├── Directory.Build.props              Settings shared by all projects (net10.0, nullable)
├── CONTRIBUTIONS.md
├── README.md
└── StorageWeatherAlerts.sln
```

### Diagrams

Made from the real code and database (28 Dec 2026). How to read, edit and export them:
[docs/diagrams/README.md](docs/diagrams/README.md).

![Component diagram](docs/diagrams/component-diagram.png)

*Component diagram: the API, the Worker (scheduler), the rule engine, MySQL, the React app and the external systems.
The red numbers 1 to 8 are the main flow. [Edit in draw.io](docs/diagrams/component-diagram.drawio)*

![Entity relationship diagram](docs/diagrams/erd.png)

*Entity relationship diagram: all 15 tables and 22 foreign keys, generated from `information_schema`.
[Edit in draw.io](docs/diagrams/erd.drawio)*

![Application architecture](docs/diagrams/application-architecture.png)

*Application architecture: layers and classes. Solid arrow = depends on, dashed arrow with a triangle = implements.
[Edit in draw.io](docs/diagrams/application-architecture.drawio)*

Class diagrams: [alerts and rule engine](docs/diagrams/class-diagrams/alerts-rule-engine.png),
[weather ingestion](docs/diagrams/class-diagrams/weather-ingestion.png), [stock](docs/diagrams/class-diagrams/stock.png).
Sequence diagram: [weather ingestion flow](docs/diagrams/weather-ingestion-flow.md).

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

On startup the API creates the tables, seeds four cities and (in Development only) the demo users, rooms and
products. You should see `Database migrated successfully (18 script(s) applied).`, `Demo data: 4 user(s) created` and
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
3. **Demo data:** the four cities come from script `0002_seed_locations.sql`. The C# `DemoDataSeeder`
   (development only) adds the demo users, five demo rooms (KHI-01, KHI-02, LHE-01, ISB-01, QTA-01) with a first
   requirement, three products and operator1's room assignments. It never creates stock movements.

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
| `0006_create_users.sql` | Users with role and password hash |
| `0007_create_rooms.sql` | Storage rooms: city, code, temperature range, max humidity, cooling capacity |
| `0008_add_simulated_fetch_trigger.sql` | Adds `Simulated` to the fetch-run trigger types (demo simulator) |
| `0009_create_alert_evaluation_runs.sql` | One row per rule-engine run (trigger, fetch run, counters, status) |
| `0010_create_alerts.sql` | Alerts: severity, state, snapshot, readings, counters, `row_version`, unique `open_key` |
| `0011_create_alert_events.sql` | Append-only alert history: Raised, Escalated, Acknowledged, Resolved |
| `0012_add_room_status_and_capacities.sql` | Room status (Active / Maintenance / Offline), heating and dehumidify capacity, storage capacity |
| `0013_create_room_requirements.sql` | Requirement history per room; moves the old limit columns of `rooms` into the first row and drops them |
| `0014_create_products.sql` | Products with their temperature / humidity needs |
| `0015_create_stock_movements.sql` | Append-only In / Out movements (stock = their sum) |
| `0016_create_alert_rules.sql` | Editable rule table, seeded with the 10 rules |
| `0017_create_user_room_assignments.sql` | Which rooms each Room operator works in |
| `0018_add_room_not_operational_reason.sql` | New resolution reason `RoomNotOperational` |

### Adding a new migration
1. Create the next number, e.g. `Scripts/0019_add_something.sql`.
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

The tests in `tests/StorageAlerts.Tests` need no database and no internet (82 tests). If `dotnet test` at the
solution level seems to hang, run the test project directly: `dotnet test tests/StorageAlerts.Tests`.

| Test class | What it proves |
|---|---|
| `LocationServiceTests` | Location validation, duplicates, not found (fake repository). |
| `OpenMeteoParserTests` | Saved sample JSON (`TestData/open-meteo-sample.json`): unix times → correct UTC, null hours skipped, past forecast hours dropped, impossible values rejected, decimal point in URLs on any culture. |
| `WeatherResilienceTests` | The **real** Polly pipeline with a fake network: 503, 503, 200 → succeeds after retries; 400 → exactly one call (no retry). |
| `WeatherIngestionServiceTests` | One city fails, two succeed → `PartialFailure` and the good cities are still saved; lock not acquired → `Skipped`, provider never called. |
| `GlobalExceptionHandlerTests` | One test per mapping: validation 400, not found 404, duplicate 409, business rule 422, timeout 503 + `Retry-After`, client cancel (no body), unknown 500 (no internals in Production, stack trace only in Development, `correlationId` present). |
| `AuthTests` | Password hashing is salted and verifies; login returns a token with the `role` claim and ~60 min expiry; unknown user, inactive user and wrong password all give the same 401 message; empty fields → validation; demo seeder is idempotent and does nothing when disabled. |
| `AlertRulesTests` | Heat limit = effective max + cooling capacity; Critical / near-limit Warning / forecast Warning within the rule's lookahead; cold and humidity limits; a rule switched off raises nothing; a product makes the range stricter; a product conflict is raised even with stale weather; stale data leaves the others unknown. |
| `RoomConditionsTests` | Effective range = room requirement made stricter by the products in stock; which product made each bound stricter; conflict when ranges do not overlap; outside limits from the capacities. |
| `StockServiceTests` | OUT larger than the stock → 422; operator not assigned to the room → 403; IN to a room in Maintenance refused; zero quantity → 400; "as of" in the future → 400. |
| `AdminServicesTests` | An Administrator cannot deactivate themselves (422); weak password refused; alert-rule edits must fit the rule's shape (no margin on a rule without one). |
| `AlertLifecycleTests` | Raise, escalate (never down), repeat, clear check, auto-resolve after N clear checks, `ForecastDidNotOccur` for forecast-only alerts, stale = no decision. |
| `AlertEvaluationServiceTests` | Heatwave → one Critical alert with its reading and snapshot; heatwave again → only a repeat, no second alert; back to normal → auto-resolves on the third clear check; lock held → `Skipped` run, nothing changed. |
| `AlertServiceTests` | Resolve without a note → 400 and nothing touched; already resolved → 409; acknowledge with an old `expectedVersion` → 409; `serverTimeUtc` is 5 s before now (polling overlap). |
| `CorrelationIdAndDatabaseErrorTests` | Correlation id reused / created / unsafe value replaced; a real "cannot connect" `MySqlException` counts as unavailable (503). |

Frontend tests (78, Vitest + MSW): `cd frontend && npm test`. Browser tests (Playwright, against the running app):
`cd frontend && npm run e2e` (4 smoke tests) and `npm run e2e:a11y` (axe checks on 10 pages) — see
[frontend/README.md](frontend/README.md#9-tests).

---

## 11. API overview

Send the token from login as `Authorization: Bearer <token>`. **Any signed-in user** = any of the three roles.
Without a valid token every protected endpoint answers **401**; with the wrong role, **403**.

| Method | URL | Who | Success | Errors |
|---|---|---|---|---|
| POST | `/api/auth/login` | anyone | 200 — `accessToken`, `expiresAtUtc`, `user` | 400 empty fields, 401 wrong username/password |
| GET | `/api/auth/me` | any signed-in user | 200 — id, username, displayName, role | 401 |
| GET | `/api/locations?includeInactive=` | any signed-in user (`includeInactive=true`: **Administrator**) | 200 — list of locations | 401, 403 |
| GET | `/api/locations/{id}` | any signed-in user | 200 — one location | 401, 404 |
| POST | `/api/locations` | **Administrator** | 201 — created, with `Location` header | 400 validation, 401, 403, 409 duplicate name+country |
| PUT | `/api/locations/{id}` | **Administrator** | 200 — updated location (also `isActive`) | 400, 401, 403, 404, 409 |
| DELETE | `/api/locations/{id}` | **Administrator** | 204 — soft deleted (`is_active = false`) | 401, 403, 404, 409 (it still has active rooms) |
| GET | `/api/weather/readings?locationId=&type=&fromUtc=&toUtc=&page=1&pageSize=50` | any signed-in user | 200 — paged readings, newest first | 400 (pageSize > 200, fromUtc > toUtc, bad type), 401 |
| GET | `/api/locations/{id}/weather/latest` | any signed-in user | 200 — latest observation, current forecast, freshness, local times | 401, 404 |
| GET | `/api/weather/fetch-runs?page=&pageSize=` | any signed-in user | 200 — run history, newest first | 400, 401 |
| GET | `/api/weather/fetch-runs/{id}` | any signed-in user | 200 — one run + per-location attempts | 401, 404 |
| POST | `/api/weather/fetch-runs` | **Administrator** | 202 — manual run executed, body = summary | 401, 403, 409 (a run is already in progress) |
| GET | `/api/rooms?locationId=&status=&search=&includeInactive=` | any signed-in user (operators: only their rooms) | 200 — rooms with effective range, outside limits, open alert counts | 400, 401 |
| GET | `/api/rooms/{id}` | any signed-in user (operators: only their rooms) | 200 — one room | 401, 403, 404 |
| POST | `/api/rooms` | **Administrator** | 201 — room created with its first requirement | 400, 401, 403, 409 |
| PUT | `/api/rooms/{id}` | **Administrator** | 200 — updated room (name, capacities, active) | 400, 401, 403, 404, 409 |
| PUT | `/api/rooms/{id}/status` | **Administrator** | 200 — new status + number of alerts resolved. Body `{ status, note? }` | 400, 401, 403, 404 |
| DELETE | `/api/rooms/{id}` | **Administrator** | 204 — deactivated | 401, 403, 404, 409 (still holds stock) |
| GET | `/api/rooms/{id}/requirements` | any signed-in user | 200 — requirement history (Past / Current / Upcoming) | 401, 403, 404 |
| POST | `/api/rooms/{id}/requirements` | **Administrator** | 201 — new row (never overwrites). Body `{ effectiveFromUtc?, min/max temperature, min/max humidity }` | 400, 401, 403, 404, 409 (same start time) |
| GET | `/api/rooms/{id}/conditions?withProductId=` | any signed-in user | 200 — effective range, stricter products, conflicts, outside limits, next 48 h risk; `withProductId` previews adding a product | 401, 403, 404 |
| GET | `/api/rooms/{id}/stock?asOfUtc=` | any signed-in user | 200 — stock per product (sum of movements up to that time) | 400 (future), 401, 403, 404 |
| GET | `/api/rooms/{id}/stock-movements?productId=&direction=&fromUtc=&toUtc=&page=&pageSize=` | any signed-in user | 200 — paged movements, newest first | 400, 401, 403, 404 |
| POST | `/api/rooms/{id}/stock-movements` | any signed-in user (operators: only their rooms) | 201 — movement + new quantity. Body `{ productId, direction, quantity, reference? }` | 400, 401, 403, 404, 422 (OUT larger than the stock, room not Active) |
| GET | `/api/products?includeInactive=` | any signed-in user | 200 — products with the rooms that hold them | 401, 403 |
| GET | `/api/products/{id}` | any signed-in user | 200 — one product | 401, 404 |
| POST / PUT / DELETE | `/api/products`, `/api/products/{id}` | **Administrator** | 201 / 200 / 204 | 400, 401, 403, 404, 409 (duplicate name; deactivate while in stock) |
| GET | `/api/alert-rules` | **Administrator** | 200 — the rule table | 401, 403 |
| PUT | `/api/alert-rules/{code}` | **Administrator** | 200 — updated rule (severity, margin, lookahead, active). Applies to future evaluations only | 400, 401, 403, 404 |
| GET | `/api/users` | **Administrator** | 200 — users with role and assigned rooms | 401, 403 |
| POST | `/api/users` | **Administrator** | 201 — created (the password is never returned) | 400, 401, 403, 409 |
| PUT | `/api/users/{id}` | **Administrator** | 200 — display name, role, active, room assignments | 400, 401, 403, 404, 422 (deactivate yourself) |
| POST | `/api/users/{id}/reset-password` | **Administrator** | 204 | 400, 401, 403, 404 |
| GET | `/api/alerts?state=&severity=&family=&locationId=&roomId=&raisedFromUtc=&raisedToUtc=&search=&changedSinceUtc=&sort=RaisedDesc\|SeverityDesc&page=&pageSize=` | any signed-in user | 200 — paged alerts + `serverTimeUtc` (use it as the next `changedSinceUtc`) | 400, 401 |
| GET | `/api/alerts/summary` | any signed-in user | 200 — open Critical / Warning, acknowledged, open per family | 401 |
| GET | `/api/alerts/{id}` | any signed-in user | 200 — alert, snapshot, first/latest reading, events | 401, 404 |
| POST | `/api/alerts/{id}/acknowledge` | any signed-in user | 200 — updated detail. Body `{ note?, expectedVersion? }` | 400, 401, 404, 409 (resolved, or changed since `expectedVersion`) |
| POST | `/api/alerts/{id}/resolve` | **Regional manager, Administrator** | 200 — updated detail. Body `{ note, expectedVersion? }` | 400 (note missing), 401, 403, 404, 409 |
| GET | `/api/alerts/evaluations?fetchRunId=&page=&pageSize=` | any signed-in user | 200 — rule-engine run history | 400, 401 |
| POST | `/api/alerts/evaluations` | **Administrator** | 202 — run the rule engine now, body = result | 401, 403, 409 (a run is in progress) |
| GET | `/api/demo/status` | any signed-in user | 200 `{ enabled: true }` | 404 when `Demo:Enabled` is false |
| POST | `/api/demo/weather-readings` | **Administrator** | 200 — stores a simulated reading (source `simulation`), runs the engine, returns the changes | 400, 401, 403, 404 when disabled |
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

**`Alerts` section** (API **and** Worker `appsettings.json`; checked at startup like `Weather`):

| Setting | Default | Allowed | Meaning |
|---|---|---|---|
| `ClearChecksToResolve` | `3` | 1–50 | Clear runs in a row before an alert resolves itself. |

The rule values (margins, lookahead hours, severity, on/off) are **not** in `appsettings.json` any more: they are
rows of the `alert_rules` table (seeded by migration `0016`) and an Administrator edits them in **Admin → Alert rules**.
A change applies to the next evaluation; every alert keeps the snapshot of the values it was raised with.

**`Demo:Enabled`** (API only): `false` in `appsettings.json`, `true` in `appsettings.Development.json`.
When false, `/api/demo/*` answers 404 and the frontend hides the Simulate tab.

The Worker has no `Jwt` section: it does not sign in to anything.

Error handling has no settings: the `Retry-After` value for 503 is the constant
`GlobalExceptionHandler.RetryAfterSeconds` (30 s), and stack traces are shown only when the environment is `Development`.

---

## 13. Demo accounts (development only)

Created on startup by `DemoDataSeeder` **only** when `Seed:DemoData` is `true` (it is, in
`appsettings.Development.json`) and the environment is not Production. Existing users are never changed.

| Username | Role | Can |
|---|---|---|
| `admin` | Administrator | everything: master data, alert rules, users, "Fetch weather now", "Run evaluation now", the simulator |
| `manager` | Regional manager | see every room, record stock, acknowledge and **resolve** alerts |
| `operator1` | Room operator | sees and records stock only in **KHI-01 and KHI-02** (assigned by the seeder); acknowledges alerts |
| `operator2` | Room operator | no rooms assigned (shows the "no rooms" case); acknowledges alerts |

The seeder also creates the demo rooms with a first requirement and three products (Milk 2–8 °C, Frozen chicken
−25 to −18 °C, Bananas 13–15 °C / 85–95 % RH). It never creates stock: record it yourself in the demo.

Password for all four: **`ColdWatch-Demo-2026`** (from `Seed:DemoPassword` in `appsettings.Development.json`).
This is a **development-only** password, committed on purpose so the team and the examiner can sign in.
It is never used in Production: there, `Seed:DemoData` is `false` and the seeder does not run.

---

## 14. Demo script (all three parts, about 12 minutes)

Start MySQL, the API (terminal 1), the Worker (terminal 2) and the frontend (terminal 3) as in *Getting started*,
then open <http://localhost:5173>.

**Part 1 — weather and the globe (3 min)**

1. Sign in as `operator1` with a wrong password: "Invalid username or password." with a reference id. Sign in correctly.
2. The Overview globe shows the four cities with today's high/low. Switch **Layers** to Humidity, Data freshness and
   Alerts; pick another day; click Karachi for the 48 h chart. There is no Admin item.
3. Sign out, sign in as `admin`: **Fetch weather now** → confirm → toast "Weather fetched: 4 of 4 locations".
4. Swagger (<http://localhost:5080/swagger>): `GET /api/locations/999` with header `X-Correlation-Id: demo-1` → 404
   ProblemDetails with the same `correlationId`; two quick `POST /api/weather/fetch-runs` → one 202, one 409.

**Part 2 — alerts (3 min)**

5. As `admin`: **Weather → Simulate** → "Karachi heatwave 41°C" → Send. A Critical toast appears and the Alerts badge
   counts up.
6. **Alerts**: filter Critical, open the KHI-02 alert: "Why it fired" shows the reading, the effective range then and
   the heat limit. Acknowledge as `operator1`, resolve as `manager` (a note is required), open the print view.

**Part 3 — rooms, stock, master data, admin (6 min)**

7. As `operator1`: **Rooms** shows only KHI-01 and KHI-02. Open KHI-01 → **Record movement** → In, Milk, 100 litre →
   toast "Recorded 100 litre Milk in". Try an **Out** larger than the stock → refused under the field ("Stock can never
   go below zero"); a smaller Out works. The stock table updates; pick an earlier **As of** time to see older stock.
8. As `admin`, room KHI-02 → Record movement → In, **Bananas**: the dialog previews the conflict (13–15 °C does not
   fit −25 to −18 °C). Cancel.
9. KHI-01 → **Requirement history** → **Add new requirement** with a start time next week → it shows as **Upcoming**;
   nothing is overwritten. The effective range panel still says which requirement applies now.
10. **Change status** → Maintenance: the dialog explains that open alerts are resolved ("Room taken out of service")
    and stock cannot be received. Set it back to Active.
11. **Master data → Products**: each product lists the rooms that hold it; deactivating Milk while in stock → 409
    message. **Locations**: the time zone list and map-point preview.
12. **Admin → Alert rules**: edit "Heat near limit" margin → banner "Changes apply to future evaluations only…",
    then **Run evaluation now**. **Users**: create a user with the password generator (the password is shown only
    in the form); open your own user: "you cannot deactivate yourself" (the API also refuses it with 422).

The same flows run automatically in the Playwright smoke tests (`cd frontend && npm run e2e`).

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
| **403** on POST/PUT/DELETE locations, rooms, products, alert rules, users or `POST /api/weather/fetch-runs` | Only `Administrator` may do that. Log in as `admin`. |
| Login: `Invalid username or password` with the demo accounts | The demo users are created only in Development with `Seed:DemoData=true`. Check the API log for `Demo data: ...`. The password is in *Demo accounts*. |
| **422 "Not allowed"** when recording stock OUT | The OUT is larger than the stock in the room, or the room is not Active. The message says which. |
| **403** on a room as `operator1` / `operator2` | Operators only see their assigned rooms. An Administrator assigns rooms in **Admin → Users**. |
| **409** when deactivating a product, room or location | It is still in use (stock in a room, active rooms in a location). Move the stock out first. |
| An alert still shows the old margin after editing a rule | Expected: alerts keep the values they were raised with. New evaluations use the new values. |
| `npm run e2e` fails at once with "browser not found" | Playwright uses the installed Google Chrome (`channel: 'chrome'`). Install Chrome, or run `npx playwright install chromium` and remove `channel` from `playwright.config.ts`. |
| Frontend problems (blank globe, CORS, port 5173 busy) | See [frontend/README.md](frontend/README.md#11-troubleshooting). |
| `You must install or update .NET to run this application ... Microsoft.NETCore.App 10.0` or `NETSDK1045: The current .NET SDK does not support targeting .NET 10.0` | Install the .NET 10 SDK (see Prerequisites). |

---

## 16. Project documents

- [Specification](docs/specification.md)
- [Diagrams](docs/diagrams/README.md) — component, ERD, application architecture and class diagrams
  (`.drawio`, `.png`, `.svg`, Mermaid), [weather ingestion flow](docs/diagrams/weather-ingestion-flow.md)
- [Frontend README](frontend/README.md)
- [Contribution statement](CONTRIBUTIONS.md)

---

## 17. Submission checklist

- [ ] `dotnet build` with 0 warnings, `dotnet test tests/StorageAlerts.Tests` green (82).
- [ ] `cd frontend && npm run lint && npm test && npm run build` green (78 tests).
- [ ] API + Worker + `npm run dev` running: `npm run e2e` (4 smoke tests) and `npm run e2e:a11y` (10 pages) green.
- [ ] Diagrams in `docs/diagrams/` still match the code (exported again after any change to classes or tables).
- [ ] Screenshots up to date (`npm run screenshots`).
- [ ] `CONTRIBUTIONS.md` filled in (names, roll numbers, areas) and checked against `git shortlog -sne`.
- [ ] Team table below filled in.
- [ ] No secrets committed: `git grep -n "SigningKey\|Password=" -- ':!*.md'` shows only placeholders and the
      development demo password; `.env` is not in Git.
- [ ] Fresh clone tested once on another machine (Getting started, steps 1–9).

---

![CI](https://github.com/hussnainpct18-abd/cooling_system/actions/workflows/ci.yml/badge.svg)

## CI/CD
- **CI** (every push and pull request): backend build + tests against a real MySQL,
  frontend lint + tests + build, and a check that all 3 Docker images build.
- **CD** (tags like `v1.0.0`): runs CI, publishes `api`, `worker` and `web` images to
  ghcr.io, and creates a GitHub Release.
- **Release:** `git tag v1.0.0 && git push origin v1.0.0`
- **Run the released app:** copy `.env.prod.example` to `.env`, fill it in, then
  `docker compose -f docker-compose.prod.yml up -d`
- **Secrets** live only in GitHub Secrets and the local `.env`, never in Git.

## 18. Team

| Member | Roll No |
|---|---|
| _Name_ | _Roll number_ |
| _Name_ | _Roll number_ |
| _Name_ | _Roll number_ |
