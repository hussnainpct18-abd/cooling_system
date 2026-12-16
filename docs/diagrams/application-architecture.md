# Application architecture (layers and main classes)

Arrows point in the **dependency direction** ("uses / knows about"). Interfaces live in Application;
Infrastructure implements them (`<|..` = implements). Domain depends on nothing.
Rule-engine classes are **not built**; the dashed box shows where they will go.

Editable picture: [`application-architecture.drawio`](application-architecture.drawio) · PNG: [`png/application-architecture.png`](png/application-architecture.png)

```mermaid
flowchart TB
    subgraph Api["StorageAlerts.Api"]
        LC["LocationsController"]
        WC["WeatherController"]
        ACB["ApiControllerBase<br/>ServiceResult → ProblemDetails"]
        GEH["GlobalExceptionHandler"]
        CID["CorrelationIdMiddleware<br/>RequestLoggingMiddleware"]
        PDS["ProblemDetailsSetup"]
    end

    subgraph Worker["StorageAlerts.Worker"]
        WFW["WeatherFetchWorker"]
    end

    subgraph App["StorageAlerts.Application"]
        ILS(["ILocationService"]) --- LS["LocationService"]
        IWQ(["IWeatherQueryService"]) --- WQS["WeatherQueryService"]
        IWI(["IWeatherIngestionService"]) --- WIS["WeatherIngestionService"]
        ILR(["ILocationRepository"])
        IWR(["IWeatherReadingRepository"])
        IFR(["IWeatherFetchRunRepository"])
        IWP(["IWeatherProvider"])
        IDL(["IDistributedLock"])
        VAL["FluentValidation validators<br/>ServiceResult, WeatherOptions"]
        RE["Rule engine (NOT BUILT)<br/>IAlertRule strategies + AlertDecider"]
    end

    subgraph Dom["StorageAlerts.Domain"]
        ENT["Location, WeatherReading,<br/>WeatherFetchRun, WeatherFetchAttempt<br/>enums: ReadingType, FetchRunStatus, AlertSeverity"]
    end

    subgraph Infra["StorageAlerts.Infrastructure"]
        LR["LocationRepository (Dapper)"]
        WRR["WeatherReadingRepository (Dapper)"]
        WFR["WeatherFetchRunRepository (Dapper)"]
        OMP["OpenMeteoWeatherProvider<br/>+ OpenMeteoParser + Polly pipeline"]
        FWP["FakeWeatherProvider"]
        MDL["MySqlDistributedLock"]
        DBM["DatabaseMigrator (DbUp)<br/>DbConnectionFactory, DatabaseErrors"]
        HCK["MySqlHealthCheck<br/>WeatherFreshnessHealthCheck"]
    end

    LC --> ILS
    WC --> IWQ
    WC --> IWI
    LC --> ACB
    WC --> ACB
    WFW --> IWI
    LS --> ILR
    WQS --> IWR
    WQS --> IFR
    WQS --> ILR
    WIS --> ILR
    WIS --> IWR
    WIS --> IFR
    WIS --> IWP
    WIS --> IDL
    WIS -. "TODO(rule-engine)" .-> RE
    App --> Dom

    LR -. implements .-> ILR
    WRR -. implements .-> IWR
    WFR -. implements .-> IFR
    OMP -. implements .-> IWP
    FWP -. implements .-> IWP
    MDL -. implements .-> IDL
    Infra --> App

    classDef iface fill:#e8f0fe,stroke:#4a6fd1;
    classDef planned stroke-dasharray: 5 5,fill:#f5f5f5,color:#666;
    class ILS,IWQ,IWI,ILR,IWR,IFR,IWP,IDL iface;
    class RE planned;
```

**The dependency rule in one line:** `Controller → IService → IRepository ← DapperRepository`.
The controller only knows the service interface; the service only knows the repository interface;
the Dapper class in Infrastructure implements that interface. `Program.cs` (Api and Worker) is the
only place that connects interface to implementation (`AddApplication()`, `AddInfrastructure()`).

**Project references (enforced by the .csproj files):**

| Project | References |
|---|---|
| Domain | nothing |
| Application | Domain |
| Infrastructure | Application, Domain |
| Api | Application, Infrastructure (only for DI registration and `DatabaseErrors`) |
| Worker | Application, Infrastructure |
