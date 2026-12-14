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
| Health check (`/health`, includes MySQL) | ✅ Done |
| Global error handling (ProblemDetails, RFC 7807) | ✅ Done |
| Storage rooms | 🕒 Planned |
| Room requirements (temperature / humidity ranges) | 🕒 Planned |
| Products | 🕒 Planned |
| Stock movements (stock derived from movements, never edited directly) | 🕒 Planned |
| Weather ingestion from Open-Meteo (Worker service) | 🕒 Planned |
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
| `StorageAlerts.Domain` | Business entities (`Location`) and enums. | nothing |
| `StorageAlerts.Application` | Use cases (`LocationService`), DTOs, validators, repository **interfaces**. | Domain |
| `StorageAlerts.Infrastructure` | Dapper repositories, `DbConnectionFactory`, DbUp migrator, SQL scripts. | Application, Domain |
| `StorageAlerts.Api` | Controllers, error handling, Swagger, `Program.cs`. | Application, Infrastructure (*only* for DI registration) |
| `StorageAlerts.Worker` | Future scheduled weather fetch job (placeholder for now). | Application, Infrastructure |
| `StorageAlerts.Tests` | Unit tests for services, with faked repositories. | Application, Domain |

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
│   └── StorageAlerts.Worker/          Placeholder for the weather fetch job
├── tests/
│   └── StorageAlerts.Tests/           xUnit tests for LocationService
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
`Database migrated successfully (2 script(s) applied).` and `Now listening on: http://localhost:5080`.

**7. Open Swagger:** <http://localhost:5080/swagger>

Try `GET /api/locations`: it returns Karachi, Lahore, Islamabad and Quetta.
Health check: <http://localhost:5080/health>

---

## 6. Database

### How it is created
1. **Docker** creates the empty `storage_alerts` database and the `storage_user` account (from `.env`).
2. **DbUp** creates the tables when the API starts (`DatabaseMigrator`, called from `Program.cs`).
   It first waits for MySQL (up to 10 tries, 3 seconds apart), then runs any scripts that have not run yet.
   If a script fails, the API logs a clear error and **stops** (exit code 1) instead of running on a broken schema.

### Where the scripts live
`src/StorageAlerts.Infrastructure/Scripts/*.sql`. They are compiled into the Infrastructure DLL
as *embedded resources* and run in **name order**:

| Script | Purpose |
|---|---|
| `0001_create_locations.sql` | Creates the `locations` table |
| `0002_seed_locations.sql` | Inserts Karachi, Lahore, Islamabad, Quetta (`INSERT IGNORE`, safe to re-run) |

### Adding a new migration
1. Create the next number, e.g. `Scripts/0003_create_storage_rooms.sql`.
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

## 7. Time handling (UTC rule)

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

## 8. Running tests

```bash
dotnet test
```

The tests in `tests/StorageAlerts.Tests` check `LocationService` with a fake repository
(NSubstitute), so they need no database.

---

## 9. API overview

| Method | URL | Success | Errors |
|---|---|---|---|
| GET | `/api/locations` | 200 — list of active locations | — |
| GET | `/api/locations/{id}` | 200 — one location | 404 |
| POST | `/api/locations` | 201 — created, with `Location` header | 400 validation, 409 duplicate name+country |
| PUT | `/api/locations/{id}` | 200 — updated location | 400, 404, 409 |
| DELETE | `/api/locations/{id}` | 204 — soft deleted (`is_active = false`) | 404 |
| GET | `/health` | 200 `Healthy` | 503 `Unhealthy` (MySQL unreachable) |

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

Full, live documentation (try requests in the browser): **<http://localhost:5080/swagger>**
(Development environment only).

---

## 10. Configuration reference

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

`appsettings.Development.json` overrides values when `ASPNETCORE_ENVIRONMENT=Development`
(set automatically by `dotnet run` through `Properties/launchSettings.json`).

`.env` (Docker only): `MYSQL_ROOT_PASSWORD`, `MYSQL_DATABASE`, `MYSQL_USER`, `MYSQL_PASSWORD`, `MYSQL_HOST_PORT`.

---

## 11. Troubleshooting

| Problem | Cause and fix |
|---|---|
| `docker compose up` fails: **port 3306 is already allocated / address already in use** | A local MySQL is already running on 3306. Either stop it (`sudo systemctl stop mysql` on Linux, or stop the *MySQL80* service on Windows), **or** set `MYSQL_HOST_PORT=3307` in `.env`, run `docker compose up -d` again, and use `Port=3307` in your connection string. |
| `Cannot connect to the Docker daemon` / `docker: command not found` / `permission denied ... docker.sock` | Docker is not running: start Docker Desktop (or `sudo systemctl start docker`). On Linux, "permission denied" means your user is not in the `docker` group: `sudo usermod -aG docker $USER`, then log out and in. |
| `Unable to connect to any of the specified MySQL hosts` | The container is still starting, or the port is wrong. Run `docker compose ps` and wait for `(healthy)`. The API already retries 10 times; if it still fails, check `Server`/`Port` in the connection string. |
| `Access denied for user 'storage_user'` | Wrong password in the connection string, **or** `.env` was changed *after* the database was first created (MySQL only reads these variables on the very first start). Fix the connection string, or reset with `docker compose down -v` and `docker compose up -d`. |
| `Public Key Retrieval is not allowed` | Add `AllowPublicKeyRetrieval=True` to the connection string (needed with `SslMode=None`). |
| `Connection string 'ConnectionStrings:Default' is missing` | Set it via user-secrets or the environment variable (Getting started, step 5). |
| API stops with `Database migration failed in script '...'` | Read the MySQL error in the log and fix the script. MySQL cannot roll back `CREATE`/`ALTER TABLE`, so a half-run script may have left objects behind: drop them manually, or reset with `docker compose down -v`. Never edit a script that has already run successfully. |
| `DateTime.Kind must not be Local when DateTimeKind setting is Utc` | Some code used `DateTime.Now`. Use `DateTime.UtcNow`. |
| `You must install or update .NET to run this application ... Microsoft.NETCore.App 10.0` or `NETSDK1045: The current .NET SDK does not support targeting .NET 10.0` | Install the .NET 10 SDK (see Prerequisites). |

---

## 12. Project documents

- [Specification](docs/specification.md)
- [Diagrams](docs/diagrams/)
- [Contributions](CONTRIBUTIONS.md)

---

## 13. Team

| Member | Roll No |
|---|---|
| _Name_ | _Roll number_ |
| _Name_ | _Roll number_ |
| _Name_ | _Roll number_ |
