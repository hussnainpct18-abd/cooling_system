# Component diagram

What runs, and how the parts talk to each other. **Solid boxes are built.** Dashed boxes marked
*(not built)* are the planned rule engine and the consumer-system polling: they are shown so the
picture explains where they will plug in, not because they exist.

Editable picture: [`component-diagram.drawio`](component-diagram.drawio) · PNG: [`png/component-diagram.png`](png/component-diagram.png)

```mermaid
flowchart LR
    subgraph Clients
        SW["Swagger UI<br/>(browser)"]
        CS["Consumer systems<br/>(not built: would poll<br/>alerts?changedSinceUtc=)"]
    end

    subgraph API["StorageAlerts.Api (process 1)"]
        CTRL["Controllers<br/>Locations, Weather"]
        MW["Middleware<br/>correlation id, request log,<br/>exception handler"]
        MIG["DbUp migrator<br/>(runs on startup)"]
        HC["/health<br/>mysql + weather-freshness"]
    end

    subgraph WRK["StorageAlerts.Worker (process 2)"]
        SCH["WeatherFetchWorker<br/>BackgroundService + PeriodicTimer"]
    end

    ING["WeatherIngestionService<br/>(Application, shared by both processes)"]
    LOCK["MySqlDistributedLock<br/>GET_LOCK('weather_ingestion')"]
    POLLY["Polly pipeline<br/>total timeout → retry →<br/>circuit breaker → attempt timeout"]
    OM["Open-Meteo<br/>api.open-meteo.com/v1/forecast"]
    FAKE["FakeWeatherProvider<br/>(offline demo)"]
    RULE["Rule engine<br/>(not built)"]
    DB[("MySQL 8.4<br/>storage_alerts")]

    SW -- "HTTPS / JSON" --> MW --> CTRL
    CS -. "HTTPS / JSON polling (not built)" .-> CTRL
    CTRL -- "manual run: POST /api/weather/fetch-runs" --> ING
    SCH -- "every IntervalMinutes (new DI scope)" --> ING
    ING -- "DB lock (one run at a time)" --> LOCK
    LOCK -- "GET_LOCK / RELEASE_LOCK" --> DB
    ING -- "IWeatherProvider" --> POLLY
    POLLY -- "HTTPS GET, JSON (unix time, GMT)" --> OM
    ING -. "Weather:Provider = Fake" .-> FAKE
    ING -- "Dapper SQL (readings, runs, attempts)" --> DB
    CTRL -- "Dapper SQL (queries)" --> DB
    MIG -- "Scripts/*.sql" --> DB
    HC -- "SELECT 1 / freshness query" --> DB
    ING -. "TODO(rule-engine) hook" .-> RULE
    RULE -. "Dapper SQL (alerts)" .-> DB

    classDef planned stroke-dasharray: 5 5,fill:#f5f5f5,color:#666;
    class CS,RULE planned;
```

| Arrow | Meaning |
|---|---|
| HTTPS / JSON | Clients call the REST API. Swagger is the built client. |
| Dapper SQL | Every database access goes through a Dapper repository in Infrastructure. |
| DB lock | `GET_LOCK` on one dedicated connection: a Worker run and a manual API run can never overlap. |
| Polly pipeline | Every Open-Meteo call passes through timeouts, retry and the circuit breaker. |
| Polling with `changedSinceUtc` | Planned way for other systems to receive alerts (pull, not push). Not built. |
