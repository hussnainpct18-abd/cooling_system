# 2. Architecture overview

[← Index](../project-guide.md)

> **Analogy:** a restaurant.
> - The **React pages** are the menu and the waiter.
> - The **controllers** are the order counter.
> - The **services** are the chefs, who know the recipes (business rules).
> - The **repositories** are the store-room staff, who fetch and put away ingredients.
> - **MySQL** is the store room.
> - The **Worker** is a delivery driver who brings fresh weather every hour, then rings the bell for the chef to check every room.

## 2.1 Layers diagram

```mermaid
flowchart TB
  subgraph Browser["Browser (frontend/, React 18 + Vite, port 5173)"]
    P["Pages<br/>frontend/src/features/**/…Page.tsx"]
    H["Hooks (TanStack Query)<br/>frontend/src/api/queries/*.ts"]
    C["API client<br/>frontend/src/api/client.ts → apiFetch()"]
    P --> H --> C
  end

  subgraph Api["API process (src/StorageAlerts.Api, port 5080)"]
    MW["Middleware<br/>CorrelationId → RequestLogging → ExceptionHandler → CORS → AuthN → AuthZ"]
    CT["Controllers<br/>src/StorageAlerts.Api/Controllers/*Controller.cs"]
    MW --> CT
  end

  subgraph App["Application (src/StorageAlerts.Application) — shared by API and Worker"]
    SV["Services<br/>RoomService, StockService, AlertService, …"]
    RE["Rule engine<br/>AlertEvaluationService → RoomConditions → AlertRules → AlertLifecycle"]
    IN["Ingestion<br/>WeatherIngestionService"]
    RI["Repository interfaces<br/>I*Repository, IDistributedLock, IWeatherProvider"]
    SV --> RI
    RE --> RI
    IN --> RI
    IN --> RE
  end

  subgraph Infra["Infrastructure (src/StorageAlerts.Infrastructure)"]
    DR["Dapper repositories<br/>Repositories/*Repository.cs"]
    LK["MySqlDistributedLock (GET_LOCK)"]
    WP["OpenMeteoWeatherProvider / FakeWeatherProvider<br/>+ Polly pipeline"]
  end

  DB[("MySQL 8.4<br/>storage_alerts")]
  OM["Open-Meteo<br/>api.open-meteo.com"]

  subgraph Worker["Worker process (src/StorageAlerts.Worker)"]
    WF["WeatherFetchWorker<br/>PeriodicTimer"]
  end

  C -- "HTTP + Bearer JWT" --> MW
  CT --> SV
  CT --> RE
  CT --> IN
  RI -. implemented by .-> DR
  RI -. implemented by .-> LK
  RI -. implemented by .-> WP
  DR --> DB
  LK --> DB
  WP -- HTTPS --> OM
  WF --> IN
```

Project references (who may use whom):
- `Api` → `Application`, `Infrastructure` (for registration only)
- `Application` → `Domain`
- `Infrastructure` → `Application`, `Domain`
- `Worker` → `Application`, `Infrastructure`

The rule engine is in `Application`, so the API and the Worker run the **same code**. The Worker calls it after a fetch. The API calls it on a manual run (`POST /api/alerts/evaluations`), a manual fetch, and a simulation.

## 2.2 Processes (what runs at the same time)

| Process | Start command (from README) | Port | What it does | Entry file |
|---|---|---|---|---|
| MySQL | `docker compose up -d` | 3306 (or `MYSQL_HOST_PORT`) | Stores everything. Runs in UTC (`--default-time-zone=+00:00`). | `docker-compose.yml` |
| API | `dotnet run --project src/StorageAlerts.Api` | 5080 (http), 7080 (https) | Runs migrations, seeds demo data (outside Production), serves REST + Swagger (Development only) + `/health`. | `src/StorageAlerts.Api/Program.cs` |
| Worker | `dotnet run --project src/StorageAlerts.Worker` | none | Hourly weather fetch, then rule evaluation. | `src/StorageAlerts.Worker/Program.cs`, `WeatherFetchWorker.cs` |
| Frontend dev server | `npm run dev` in `frontend/` | 5173 | Serves the React app. | `frontend/src/main.tsx` |

Startup order inside the API (`src/StorageAlerts.Api/Program.cs`):

