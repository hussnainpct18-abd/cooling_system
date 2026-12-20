# 6. Cross-cutting topics

[← Index](../project-guide.md)

These are ideas that are used everywhere, not in one module.

## JWT (the wristband)
- **Issued by:** `Infra/Auth/JwtTokenIssuer.cs`. It uses HS256 (HMAC-SHA256) with `Jwt:SigningKey`.
  - The key is empty in `appsettings.json`. It comes from user-secrets or the environment.
  - `Program.cs:29-31` reads the Jwt options at startup, so a bad configuration fails at once.
- **Claims:** `sub` (user id), `unique_name`, `name`, `role`.
- **Checked by:** `Api/Auth/AuthSetup.cs`. It checks the issuer, audience, signature and lifetime, with a 30 s clock skew.
  - `MapInboundClaims = false` (L32) keeps the claim names short.
  - `RoleClaimType` is set to the issuer's role claim (L44), so `[Authorize(Roles=…)]` works.
- **Frontend:**
  - `fe/auth/jwt.ts` decodes name, role and expiry. This is for display only; the server always re-checks.
  - The token is stored in memory plus `sessionStorage['coldwatch.session']` (`fe/auth/session.ts:18`). It is never put in a URL or a log.
- **Analogy:** a stamped wristband. Anyone can read it, but nobody can fake the stamp without the secret stamp machine.

## Role enforcement (two layers)
1. **Backend (the real lock):**
   - `[Authorize(Roles = …)]` on actions or whole classes (see [section 8](08-endpoint-catalog.md)).
   - A fallback policy that requires a logged-in user (`AuthSetup.cs:55`).
   - **Row-level** rules in services: `RoomAccess.GetAsync` (`App/Rooms/RoomAccess.cs:32-35`) limits operators to their assigned rooms.
2. **Frontend (hiding buttons only):**
   - `RequireRole` (`fe/auth/RequireRole.tsx`) on routes (`routes.tsx:141`, `:154`) and buttons;
   - inline `hasRole(…)` checks.
   - Removing the frontend checks would show buttons, but the server would still answer 403.

## ProblemDetails (one error format)
- Every error is RFC 7807 JSON: `{type,title,status,detail,instance,correlationId,…}`.
- Where it comes from:
  - `ApiControllerBase.ToProblem` maps a `ServiceResult`: 400 validation, 401, 403, 404, 409, 422.
  - `Api/ErrorHandling/GlobalExceptionHandler.cs` handles thrown exceptions:
    - 499 when the client cancelled (L50);
    - 400 / 404 / 409 / 422;
    - 503 with `Retry-After: 30` when the DB is down (L27, L71);
    - 500 with generic text.
  - `ProblemDetailsSetup.cs` adds the correlation id.
- **Frontend:** `fe/api/client.ts` turns it into an `ApiError` with `detail`, `correlationId`, `fieldErrors` and `retryAfter` (`client.test.ts`).

## Correlation id
- `CorrelationIdMiddleware` (`Api/Middleware/CorrelationIdMiddleware.cs`) reads the header `X-Correlation-Id` (L16). It reuses the id if it matches `^[A-Za-z0-9._:-]{1,64}$` (L58); otherwise it makes a new GUID.
- The id is put in the response header, the log scope and the ProblemDetails.
- CORS exposes it to the browser (`AuthSetup.cs`).
- The UI shows it as "Reference" in `ErrorState`, so a user can quote it and a developer can find the log line.

## Logging
- `RequestLoggingMiddleware` writes one line per request: `HTTP {Method} {Path} responded {StatusCode} in {DurationMs} ms` + correlation id + user.
- Services log key events with structured fields:
  - login success/failure, without the password (`AuthService.cs:49-55`);
  - run start and summary (`WeatherIngestionService.cs:75`, `AlertEvaluationService.cs:113-117`).
- Levels are set in `appsettings.json` → `Logging:LogLevel` (Polly is Error, HttpClient is Warning).

## Configuration and options validation
- Options classes:
  - `WeatherOptions` (`App/Weather/WeatherOptions.cs`);
  - `AlertOptions` (`ClearChecksToResolve`);
  - `JwtOptions`;
  - `DemoOptions` (in `Demo.cs`).
- Values come from `appsettings.json`, then `appsettings.Development.json`, then user-secrets / environment (`Weather__Provider=Fake`, README).
- `Program.cs:29-31` reads `.Value` early, so invalid options **stop the API at startup**. The Worker does the same for Weather.

## Time zones
- **Rule: store UTC, show local.**
  - All DB columns are `*_utc`, and MySQL runs at `+00:00` (`docker-compose.yml`).
  - Open-Meteo is asked for `timezone=GMT&timeformat=unixtime`.
- Each `locations.time_zone` is an IANA name, validated by `App/Common/TimeZoneValidation.cs`.
- Frontend `fe/lib/time.ts`:
  - `formatStamp` (L63);
  - `zonedTimeToUtc` (L127): a two-pass offset, safe for DST;
  - `localDayRangeToUtc` (L148): from local midnight to the next local midnight, end exclusive.
- `DatabaseMigrator` / connection string `DateTimeKind=Utc`: Dapper hands back UTC kinds.
- **Limit:** global screens use `locations[0].timeZone` (Issue I-19).
- **Analogy:** everyone writes the time in the logbook using one world clock. Each city's screen translates it to local time when you read it.

