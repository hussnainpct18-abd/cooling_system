# Application architecture (layers and main classes)

Arrows point in the **dependency direction** ("uses / knows about"). Interfaces live in Application;
Infrastructure implements them (dashed arrow = implements). Domain depends on nothing.
To keep the picture readable, one box stands for a group of classes of the same kind.

Editable picture: [`application-architecture.drawio`](application-architecture.drawio) · PNG: [`png/application-architecture.png`](png/application-architecture.png)

```mermaid
flowchart TB
    subgraph Api["StorageAlerts.Api"]
        CTRL["Controllers: Auth, Locations, Weather,<br/>Rooms, Products, Alerts, AlertRules, Users, Demo"]
        ACB["ApiControllerBase<br/>ServiceResult → ProblemDetails, CurrentActor"]
        MWS["GlobalExceptionHandler, CorrelationIdMiddleware,<br/>RequestLoggingMiddleware, ProblemDetailsSetup"]
    end

    subgraph Worker["StorageAlerts.Worker"]
        WFW["WeatherFetchWorker"]
    end

    subgraph App["StorageAlerts.Application"]
        ISVC(["IRoomService, IStockService, IProductService,<br/>IAlertService, IAlertRuleService, IUserService,<br/>ILocationService, IWeatherQueryService, IAuthService"])
        SVC["RoomService, StockService, ProductService,<br/>AlertService, AlertRuleService, UserService,<br/>LocationService, WeatherQueryService, AuthService"]
        WIS["WeatherIngestionService"]
        AES["AlertEvaluationService"]
        PURE["Pure logic (no I/O):<br/>RoomConditions (effective range, limits),<br/>AlertRules, AlertLifecycle, RoomAccess"]
        IREPO(["Repository interfaces:<br/>ILocation-, IRoom-, IRoomRequirement-, IProduct-,<br/>IStock-, IAlert-, IAlertRule-, IUser-, IWeather...Repository"])
        IEXT(["IWeatherProvider, IDistributedLock,<br/>IPasswordHasher, IAccessTokenIssuer"])
        VAL["FluentValidation validators,<br/>ServiceResult, Actor, options"]
    end

    subgraph Dom["StorageAlerts.Domain"]
        ENT["Entities: Location, Room, RoomRequirement, Product,<br/>StockMovement, Alert, AlertRule, User, WeatherReading, ...<br/>enums: RoomStatus, StockDirection, UserRole, ..."]
    end

    subgraph Infra["StorageAlerts.Infrastructure"]
        REPO["Dapper repositories (11)"]
        OMP["OpenMeteoWeatherProvider + Polly,<br/>FakeWeatherProvider"]
        MDL["MySqlDistributedLock"]
        AUTH["JwtTokenIssuer, AspNetPasswordHasher"]
        DBM["DatabaseMigrator (DbUp), DemoDataSeeder,<br/>DbConnectionFactory, health checks"]
    end

    CTRL --> ACB
    CTRL --> ISVC
    CTRL --> AES
    CTRL --> WIS
    WFW --> WIS
    SVC -. implements .-> ISVC
    SVC --> PURE
    SVC --> IREPO
    WIS --> IREPO
    WIS --> IEXT
    WIS -- "after every fetch" --> AES
    AES --> PURE
    AES --> IREPO
    AES --> IEXT
    App --> Dom

    REPO -. implements .-> IREPO
    OMP -. implements .-> IEXT
    MDL -. implements .-> IEXT
    AUTH -. implements .-> IEXT
    Infra --> App

    classDef iface fill:#e8f0fe,stroke:#4a6fd1;
    class ISVC,IREPO,IEXT iface;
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
