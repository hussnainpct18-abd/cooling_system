# Contribution statement

**Each member explains their own area in the viva.** Fill in one row per member. A member can own
several areas; list each area they built. Areas marked *(not built)* have no code in the repository yet.

| Member name | Roll number | Areas built | Main folders/files | Key commits |
|---|---|---|---|---|
| _Name_ | _Roll no._ | | | |
| _Name_ | _Roll no._ | | | |
| _Name_ | _Roll no._ | | | |
| _Name_ | _Roll no._ | | | |

## Areas of this repository (copy the ones each member built into the table above)

| Area | Main folders/files |
|---|---|
| Database design & migrations | `src/StorageAlerts.Infrastructure/Scripts/0001`–`0005_*.sql`, `Persistence/DatabaseMigrator.cs`, `Persistence/DbConnectionFactory.cs`, `docker-compose.yml`, `.env.example` |
| Master data: locations | `Application/Locations/*`, `Domain/Entities/Location.cs`, `Infrastructure/Repositories/LocationRepository.cs`, `Api/Controllers/LocationsController.cs` |
| Master data: rooms, requirements, products *(not built)* | — |
| Stock movements *(not built)* | — |
| Auth & roles *(not built)* | — |
| Weather ingestion & resilience | `Application/Weather/*`, `Domain/Entities/Weather*.cs`, `Domain/Enums/WeatherEnums.cs`, `Infrastructure/Weather/**` (Open-Meteo, Fake provider, Polly pipeline, freshness health check), `Infrastructure/Repositories/Weather*Repository.cs`, `Infrastructure/Persistence/MySqlDistributedLock.cs`, `Worker/WeatherFetchWorker.cs`, `Api/Controllers/WeatherController.cs` |
| Rule engine & alerts *(not built)* | Hook only: `TODO(rule-engine)` in `Application/Weather/WeatherIngestionService.cs`; `Domain/Enums/AlertSeverity.cs` |
| Alert API *(not built)* | — |
| Error handling & logging | `Api/ErrorHandling/*` (`GlobalExceptionHandler`, `ProblemDetailsSetup`), `Api/Middleware/*` (correlation id, request logging), `Api/Controllers/ApiControllerBase.cs`, `Application/Common/*` (`ServiceResult`, exceptions), `Infrastructure/Persistence/DatabaseErrors.cs`, `Api/Health/HealthResponseWriter.cs` |
| Documentation & diagrams | `README.md`, `docs/specification.md`, `docs/diagrams/*` (`.drawio`, `.md`, `png/`), `CONTRIBUTIONS.md` |
| Tests | `tests/StorageAlerts.Tests/**` (Locations, Weather, ErrorHandling, `TestData/`) |

## Commit evidence

```bash
git shortlog -sne                        # commits per author (name + e-mail)
git log --author="name" --oneline        # one member's commits
git log --author="name" --stat           # ... with the files each commit changed
```

If one person appears under two names with the same e-mail (e.g. a full name and a username), add a
`.mailmap` file so `git shortlog` counts them together.