## Polly (resilience for Open-Meteo)
`Infra/Weather/WeatherHttpClientRegistration.cs` sets up the pipeline, from outside to inside:

| Layer | Setting | Line |
|---|---|---|
| Total timeout | 60 s (`TotalTimeoutSeconds`) | L47 |
| Retry | 3 tries, exponential + jitter, base 2 s, honours `Retry-After` | L53 |
| Circuit breaker | FailureRatio 0.5, min 5 calls, 60 s window, break 120 s | L73-78 |
| Attempt timeout | 10 s | L99 |

- Transient errors are: `HttpRequestException`, timeout, 5xx, 408, 429.
- Tested in `tests/StorageAlerts.Tests/Weather/WeatherResilienceTests.cs`.
- **Analogy:** when the phone line is busy you hang up, wait a bit and redial. After many failures in a row you stop calling for two minutes, so you don't annoy the weather office.

## DB locks {#db-locks}
1. **Named locks across processes:** `MySqlDistributedLock` (`Infra/Persistence/MySqlDistributedLock.cs`).
   - It runs `SELECT GET_LOCK(@Name, 0)` (L29) on its own connection, with a timeout of 0, so it does not wait: "busy" is answered at once.
   - It releases with `RELEASE_LOCK` (L62) when the `await using` ends.
   - Names: `weather_ingestion`, `alert_evaluation`. The second one is also taken by `RoomService.ApplyStatusAsync` (L293).
2. **Row locks inside a transaction:**
   - `SELECT id FROM rooms … FOR UPDATE` before a stock check (`StockRepository.cs:48`);
   - `SELECT state,row_version FROM alerts … FOR UPDATE` before acknowledge/resolve (`AlertRepository.cs:130`).
- **Analogy:** a "bathroom occupied" sign (named lock), and holding the cookie jar lid while you count the cookies (row lock).

## Dedup, escalation and auto-resolve
- **Dedup** happens in two places:
  - the code: `openAlerts` is a dictionary by `(RoomId, Family)` (`AlertEvaluationService.cs:130`);
  - the database: generated `open_key` + UNIQUE (`0010_create_alerts.sql:33-36`).
  - So there is at most one unresolved alert per room per family, and repeated findings only bump `occurrence_count`. This is how alert storms are prevented.
- **Escalation:** only upward (Warning → Critical). It re-opens an Acknowledged alert (`EscalateSql` sets `state='Open'`, `AlertRepository.cs:101-113`).
- **Auto-resolve:** after `ClearChecksToResolve` (3) runs in a row with no finding (`AlertLifecycle.cs:44-46`).
  - Stale weather never counts as clear (`Unknown → None`, L32-35).
  - A forecast-only alert resolves as `ForecastDidNotOccur`.

## `row_version` (optimistic concurrency)
- `alerts.row_version` is incremented by acknowledge, resolve, escalate, auto-resolve and room status changes. **Repeat does not** increment it.
- The frontend sends `expectedVersion`. If someone else changed the alert meanwhile → 409, and the UI rolls back and reloads (`alertDetail.ts:72`, `:99`).
- The check is **optional**: without `expectedVersion` there is no check (`AlertRepository.cs:362`).

## `changedSinceUtc` polling
- Server: `serverTimeUtc = now − 5 s` is taken **before** the query (`AlertService.cs:27`, `:70`). Anything saved during the query is therefore picked up by the next poll. The overlap can return a row twice, which is harmless because `mergeAlerts` replaces by id.
- Client: `useAlertPolling.ts` keeps a cursor, polls every 60 s, and uses `pageSize: 200` (Issue I-07).

## URL state
- `fe/lib/useUrlState.ts:19`: page filters live in the query string.
  - Defaults are left out of the URL.
  - Arrays use repeated keys.
  - `set(patch, {replace})` chooses push or replace.
- Used by AlertsPage, ReadingsPage, FetchRunsPage, MovementHistory and others. A link therefore reproduces the exact view (the "copy link" button on an alert).

## Seeding and demo accounts
- `Infra/Persistence/DemoDataSeeder.cs` runs only when not Production and `Seed:DemoData=true` (`Program.cs:36-40`, `appsettings.Development.json`).
- Users (L36-39): `admin` (Administrator), `manager` (RegionalManager), `operator1`, `operator2` (RoomOperator).
- operator1 → KHI-01, KHI-02 (L69). operator2 has no rooms on purpose.
- The demo password is set in `Seed:DemoPassword` in the Development settings. The README documents it for local use only.
- The seeder is idempotent: it skips rows that already exist (L138, L200).

## Tests
| Suite | Where | Count (counted in source) |
|---|---|---|
| Backend xUnit | `tests/StorageAlerts.Tests/` (14 test files + `TestData/TestRules.cs`) | 72 test methods, 82 cases with theories |
| Frontend Vitest + MSW | `frontend/src/**/*.test.ts(x)` | 78 tests in 17 files |
| E2E Playwright | `frontend/e2e/smoke.spec.ts` (4), `a11y.spec.ts` (10 pages, axe WCAG 2.1 AA), `screenshots.spec.ts` | runs against the real API + DB |

**Not tested** (from the scan):
- `useAlertPolling` / `notifyCriticals`;
- `AuthProvider` expiry;
- `RequireAuth`;
- the master-data and admin tabs;
- repositories against a real MySQL (there are no DB integration tests).
