# Contribution statement

**Each member explains their own area in the viva.** Fill in one row per member. A member can own
several areas; list each area they built.

| Member name | Roll number | Areas built | Main folders/files | Key commits |
|---|---|---|---|---|
| _Name_ | _Roll no._ | | | |
| _Name_ | _Roll no._ | | | |
| _Name_ | _Roll no._ | | | |
| _Name_ | _Roll no._ | | | |

## Areas of this repository (copy the ones each member built into the table above)

| Area | Main folders/files |
|---|---|
| Database design & migrations | `src/StorageAlerts.Infrastructure/Scripts/0001`–`0018_*.sql`, `Persistence/DatabaseMigrator.cs`, `Persistence/DbConnectionFactory.cs`, `docker-compose.yml`, `.env.example` |
| Master data: locations | `Application/Locations/*`, `Domain/Entities/Location.cs`, `Infrastructure/Repositories/LocationRepository.cs`, `Api/Controllers/LocationsController.cs` |
| Master data: rooms and requirements | `Scripts/0007`, `0012`, `0013`, `0018`, `Domain/Entities/Room.cs`, `RoomRequirement.cs`, `Application/Rooms/*` (`RoomService`, `RoomConditions`, `RoomAccess`, DTOs, validators), `Infrastructure/Repositories/RoomRepository.cs`, `RoomRequirementRepository.cs`, `Api/Controllers/RoomsController.cs`, rooms in `DemoDataSeeder.cs` |
| Master data: products | `Scripts/0014_create_products.sql`, `Domain/Entities/Product.cs`, `Application/Products/*`, `Infrastructure/Repositories/ProductRepository.cs`, `Api/Controllers/ProductsController.cs`, products in `DemoDataSeeder.cs` |
| Stock movements | `Scripts/0015_create_stock_movements.sql`, `Domain/Entities/StockMovement.cs`, `Application/Stock/*`, `Infrastructure/Repositories/StockRepository.cs`, stock endpoints in `RoomsController.cs` |
| Administration: alert rules, users, room assignments | `Scripts/0016`, `0017`, `Application/Alerts/AlertRuleAdmin.cs`, `Infrastructure/Repositories/AlertRuleRepository.cs`, `Application/Users/*`, `Infrastructure/Repositories/UserRepository.cs`, `Api/Controllers/AlertRulesController.cs`, `UsersController.cs` |
| Auth & roles | `Application/Auth/*` (`AuthService`, DTOs, validator, interfaces), `Domain/Entities/User.cs`, `Domain/Enums/UserRole.cs`, `Infrastructure/Auth/*` (JWT issuer, password hasher, `JwtOptions`), `Infrastructure/Repositories/UserRepository.cs`, `Infrastructure/Persistence/DemoDataSeeder.cs`, `Scripts/0006_create_users.sql`, `Api/Auth/AuthSetup.cs`, `Api/Controllers/AuthController.cs`, `[Authorize]` on `LocationsController`/`WeatherController` |
| Weather ingestion & resilience | `Application/Weather/*`, `Domain/Entities/Weather*.cs`, `Domain/Enums/WeatherEnums.cs`, `Infrastructure/Weather/**` (Open-Meteo, Fake provider, Polly pipeline, freshness health check), `Infrastructure/Repositories/Weather*Repository.cs`, `Infrastructure/Persistence/MySqlDistributedLock.cs`, `Worker/WeatherFetchWorker.cs`, `Api/Controllers/WeatherController.cs` |
| Rule engine & alerts | `Scripts/0009`–`0011_*.sql`, `Domain/Enums/AlertEnums.cs`, `Domain/Entities/Alert*.cs`, `Application/Alerts/*` (`AlertRules`, `AlertLifecycle`, `AlertEvaluationService`, `AlertSnapshot`, `AlertOptions`), `Infrastructure/Repositories/Alert*Repository.cs`, the evaluation call in `Application/Weather/WeatherIngestionService.cs` |
| Alert API & demo simulator | `Application/Alerts/AlertService.cs`, `AlertDtos.cs`, `AlertValidators.cs`, `Application/Demo/Demo.cs`, `Scripts/0008_*.sql`, `Api/Controllers/AlertsController.cs`, `Api/Controllers/DemoController.cs` |
| Error handling & logging | `Api/ErrorHandling/*` (`GlobalExceptionHandler`, `ProblemDetailsSetup`), `Api/Middleware/*` (correlation id, request logging), `Api/Controllers/ApiControllerBase.cs`, `Application/Common/*` (`ServiceResult`, exceptions), `Infrastructure/Persistence/DatabaseErrors.cs`, `Api/Health/HealthResponseWriter.cs` |
| Frontend (Part 1) | `frontend/` — `src/api/*` (client, errors, query hooks, generated types), `src/auth/*`, `src/components/ui/*` + `src/styles/tokens.css` (design system), `src/components/layout/*` (shell, dock, top bar), `src/features/auth/*` (login), `src/features/overview/*` (globe, markers, city sheet, chart), `src/lib/*` (time, colour scales), `frontend/README.md` |
| Frontend (Part 2) | `frontend/src/features/alerts/*`, `frontend/src/features/weather/*`, new `src/components/ui/*` (DataTable, Pagination, Select, MultiSelect, DateRangePicker, SearchInput, FilterBar, KeyValueGrid, Timeline, AlertBadges, TextArea, FormDialog), `src/api/queries/{rooms,alerts,alertDetail,fetchRuns,evaluations,demo,weatherReadings}.ts`, `src/lib/useUrlState.ts`, `src/test/*` (MSW) |
| Frontend (Part 3) | `frontend/src/features/rooms/*`, `frontend/src/features/master-data/*`, `frontend/src/features/admin/*`, `src/api/queries/{rooms,products,admin,locations}.ts`, `src/components/ErrorBoundary.tsx`, `src/features/placeholders/*` (403, 404, API unreachable), `src/lib/{clientTable,forms,useOnOpen}.ts`, globe Alerts layer in `src/features/overview/*` |
| Browser tests & screenshots | `frontend/playwright.config.ts`, `frontend/e2e/*` (smoke, axe, screenshots), `docs/screenshots/*` |
| Documentation & diagrams | `README.md`, `docs/specification.md`, `docs/diagrams/*` (`.drawio`, `.md`, `png/`), `CONTRIBUTIONS.md` |
| Tests | `tests/StorageAlerts.Tests/**` (Locations, Weather, ErrorHandling, Auth, Alerts, Rooms, Stock, Users, `TestData/`); frontend `frontend/src/**/*.test.ts(x)` |

## Commit evidence

```bash
git shortlog -sne                        # commits per author (name + e-mail)
git log --author="name" --oneline        # one member's commits
git log --author="name" --stat           # ... with the files each commit changed
```

If one person appears under two names with the same e-mail (e.g. a full name and a username), add a
`.mailmap` file so `git shortlog` counts them together.