| Lines | What happens |
|---|---|
| L17-20 | `AddApplication()`, `AddInfrastructure()`, `AddApi()`, `AddApiAuth()` |
| L29-31 | Read `.Value` of the Weather, Alert and Jwt options. A bad setting crashes at startup, not at the first request. |
| L33 | `Migrate()` — DbUp applies any new scripts |
| L36-40 | Demo seeder, only if `!IsProduction()` |
| L49-52 | Middleware: `CorrelationIdMiddleware` → `RequestLoggingMiddleware` → `UseExceptionHandler` → `UseStatusCodePages` |
| L54-58 | Swagger (Development only) |
| L60-62 | CORS `"Frontend"` → authentication → authorization |
| L64 | `MapControllers` |
| L67-68 | `/health`, which allows anonymous access |

Two processes can both try to fetch or evaluate at once: the Worker on its timer, and the API when an admin clicks a button. A MySQL **named lock** makes sure only one runs. The lock names are `"weather_ingestion"` (`WeatherIngestionService.cs:25`) and `"alert_evaluation"` (`AlertEvaluationService.cs:27`). See [section 6](06-cross-cutting.md#db-locks).

## 2.3 Folder tree (source only, no bin/obj/node_modules)

```
cooling_system/
├── Directory.Build.props          # net10.0 for every project
├── StorageWeatherAlerts.sln
├── docker-compose.yml             # MySQL 8.4 only
├── README.md  CONTRIBUTIONS.md
├── docs/
│   ├── specification.md           # the written spec
│   ├── diagrams/                  # erd.md, application-architecture.md, component-diagram.md,
│   │                              # weather-ingestion-flow.md, *.drawio, png/
│   ├── screenshots/               # written by frontend/e2e/screenshots.spec.ts
│   └── project-guide/             # THIS guide
├── src/
│   ├── StorageAlerts.Domain/      # Entities/ (13 classes), Enums/ (5 files) — no dependencies
│   ├── StorageAlerts.Application/ # use cases + rules, one folder per area:
│   │   ├── Alerts/   AlertEvaluationService, AlertRules, AlertLifecycle, AlertService, AlertRuleAdmin, …
│   │   ├── Auth/     AuthService, LoginRequestValidator
│   │   ├── Common/   Actor, ServiceResult, PagedQuery, AppExceptions, TimeZoneValidation, Units
│   │   ├── Demo/     Demo.cs (DemoService + options + DTOs)
│   │   ├── Locations/ Products/ Rooms/ Stock/ Users/
│   │   └── Weather/  WeatherIngestionService, WeatherQueryService, IWeatherProvider, IDistributedLock
│   ├── StorageAlerts.Infrastructure/
│   │   ├── Auth/         JwtTokenIssuer, AspNetPasswordHasher, JwtOptions
│   │   ├── Persistence/  DatabaseMigrator, DemoDataSeeder, MySqlDistributedLock, DbConnectionFactory, MySqlHealthCheck
│   │   ├── Repositories/ 11 Dapper repositories
│   │   ├── Scripts/      0001…0018 *.sql (embedded resources)
│   │   └── Weather/      OpenMeteo/, FakeWeatherProvider, WeatherHttpClientRegistration (Polly), WeatherFreshnessHealthCheck
│   ├── StorageAlerts.Api/         # Controllers/ (9 + ApiControllerBase), Auth/, ErrorHandling/, Health/, Middleware/
│   └── StorageAlerts.Worker/      # Program.cs, WeatherFetchWorker.cs
├── tests/StorageAlerts.Tests/     # xUnit: Alerts/ Auth/ ErrorHandling/ Locations/ Rooms/ Stock/ Users/ Weather/
└── frontend/
    ├── src/
    │   ├── main.tsx  Root.tsx  routes.tsx
    │   ├── api/        client.ts, errors.ts, queryKeys.ts, types.ts, generated/schema.ts, queries/*.ts (13 files)
    │   ├── auth/       AuthProvider, RequireAuth, RequireRole, session, jwt, roles
    │   ├── components/ layout/ (AppShell, TopBar, Dock nav…) and ui/ (≈30 small components)
    │   ├── features/   admin/ alerts/ auth/ dev/ master-data/ overview/ placeholders/ rooms/ weather/
    │   ├── lib/        time.ts, useUrlState.ts, clientTable.ts, forms.ts, colorScale.ts, …
    │   └── test/       setup.ts, server.ts (MSW), render.tsx, fixtures
    └── e2e/            smoke.spec.ts, a11y.spec.ts, screenshots.spec.ts, helpers.ts
```
