# Component diagram

What runs, and how the parts talk to each other. Everything shown is built; only the "other systems"
box is outside the project (they would use the same polling as the frontend).

Editable picture: [`component-diagram.drawio`](component-diagram.drawio) · PNG: [`png/component-diagram.png`](png/component-diagram.png)

```mermaid
flowchart LR
    subgraph Clients
        SPA["ColdWatch frontend<br/>React SPA (browser)"]
        SW["Swagger UI<br/>(browser, Development)"]
        CS["Other systems<br/>(outside the project: would poll<br/>alerts?changedSinceUtc=)"]
    end

    VITE["Vite dev server<br/>proxy /api, /health"]

    subgraph API["StorageAlerts.Api (process 1)"]
        MW["Middleware<br/>correlation id, request log,<br/>JWT auth, exception handler"]
        CTRL["Controllers<br/>Auth, Locations, Weather, Rooms,<br/>Products, Alerts, AlertRules, Users, Demo"]
        MIG["DbUp migrator + demo seeder<br/>(on startup)"]
        HC["/health<br/>mysql + weather-freshness"]
    end

    subgraph WRK["StorageAlerts.Worker (process 2)"]
        SCH["WeatherFetchWorker<br/>BackgroundService + PeriodicTimer"]
    end

    subgraph APP["Application services (shared by both processes)"]
        ING["WeatherIngestionService"]
        EVAL["AlertEvaluationService<br/>rule engine: RoomConditions,<br/>AlertRules, AlertLifecycle"]
        SVC["Room, Stock, Product, Alert,<br/>AlertRule, User services"]
    end

    LOCK["MySqlDistributedLock<br/>GET_LOCK weather_ingestion /<br/>alert_evaluation"]
    POLLY["Polly pipeline<br/>total timeout → retry →<br/>circuit breaker → attempt timeout"]
    OM["Open-Meteo<br/>api.open-meteo.com/v1/forecast"]
    FAKE["FakeWeatherProvider<br/>(offline demo)"]
    DB[("MySQL 8.4<br/>storage_alerts")]

    SPA -- "HTTPS / JSON + Bearer JWT" --> VITE --> MW
    SW -- "HTTPS / JSON" --> MW
    CS -. "HTTPS / JSON polling" .-> MW
    MW --> CTRL
    CTRL -- "manual fetch" --> ING
    CTRL -- "manual evaluation, simulation" --> EVAL
    CTRL --> SVC
    SCH -- "every IntervalMinutes" --> ING
    ING -- "after every fetch" --> EVAL
    ING -- "one run at a time" --> LOCK
    EVAL -- "one run at a time" --> LOCK
    SVC -- "room status change waits for the engine" --> LOCK
    LOCK -- "GET_LOCK / RELEASE_LOCK" --> DB
    ING -- "IWeatherProvider" --> POLLY
    POLLY -- "HTTPS GET, JSON" --> OM
    ING -. "Weather:Provider = Fake" .-> FAKE
    ING -- "Dapper SQL" --> DB
    EVAL -- "Dapper SQL" --> DB
    SVC -- "Dapper SQL" --> DB
    MIG -- "Scripts/*.sql" --> DB
    HC -- "SELECT 1 / freshness query" --> DB

    classDef outside stroke-dasharray: 5 5,fill:#f5f5f5,color:#666;
    class CS outside;
```

| Arrow | Meaning |
|---|---|
| HTTPS / JSON | Clients call the REST API. The ColdWatch frontend sends the JWT as `Authorization: Bearer`; in development the Vite proxy forwards `/api` so browser and API share one origin. |
| Dapper SQL | Every database access goes through a Dapper repository in Infrastructure. |
| DB lock | `GET_LOCK` on one dedicated connection: a Worker run and a manual API run can never overlap; the same for two rule-engine runs. A room status change takes the engine's lock so it never lands in the middle of an evaluation. |
| Polly pipeline | Every Open-Meteo call passes through timeouts, retry and the circuit breaker. |
| Polling with `changedSinceUtc` | How the frontend (every 60 s) and any other system receive alert changes (pull, not push). |
