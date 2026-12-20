# 5. Feature traces

[← Index](../project-guide.md)

**How to read this section.**
- The short names are the same as in section 4: `Api/`, `App/`, `Infra/`, `fe/`.
- Every trace follows the 10 steps:
  1. UI → 2. Hook → 3. HTTP → 4. Auth → 5. Controller → 6. Validation → 7. Service → 8. Repository → 9. Database → 10. Response
- "–" means the step does not apply.

**Shared error behaviour.** This applies to every trace, so it is not repeated each time.

| Status | Made by | What the frontend does |
|---|---|---|
| 400 | FluentValidation → `ServiceResult.Invalid` → `ValidationProblem` (`Api/Controllers/ApiControllerBase.cs`) | `applyServerErrors` puts each message under its field (`fe/lib/forms.ts`) |
| 401 | JWT handler (`Api/Auth/AuthSetup.cs`), or wrong login | `apiFetch` calls `onUnauthorized` → `endSession('expired')` → `/login?returnTo=…` (`fe/api/client.ts:73`, `fe/auth/AuthProvider.tsx:47`). A login 401 is shown on the form instead. |
| 403 | `[Authorize(Roles)]` or `RoomAccess` | Toast "permission" (`fe/api/client.ts`). The room page shows `ForbiddenPage`. |
| 404 | `ServiceResult.NotFound`, or a route constraint | `NotFoundPage` or an inline message |
| 409 | `ServiceResult.Conflict`, a unique key (`DuplicateEntityException`), or a lock being held | Toast or form message, per feature |
| 422 | `ServiceResult.BusinessRule` | Message shown next to the field |
| 500 | `GlobalExceptionHandler` (generic text; exception text only in Development) | `ErrorState` with a reference (correlation) id |
| 503 | DB down → `Retry-After: 30` (`GlobalExceptionHandler.cs:27`, `:71`) | `ErrorState`; queries retry twice (`fe/main.tsx`) |
| API down | `fetch` fails or the 20 s timeout passes (`fe/api/client.ts:13`) | `ApiError` of kind `network`/`timeout` → `ErrorState`, "Retry" |

---

### Feature: Log in
**Who:** anyone. **Trigger:** submit the form on `/login`.

**Path:**
1. **UI:** `fe/features/auth/LoginPage.tsx`. The zod `loginSchema` checks that the fields are not empty. `DemoAccounts.tsx` lists the demo users.
2. **Hook:** `useAuth().login` → `AuthProvider.login` (`fe/auth/AuthProvider.tsx:65`) → `login()` (`fe/api/queries/auth.ts:5`).
3. **HTTP:** `POST /api/auth/login` `{username,password}`, with `auth:false`, so no token is sent.
4. **Auth:** `[AllowAnonymous]` (`AuthController.cs:35`).
5. **Controller:** `AuthController.Login` (L41).
6. **Validation:** `LoginRequestValidator`.
7. **Service:** `AuthService.LoginAsync` (`App/Auth/AuthService.cs:38`):
   - finds the user by the trimmed username;
   - checks `IsActive` and the PBKDF2 hash;
   - `JwtTokenIssuer.Issue`.
8. **Repository:** `UserRepository.GetByUsernameAsync` (`GetByUsernameSql`, L18). No transaction.
9. **Database:** reads `users`.
10. **Response:** 200 `{token, tokenType:"Bearer", expiresAtUtc, user}`. The frontend saves it in memory and in `sessionStorage['coldwatch.session']`, then goes to a safe `returnTo` (`LoginPage.tsx:15-18`, `:51`).

**Errors:**
- 400: empty field.
- 401: the same text for every failure (`AuthService.cs:20`), shown on the form with its reference id.
- API down: `ErrorState` message.

**Explain like I'm 12:** you show your name and secret word at the gate. The guard checks his list, then gives you a stamped wristband that is good for one hour.

```mermaid
sequenceDiagram
  actor U as User
  participant LP as LoginPage.tsx
  participant AP as AuthProvider
  participant API as AuthController
  participant S as AuthService
  participant R as UserRepository
  participant DB as MySQL
  U->>LP: username + password
  LP->>LP: zod loginSchema
  LP->>AP: login(u, p)
  AP->>API: POST /api/auth/login (no token)
  API->>S: LoginAsync
  S->>R: GetByUsernameAsync
  R->>DB: SELECT … FROM users WHERE username=@Username
  DB-->>R: row
  S->>S: IsActive? Verify hash?
  alt ok
    S-->>API: token (JwtTokenIssuer)
    API-->>AP: 200 {token, user}
    AP->>AP: save to sessionStorage, set expiry timer
    AP-->>LP: navigate(returnTo)
  else bad
    API-->>LP: 401 "invalid username or password"
  end
```

---

### Feature: Session ends (logout, expiry, 401)
**Who:** any user. **Trigger:** "Sign out" in `UserMenu.tsx`, the token expiry timer, or any 401 from the API.

**Path:**
1. **UI:** `fe/components/layout/UserMenu.tsx` → `logout('manual')`.
2. **Hook:** `AuthProvider.endSession`:
   - clears the session and `queryClient.clear()` (L30);
   - navigates to `/login?returnTo=…`.
   - The expiry timer is `window.setTimeout(…endSession('expired'))` (L61).
3–9. **HTTP to Database:** – (no server call; the server has no session).
10. **Response:** the login page.

**Errors:** none.

**Explain like I'm 12:** you cut off your wristband yourself, or it falls off by itself after an hour. Either way you go back to the gate.

---

### Feature: View the overview (globe / map / list)
**Who:** any user. **Trigger:** open `/`.

**Path:**
1. **UI:** `fe/features/overview/OverviewPage.tsx`. It uses `GlobeView` (WebGL), `Map2D` (fallback) or `CityList`; plus `KpiChips` and `FetchRunStrip`.
2. **Hooks:**
   - `useLocations` (L34);
   - `useLatestWeatherForLocations` (L36): one query per city, refetched every 5 min;
   - `useRooms` (L48);
   - `useAlertSummary` (in AppShell, refetched every 60 s);
   - `useFetchRuns(1)`.
3. **HTTP:**
   - `GET /api/locations`;
   - `GET /api/locations/{id}/weather/latest` × N;
   - `GET /api/rooms`;
   - `GET /api/alerts/summary`;
   - `GET /api/weather/fetch-runs?pageSize=1`.
4. **Auth:** any authenticated user (fallback policy).
5. **Controller:** `LocationsController.GetAll`, `WeatherController` (L52), `RoomsController` (L33), `AlertsController` (L49), `WeatherController` (L64).
6. **Validation:** paging validator for fetch runs.
7. **Service:** `LocationService.GetAllAsync`, `WeatherQueryService`, `RoomService`, `AlertService.GetSummaryAsync` (L107).
8. **Repository:** `LocationRepository`, `WeatherReadingRepository` (latest observation + latest forecast batch), `RoomRepository.SearchAsync`, `AlertRepository.GetSummaryAsync` (L321). Plain SELECTs.
9. **Database:** `locations`, `weather_readings`, `weather_fetch_attempts`, `rooms`, `alerts`, `weather_fetch_runs`.
10. **Response:** JSON. `cityData.ts` turns it into markers with text ("41°C", "STALE", "NO DATA").

**Errors:**
- One city's weather fails → that marker says "NO DATA". Other cities still show.
- Locations fail → `ErrorState`.

**Explain like I'm 12:** it's a spinning globe with a sticker on every city. Each sticker says how hot it is there, and goes red if a fridge is in trouble.

```mermaid
sequenceDiagram
  actor U as User
  participant OP as OverviewPage
  participant Q as TanStack Query
  participant API as API
  participant DB as MySQL
  U->>OP: open /
  OP->>Q: useLocations()
  Q->>API: GET /api/locations
  API->>DB: SELECT locations WHERE is_active
  API-->>Q: [4 cities]
  par one per city
    OP->>Q: useLatestWeatherForLocations(ids)
    Q->>API: GET /api/locations/{id}/weather/latest
    API->>DB: latest observation + latest forecast batch
    API-->>Q: {observation, forecast[], isStale}
  and
    Q->>API: GET /api/alerts/summary
    API-->>Q: counts per city + serverTimeUtc
  end
  OP->>OP: cityData.ts → markers with text
  Note over Q: weather refetch every 5 min, summary every 60 s
```

---

### Feature: City sheet (forecast for one city)
**Who:** any user. **Trigger:** click a city marker or a list row.

**Path:**
1. **UI:** `fe/features/overview/CitySheet.tsx`. Its `ForecastChart` (Recharts, lazy) draws a dashed `heatLimitC` line when rooms exist.
2. **Hook:** reuses the cached latest-weather query. No new hook.
3–9. **HTTP to Database:** no new call. The data is already in the cache.
10. **Response:** a drawer with the observation, a day strip and a 48 h chart, with a `<details>` table fallback.

**Errors:** stale data shows a warning in the sheet.

**Explain like I'm 12:** you tap a city and a card slides out. It shows the weather for the next two days, and a red dotted line marks "too hot for our fridges".

---

### Feature: Scheduled weather fetch (background job)
**Who:** the Worker process (no user). **Trigger:** a `PeriodicTimer` every `Weather:IntervalMinutes` (60), plus one run at startup if `RunOnStartup` is true.

**Path (traced from the timer):**
1. **Timer:** `WeatherFetchWorker.ExecuteAsync`:
   - logs its settings (`src/StorageAlerts.Worker/WeatherFetchWorker.cs:36-37`);
   - if `RunOnStartup`, runs once (L41);
   - then `new PeriodicTimer(…IntervalMinutes)` (L46);
   - each tick makes a new DI scope and calls `RunAsync(Scheduled)`.
2. **Hook:** –.
3. **HTTP:** to Open-Meteo, `GET v1/forecast?latitude…&current=temperature_2m,relative_humidity_2m&hourly=…&forecast_days=3&timezone=GMT&timeformat=unixtime` (`Infra/Weather/OpenMeteo/OpenMeteoWeatherProvider.cs`).
4. **Auth:** – (Open-Meteo needs no key).
5. **Controller:** –.
6. **Validation:** `OpenMeteoParser` drops values outside −90..60 °C or 0..100 %.
7. **Service:** `WeatherIngestionService.RunAsync` (`App/Weather/WeatherIngestionService.cs:58`):
   1. `TryAcquireAsync("weather_ingestion")` (L61). If it is held → a `Skipped` run.
   2. Insert a `Running` run.
   3. Load the active locations.
   4. `Parallel.ForEachAsync`, max 4 (L137). Each city: call the provider through the **Polly** pipeline, then store its readings and its attempt.
   5. Final status: Succeeded / PartialFailure / Failed.
   6. `EvaluateAsync(AfterFetch, run.Id)` (L109).
8. **Repository:**
   - `MySqlDistributedLock` (`SELECT GET_LOCK(@Name, 0)`, `Infra/Persistence/MySqlDistributedLock.cs:29`, `RELEASE_LOCK` L62, on its own dedicated connection);
   - `WeatherFetchRunRepository` (insert/update run, insert attempt);
   - `WeatherReadingRepository` (`INSERT IGNORE`, in a transaction per city, L26, L97).
9. **Database:** writes `weather_fetch_runs`, `weather_fetch_attempts`, `weather_readings`.
10. **Response:** a log line `"Weather run {RunId} ({Trigger}) started."` and a summary log.

**Errors:**
- Open-Meteo 5xx/408/429/timeout → retry up to 3 times (exponential + jitter, honours `Retry-After`) within a 60 s total budget. Each attempt has a 10 s timeout.
- If ≥ 50 % of ≥ 5 calls fail within 60 s, the circuit opens for 120 s (`Infra/Weather/WeatherHttpClientRegistration.cs:47-99`).
- A failed city → its attempt has `succeeded=0` and an `error_message`; the run is PartialFailure.
- DB missing tables → the Worker logs a hint to start the API first, so it migrates.

**Explain like I'm 12:** an alarm clock rings every hour. A robot then phones the weather office once for each city, four calls at a time. If the line is busy it waits and tries again. It writes every answer in the notebook, then calls the referee to check the fridges.

```mermaid
sequenceDiagram
  participant T as PeriodicTimer (Worker)
  participant WI as WeatherIngestionService
  participant L as MySqlDistributedLock
  participant P as OpenMeteoWeatherProvider + Polly
  participant OM as Open-Meteo
  participant R as Fetch/Reading repos
  participant E as AlertEvaluationService
  T->>WI: RunAsync(Scheduled)
  WI->>L: GET_LOCK('weather_ingestion', 0)
  alt lock held
    WI->>R: insert run status=Skipped
  else got lock
    WI->>R: insert run status=Running
    loop each active city (max 4 parallel)
      WI->>P: GetAsync(city)
      P->>OM: GET v1/forecast (attempt timeout 10 s)
      alt 5xx / 429 / timeout
        P->>OM: retry (≤3, backoff+jitter)
      end
      OM-->>P: current + hourly
      P-->>WI: readings (parsed, bad values dropped)
      WI->>R: INSERT IGNORE readings + attempt (tx per city)
    end
    WI->>R: update run Succeeded / PartialFailure / Failed
    WI->>E: EvaluateAsync(AfterFetch, runId)
    WI->>L: RELEASE_LOCK
  end
```

---

### Feature: Manual "Fetch weather now"
**Who:** Administrator. **Trigger:** the button in `fe/features/overview/FetchRunStrip.tsx` (inside `RequireRole ['Administrator']`), after a ConfirmDialog.

**Path:**
1. **UI:** FetchRunStrip.
2. **Hook:** `useTriggerFetchRun` (`fe/api/queries/weather.ts:39`).
3. **HTTP:** `POST /api/weather/fetch-runs`.
4. **Auth:** `[Authorize(Roles = Administrator)]` (`WeatherController.cs:98`).
5. **Controller:** `WeatherController.TriggerFetchRun`. It passes `CancellationToken.None`, so the run finishes even if the tab closes.
6. **Validation:** –.
7. **Service:** the same `RunAsync(Manual)` as the scheduled job.
8. **Repository:** same.
9. **Database:** same.
10. **Response:** `202 Accepted` + `Location` + the run summary. If the lock was held: `409` "A weather run is already in progress…" (the skipped run is still recorded).

**Errors:**
- 403 for non-admins (the button is hidden anyway).
- 409 → toast "A run is already in progress".

**Explain like I'm 12:** the boss presses "check the weather now" instead of waiting for the hourly alarm.

---

### Feature: Rule evaluation (background job, after each fetch)
**Who:** the system. **Trigger:** the end of `WeatherIngestionService.RunAsync`, `DemoService.SimulateAsync`, or the manual button.

**Path:**
1. **UI:** –.
2. **Hook:** –.
3. **HTTP:** –.
4. **Auth:** –.
5. **Controller:** –.
6. **Validation:** –.
7. **Service:** `AlertEvaluationService.EvaluateAsync` (`App/Alerts/AlertEvaluationService.cs:79`):
   1. Lock `alert_evaluation` (L84). If it is held, the run is `Skipped`.
   2. Insert a `Running` run.
   3. `EvaluateAllRoomsAsync`: load rooms, requirements, stock, rules and unresolved alerts once (L126-130).
   4. For each room:
      - skip it if there is no requirement;
      - get the city's weather (cached per city, L146-150; stale if the last successful fetch is older than 360 min);
      - `RoomConditions.Calculate` → `AlertRules.Evaluate` → for each family `AlertLifecycle.Decide` → `ApplyAsync`.
   5. Save the counters and the status; log one summary line (L113-117).
8. **Repository:** `AlertRepository`:
   - `RaiseAsync`: transaction with alert + event;
   - `EscalateAsync`: transaction;
   - `RepeatAsync`;
   - `AddClearCheckAsync`;
   - `AutoResolveAsync`: transaction, `WHERE state <> 'Resolved'`.
9. **Database:**
   - reads `rooms`, `room_requirements`, `stock_movements`, `products`, `alert_rules`, `alerts`, `weather_readings`, `weather_fetch_attempts`;
   - writes `alert_evaluation_runs`, `alerts`, `alert_events`.
10. **Response:** an `EvaluationResult(run, changes[])` returned to the caller.

**Errors:**
- Any exception → the run becomes `Failed` with `error_summary`. Changes made before the failure **stay** (there is no run-wide transaction).
- A duplicate raise → `uq_alerts_open_key` stops a second open alert.

**Explain like I'm 12:** the referee walks past every fridge with a checklist. "Is it hotter outside than this fridge can handle? Will it be in the next 48 hours?" He writes a ticket only if there isn't already one for that problem.

```mermaid
sequenceDiagram
  participant C as Caller (ingestion / demo / admin)
  participant E as AlertEvaluationService
  participant L as GET_LOCK
  participant RC as RoomConditions
  participant AR as AlertRules
  participant LC as AlertLifecycle
  participant Repo as AlertRepository
  C->>E: EvaluateAsync(trigger, fetchRunId)
  E->>L: GET_LOCK('alert_evaluation', 0)
  alt held
    E-->>C: run Skipped
  else
    E->>E: load rooms, requirements, stock, rules, open alerts (once)
    loop each Active room with a requirement
      E->>E: LoadWeatherAsync(city) (cached per city)
      E->>RC: Calculate(room, requirement, stock)
      RC-->>E: effective min/max, heat/cold/humidity limits, conflicts
      E->>AR: Evaluate(room, conditions, weather, rules)
      AR-->>E: 5 FamilyResults (finding / none / unknown)
      loop each family
        E->>LC: Decide(result, openAlert, 3)
        LC-->>E: Raise | Escalate | Repeat | ClearCheck | AutoResolve | None
        E->>Repo: apply decision
      end
    end
    E->>E: complete run (counters, status)
    E-->>C: EvaluationResult(run, changes)
  end
```

---

### Feature: Alert raised, escalated, repeated or auto-resolved (lifecycle inside the evaluation)
**Who:** the system. **Trigger:** a decision from `AlertLifecycle.Decide` (`App/Alerts/AlertLifecycle.cs:30`).

**Path:**
1–6. –
7. **Service:** `AlertEvaluationService.ApplyAsync`:
   - **Raise:** builds an `Alert` with `snapshot_json` ("why it fired"), `forecast_only`, `expected_at_utc`, first/latest reading.
   - **Escalate:** goes from Warning to Critical.
   - **Repeat:** `occurrence_count + 1`, `last_seen`, `consecutive_clear_checks = 0`.
   - **ClearCheck:** `consecutive_clear_checks + 1`.
   - **AutoResolve:** at 3 clear checks. Reason `ForecastDidNotOccur` if the alert was forecast-only, otherwise `ConditionCleared` (L50).
8. **Repository** (`Infra/Repositories/AlertRepository.cs`):
   - `InsertAlertSql` L71 + `InsertEventSql` L83 in a transaction (L182-185);
   - `RepeatSql` L90 (no `row_version` bump);
   - `EscalateSql` L101-113: sets `severity`, `state='Open'`, `row_version+1`;
   - `ClearCheckSql` L115;
   - `AutoResolveSql` L121 + event, in a transaction (L250-254).
9. **Database:** `alerts`, `alert_events`.
10. **Response:** an `AlertChange` row in the run result. The frontend learns about it at the next poll.

**Errors:**
- A raise that collides with an existing open alert fails on the unique `open_key`. One can happen only if two runs overlap, and the lock prevents that.

**Explain like I'm 12:**
- First foul: the referee writes a ticket.
- Same foul again: he adds a tally mark, not a new ticket.
- Worse foul: he makes the ticket red.
- Three checks in a row with no foul: he tears up the ticket by himself.

```mermaid
sequenceDiagram
  participant E as AlertEvaluationService
  participant LC as AlertLifecycle
  participant DB as alerts / alert_events
  E->>LC: Decide(finding=HeatNear Warning, open=null)
  LC-->>E: Raise
  E->>DB: tx: INSERT alerts (state Open, open_key 'room:Heat') + INSERT event Raised
  Note over E,DB: next hour, observation now above limit
  E->>LC: Decide(finding=HeatAbove Critical, open=Warning)
  LC-->>E: Escalate
  E->>DB: tx: UPDATE severity=Critical, state='Open', row_version+1 + event Escalated
  Note over E,DB: next 3 hours: no finding
  E->>LC: Decide(none, open, clears=0/1/2)
  LC-->>E: ClearCheck, ClearCheck, AutoResolve
  E->>DB: tx: UPDATE state='Resolved', reason ConditionCleared (open_key → NULL) + event Resolved
```

---

### Feature: Run evaluation now (manual)
**Who:** Administrator. **Trigger:** the button on `fe/features/weather/EvaluationsPage.tsx` (`RequireRole`), or the one in `AlertRulesTab.tsx`.

**Path:**
1. **UI:** EvaluationsPage / AlertRulesTab.
2. **Hook:** `useRunEvaluation` (`fe/api/queries/evaluations.ts:25`).
3. **HTTP:** `POST /api/alerts/evaluations`.
4. **Auth:** Admin (`AlertsController.cs:133`).
5. **Controller:** `RunEvaluation`, with `CancellationToken.None`.
6. **Validation:** –.
7. **Service:** `EvaluateAsync(Manual, null)`.
8. **Repository:** as in the rule evaluation trace.
9. **Database:** as in the rule evaluation trace.
10. **Response:** 202 + `EvaluationResult`. The UI calls `requestAlertPoll()` so the list updates now.

**Errors:** 409 if it is already running → warning toast.

**Explain like I'm 12:** the boss tells the referee "check every fridge right now".

---

### Feature: Alerts list with filters
**Who:** any user (not scoped to rooms; see Issue I-02). **Trigger:** open `/alerts`, or change a filter.

**Path:**
1. **UI:** `fe/features/alerts/AlertsPage.tsx`, `AlertFilters.tsx`, `AlertList.tsx`. State lives in the URL via `useUrlState(ALERT_URL_DEFAULTS)` (L26). Default: Open + Acknowledged, newest first, 50 per page.
2. **Hook:** `useAlertList(params)` (`fe/api/queries/alerts.ts:51`, `staleTime: Infinity`, L57) and `useAlertSummary`.
3. **HTTP:** `GET /api/alerts?state=…&severity=…&family=…&locationId=…&roomId=…&raisedFromUtc=…&raisedToUtc=…&search=…&sort=…&page=…&pageSize=…`.
4. **Auth:** any user.
5. **Controller:** `AlertsController` L37 → `SearchAsync(query)` (L43). No actor is passed.
6. **Validation:** `AlertQuery` validator (page size ≤ 200, `PagedQuery`).
7. **Service:** `AlertService.SearchAsync` (`App/Alerts/AlertService.cs:61`). It takes `serverTime = now − 5 s` **before** the query (L70).
8. **Repository:** `AlertRepository.SearchAsync` (L267): `QueryMultiple`, one page plus `CountSql` (L65).
9. **Database:** reads `alerts`, joined with `rooms` and `locations`.
10. **Response:** `{items, totalCount, page, pageSize, totalPages, serverTimeUtc}`.

**Errors:**
- 400 on a bad filter.
- The "Raised" day range uses the chosen city's zone, otherwise the first location's zone (Issue I-19).

**Explain like I'm 12:** a big list of all the tickets. You can filter it like a music app: "only red ones", "only Karachi".

---

### Feature: Live alert updates and Critical toasts (polling)
**Who:** any logged-in user. **Trigger:** every 60 s while the tab is visible; also when the tab becomes visible, and on `requestAlertPoll()`.

**Path:**
1. **UI:** `AppShell` mounts `useAlertPolling(Boolean(user))`.
2. **Hook:** `fe/features/alerts/useAlertPolling.ts`:
   - `POLL_INTERVAL_MS = 60_000` (L11);
   - skip if a poll is running or the tab is hidden (L56);
   - the cursor starts from the summary's `serverTimeUtc`.
3. **HTTP:** `GET /api/alerts?changedSinceUtc=<cursor>&pageSize=200&page=1` (L64), with no other filters.
4. **Auth:** any user.
5. **Controller:** as in the list trace.
6. **Validation:** as in the list trace.
7. **Service:** as in the list trace, but with a `changedSinceUtc` filter on `updated_at_utc` (index `ix_alerts_updated`).
8. **Repository:** as in the list trace.
9. **Database:** as in the list trace.
10. **Response:** the changed alerts plus a new `serverTimeUtc`, which becomes the next cursor. Then:
    - `notifyCriticals` → `toast.error("Critical: …")` with "View" (L138);
    - `mergeAlerts` into every cached list (`mergeAlerts.ts:51`);
    - invalidate the changed details and the summary.

**Errors:** swallowed silently. The next tick tries again.

**Explain like I'm 12:** every minute the app asks "anything new since last time?". If a red ticket appeared, a red banner pops up. The 5 s overlap makes sure nothing slips through the gap between two checks.

---

### Feature: Alert detail ("why it fired")
**Who:** any user. **Trigger:** click a row (split view at ≥ 1024 px, otherwise a sheet), or open `/alerts/:id`.

**Path:**
1. **UI:** `AlertDetailPanel.tsx`, `WhyItFired.tsx`, `ReadingCard.tsx`, `AlertTimeline.tsx`.
2. **Hook:** `useAlertDetail(id)` (`fe/api/queries/alertDetail.ts:10`).
3. **HTTP:** `GET /api/alerts/{id}`.
4. **Auth:** any user.
5. **Controller:** L59.
6. **Validation:** the route `{id:long}`.
7. **Service:** `AlertService.GetDetailAsync` (L85). 404 at L91.
8. **Repository:** `GetListItemAsync` (L297), `GetByIdAsync` (L305), `GetEventsAsync` (L312), plus the readings.
9. **Database:** `alerts`, `alert_events`, `users`, `weather_readings`.
10. **Response:** the alert plus its parsed snapshot, events (oldest first, "System" when `user_id` is NULL), readings, `rowVersion`.

**Errors:** 404 → `NotFoundPage`.

**Explain like I'm 12:** you open one ticket and read its full story: what the thermometer said, what the limit was, and who touched it when.

---

### Feature: Acknowledge an alert
**Who:** any role. **Trigger:** the Acknowledge button → `AcknowledgeDialog` (optional note).

**Path:**
1. **UI:** `AlertDetailPanel.tsx` → `AcknowledgeDialog.tsx` → `NoteDialog.tsx`.
2. **Hook:** `useAlertAction(id,'acknowledge')` (`alertDetail.ts:77`):
   - `onMutate` shows the new state at once (L89);
   - `onError` rolls back (L99).
3. **HTTP:** `POST /api/alerts/{id}/acknowledge` `{note, expectedVersion}` (L84-86).
4. **Auth:** any user.
5. **Controller:** `AlertsController` L76 → `AcknowledgeAsync(id, CurrentUserId, …)` (L85).
6. **Validation:** note ≤ 500 characters.
7. **Service:** `AlertService.AcknowledgeAsync` (L110) → `AfterActionAsync` (L154) maps the outcome.
8. **Repository:** `UserActionAsync` (`AlertRepository.cs:352`):
   - transaction;
   - `SELECT state,row_version … FOR UPDATE` (L130);
   - Resolved → AlreadyResolved;
   - version check only if `expectedVersion` is set;
   - `AcknowledgeSql` (L133, `row_version+1`) + event.
9. **Database:** `alerts`, `alert_events`.
10. **Response:** 200 + the new detail.

**Errors:**
- 404.
- 409 already resolved, or version mismatch → rollback and a toast; the detail is reloaded.
- 400 → the note field.

**Explain like I'm 12:** you put your hand up and say "I've seen it, I'm on it". The ticket turns from Open to Acknowledged, with your name on it.

```mermaid
sequenceDiagram
  actor U as Operator
  participant D as AcknowledgeDialog
  participant H as useAlertAction
  participant API as AlertsController
  participant S as AlertService
  participant R as AlertRepository
  participant DB as MySQL
  U->>D: note (optional) → OK
  D->>H: mutate({note})
  H->>H: onMutate: badge = Acknowledged (optimistic)
  H->>API: POST /api/alerts/42/acknowledge {note, expectedVersion: 3}
  API->>S: AcknowledgeAsync(42, userId, req)
  S->>R: AcknowledgeAsync
  R->>DB: BEGIN; SELECT state,row_version FROM alerts WHERE id=42 FOR UPDATE
  alt Resolved or version ≠ 3
    R-->>S: AlreadyResolved / VersionMismatch
    S-->>API: Conflict
    API-->>H: 409
    H->>H: onError: rollback + reload + toast
  else ok
    R->>DB: UPDATE state='Acknowledged', row_version+1; INSERT alert_events; COMMIT
    API-->>H: 200 detail
  end
```

---

### Feature: Resolve an alert
**Who:** RegionalManager, Administrator. **Trigger:** the Resolve button (inside `RequireRole`, `AlertDetailPanel.tsx:94`) → `ResolveDialog`, where a note is required.

**Path:**
1. **UI:** `ResolveDialog.tsx`, `noteSchemas.ts` (the note must not be blank).
2. **Hook:** `useAlertAction(id,'resolve')`, optimistic like acknowledge.
3. **HTTP:** `POST /api/alerts/{id}/resolve` `{note, expectedVersion}`.
4. **Auth:** `[Authorize(Roles = ManagerOrAdmin)]` (`AlertsController.cs:99`).
5. **Controller:** L109.
6. **Validation:** note required, ≤ 500 characters.
7. **Service:** `AlertService.ResolveAsync` (L125).
8. **Repository:** `ResolveAsync` (`AlertRepository.cs:340`) → `UserActionAsync` with `ResolveSql` (L138): state Resolved, reason Manual, `resolved_by`, `row_version+1`. `open_key` becomes NULL.
9. **Database:** `alerts`, `alert_events`.
10. **Response:** 200 + the detail; toast "Alert resolved".

**Errors:**
- 403 (operator) → rollback and close the dialog.
- 409 → rollback and explain.
- 400 empty note.

**Explain like I'm 12:** a manager signs the ticket "fixed, here's what we did" and files it away. If the problem comes back, a brand-new ticket is written.

```mermaid
sequenceDiagram
  actor M as Manager
  participant RD as ResolveDialog
  participant API as AlertsController
  participant R as AlertRepository
  participant DB as MySQL
  M->>RD: note "moved stock to KHI-01"
  RD->>RD: zod: note not blank
  RD->>API: POST /api/alerts/42/resolve {note, expectedVersion}
  API->>API: [Authorize(Roles=RegionalManager,Administrator)]
  API->>R: ResolveAsync
  R->>DB: BEGIN; SELECT … FOR UPDATE
  R->>DB: UPDATE state='Resolved', resolution_reason='Manual', resolved_by_user_id, row_version+1
  Note right of DB: open_key becomes NULL → a new alert may be raised later
  R->>DB: INSERT alert_events (Resolved, note); COMMIT
  API-->>RD: 200 → toast "Alert resolved"
```

---

### Feature: Rooms list
**Who:** any user. Operators see only their rooms. **Trigger:** open `/rooms`.

**Path:**
1. **UI:** `fe/features/rooms/RoomsPage.tsx`. Search, city and status are sent to the API; sort and paging happen on the client (`applyClientTable`).
2. **Hook:** `useRoomList(params)` (`fe/api/queries/rooms.ts:51`).
3. **HTTP:** `GET /api/rooms?search&locationId&status&includeInactive`.
4. **Auth:** any user.
5. **Controller:** `RoomsController` L33.
6. **Validation:** `RoomQuery`.
7. **Service:** `RoomService` + `RoomAccess.VisibleRoomIdsAsync` (`RoomAccess.cs:44`). An operator gets only their assigned ids.
8. **Repository:** `RoomRepository.SearchAsync(query, onlyIds)` (L92).
9. **Database:** `rooms`, `locations`, `user_room_assignments`, current `room_requirements`.
10. **Response:** a list of rooms with their current requirement and limits.

**Errors:** the empty-state text depends on the role.

**Explain like I'm 12:** a list of fridges. A worker only sees the fridges they look after.

---

### Feature: Room detail and conditions
**Who:** any user with access. **Trigger:** open `/rooms/:id`.

**Path:**
1. **UI:** `RoomDetailPage.tsx`, `ConditionsPanels.tsx`, `StockPanel.tsx`, `MovementHistory.tsx`.
2. **Hook:** `useRoom` (L59), `useRoomConditions` (L70), `useRoomStock` (L89), `useRoomMovements` (L106), `useProducts`.
3. **HTTP:** `GET /api/rooms/{id}`, `/conditions`, `/stock?asOfUtc`, `/stock-movements?…`.
4. **Auth:** any user. `RoomAccess.GetAsync` gives 403 for another operator's room (`RoomAccess.cs:32-35`).
5. **Controller:** `RoomsController` L44, L160, L173, L187.
6. **Validation:** query validators.
7. **Service:** `RoomService.GetConditionsAsync` (`RoomService.cs:379`) → `RoomConditions.Calculate` and `NextRisk` (`RoomConditions.cs:110`). `StockService.GetStockAsync` (`StockService.cs:48`).
8. **Repository:** `RoomRepository`, `RoomRequirementRepository.GetCurrentAsync`, `StockRepository` (SUM In−Out, HAVING > 0), `WeatherReadingRepository`.
9. **Database:** `rooms`, `room_requirements`, `stock_movements`, `products`, `weather_readings`.
10. **Response:** effective limits with formulas, stricter products, conflicts, next risk, stock list, movement page.

**Errors:** 404 → `NotFoundPage`; 403 → `ForbiddenPage`.

**Explain like I'm 12:** the fridge's own page. It shows "keep me between 2 and 8 °C", what is inside, and when the next hot hour is coming.

---

### Feature: Record stock IN
**Who:** any role (an operator only in their own rooms). **Trigger:** "Record movement" → `RecordMovementDialog`, direction In.

**Path:**
1. **UI:** `RecordMovementDialog.tsx`:
   - zod `movementSchema`;
   - a conflict preview via `useRoomConditions(id, withProductId)`;
   - the button says "Record anyway" when there is a conflict.
2. **Hook:** `useRecordMovement(roomId)` (`rooms.ts:126`), then `useRefreshRooms` invalidates rooms, products and alerts (L116-121).
3. **HTTP:** `POST /api/rooms/{id}/stock-movements` `{productId, direction:"In", quantity, reference}`.
4. **Auth:** any user + `RoomAccess`.
5. **Controller:** L205.
6. **Validation:** `StockValidators`: quantity > 0, ≤ 1e9, 3 decimals.
7. **Service:** `StockService.RecordAsync` (L94):
   - room is active (L112);
   - status is Active, for In (L119);
   - product exists and is active.
8. **Repository:** `StockRepository.RecordAsync` (L107): transaction, `SELECT id FROM rooms … FOR UPDATE` (L48, L112), then the insert.
9. **Database:** `stock_movements`.
10. **Response:** 201 + `{movement, stock}`; toast "Recorded 10 litre Milk in".

**Errors:**
- 422 if the room is not Active or deactivated.
- 400 if the product is inactive.
- 403 if it is not your room.

**Explain like I'm 12:** you write "+10 milk" on the fridge's sheet. The app warns you if milk and bananas need different temperatures.

---

### Feature: Record stock OUT
**Who:** any role (own rooms). **Trigger:** `RecordMovementDialog`, direction Out ("Take stock out").

**Path:**
1. **UI:** only products that are in stock are listed. zod refuses an amount larger than the stock shown.
2. **Hook:** `useRecordMovement`.
3. **HTTP:** `POST …/stock-movements` `{direction:"Out"}`.
4. **Auth:** as for stock In.
5. **Controller:** as for stock In.
6. **Validation:** as for stock In.
7. **Service:** `StockService.RecordAsync`. Out is allowed even when the room is in Maintenance or Offline.
8. **Repository:** in one transaction:
   - lock the room row;
   - compute the current stock of the product;
   - if it is less than the quantity → **rollback** (`StockRepository.cs:119`), not accepted;
   - otherwise insert.
9. **Database:** `stock_movements`.
10. **Response:** 201. Or **422** "Only X of Milk in room KHI-01. You cannot take out Y: stock can never go below zero." (`StockService.cs:146`).

**Errors:** 422 → the message goes under quantity and the stock is refetched.

**Explain like I'm 12:** you can't take 12 eggs out of a box that has 10. The fridge door is locked while one person counts, so two people can't both take the last eggs.

```mermaid
sequenceDiagram
  actor O as Operator
  participant RM as RecordMovementDialog
  participant API as RoomsController
  participant S as StockService
  participant R as StockRepository
  participant DB as MySQL
  O->>RM: Out, Milk, 4
  RM->>RM: zod: 4 ≤ stock shown
  RM->>API: POST /api/rooms/1/stock-movements
  API->>S: RecordAsync(1, req, actor)
  S->>S: validate; RoomAccess (assigned?); room active?
  S->>R: RecordAsync(movement)
  R->>DB: BEGIN; SELECT id FROM rooms WHERE id=1 FOR UPDATE
  R->>DB: SELECT SUM(In) − SUM(Out) for (room, product)
  alt stock < 4
    R->>DB: ROLLBACK
    S-->>API: BusinessRule "never below zero"
    API-->>RM: 422
  else
    R->>DB: INSERT stock_movements; COMMIT
    API-->>RM: 201 {movement, stock}
  end
```

---

### Feature: Stock "as of" and movement history
**Who:** any user with access. **Trigger:** change the date in `StockPanel`, or the filters in `MovementHistory`.

**Path:**
1. **UI:** `StockPanel.tsx` (a datetime-local in the room's zone → `asOfUtc`); `MovementHistory.tsx` (URL `mvPage`, `mvSize`, `mvProduct`, `mvDir`, `mvFrom`, `mvTo`).
2. **Hook:** `useRoomStock(id, asOfUtc)`, `useRoomMovements(id, params)`.
3. **HTTP:** `GET /api/rooms/{id}/stock?asOfUtc=…`; `GET /api/rooms/{id}/stock-movements?…`.
4–6. **Auth to Validation:** any user + `RoomAccess`.
7. **Service:** `StockService.GetStockAsync` (L48) and its history method.
8. **Repository:** `StockRepository`: `SUM` with `occurred_at_utc ≤ asOf`, and a paged SELECT.
9. **Database:** `stock_movements`, `products`.
10. **Response:** the stock lines and a page of movements.

**Errors:** 400 on a bad date range.

**Explain like I'm 12:** "what was in the fridge last Tuesday at noon?" The app adds up the sheet only to that moment.

---

### Feature: Add a room requirement
**Who:** Administrator. **Trigger:** `RequirementSheet` → "Add new requirement" (inside `RequireRole`) → `AddRequirementDialog`.

**Path:**
1. **UI:** `AddRequirementDialog.tsx`, zod `requirementSchema` (max > min). `effectiveFrom` is local time → UTC, or null for "now".
2. **Hook:** `useAddRequirement(roomId)` (`rooms.ts:141`).
3. **HTTP:** `POST /api/rooms/{id}/requirements` `{minTempC,maxTempC,minHumidityPct,maxHumidityPct,effectiveFromUtc}`.
4. **Auth:** Admin (`RoomsController.cs:137`).
5. **Controller:** L136.
6. **Validation:** `RoomValidators`: temperature −60..60, humidity 0..100, max > min.
7. **Service:** `RoomService.AddRequirementAsync` (L324):
   - room must exist and be active (404);
   - start ≥ now − 5 min (L341), otherwise 400 "cannot start in the past";
   - insert.
8. **Repository:** `RoomRequirementRepository.AddAsync` (L82). A unique key violation → `DuplicateEntityException`.
9. **Database:** `room_requirements`.
10. **Response:** 201 + the requirement with its status (Current / Upcoming / Past). Toast "Requirement scheduled" for a future one.

**Errors:**
- 409 "already has a requirement starting at exactly that time" → form message.
- 400 in the past.

**Explain like I'm 12:** you pin a new rule card on the fridge: "from Monday, keep me at −26 to −19 °C". You can't pin a card dated yesterday.

```mermaid
sequenceDiagram
  actor A as Admin
  participant D as AddRequirementDialog
  participant API as RoomsController
  participant S as RoomService
  participant R as RoomRequirementRepository
  participant DB as MySQL
  A->>D: −26..−19 °C, 0..90 %, from next year
  D->>D: zod: max > min; local → UTC
  D->>API: POST /api/rooms/2/requirements
  API->>API: [Authorize(Roles=Administrator)]
  API->>S: AddRequirementAsync
  S->>S: validator; room active?; from ≥ now − 5 min?
  S->>R: AddAsync
  R->>DB: INSERT room_requirements
  alt same (room_id, effective_from_utc)
    DB-->>R: duplicate key
    S-->>API: Conflict → 409
  else
    API-->>D: 201 {…, status: Upcoming}
  end
```

---

### Feature: Change room status (Active / Maintenance / Offline)
**Who:** Administrator. **Trigger:** "Change status" → `ChangeStatusDialog` (note ≤ 300 characters).

**Path:**
1. **UI:** `ChangeStatusDialog.tsx`.
2. **Hook:** `useChangeRoomStatus` (`rooms.ts:155`).
3. **HTTP:** `PUT /api/rooms/{id}/status` `{status, note}`.
4. **Auth:** Admin (L94).
5. **Controller:** L93.
6. **Validation:** the status validator.
7. **Service:** `RoomService.ApplyStatusAsync` (L290). It first takes the `alert_evaluation` lock (L293); if it is held → 409.
8. **Repository:** `RoomRepository.ChangeStatusAsync` (L158). In one transaction:
   - `StatusSql` (L65);
   - and, if not Active, `ResolveRoomAlertsSql` (L70-78): insert Resolved events, then resolve the alerts as `RoomNotOperational`.
9. **Database:** `rooms`, `alerts`, `alert_events`.
10. **Response:** 200 `{room, resolvedAlerts}`.

**Errors:** 409 "The rule engine is running right now. Try again in a few seconds."

**Explain like I'm 12:** you switch a fridge off for repair. Its tickets are filed as "fridge not in use", and the referee stops checking it.

---

### Feature: Create or edit a room
**Who:** Administrator. **Trigger:** "New room" (`TableToolbar`, `RequireRole`) or "Edit room" → `RoomFormDialog`.

**Path:**
1. **UI:** `RoomFormDialog.tsx`. Create needs the first requirement; edit does not.
2. **Hook:** `useSaveRoom(id?)` (`rooms.ts:170`).
3. **HTTP:** `POST /api/rooms` or `PUT /api/rooms/{id}`.
4. **Auth:** Admin (L56, L75).
5. **Controller:** L55, L74.
6. **Validation:** code regex, max 20; capacities 0–100; requirement ranges.
7. **Service:** `RoomService` create/update. The location must exist; the code must be unique (409).
8. **Repository:** `RoomRepository.CreateAsync`: transaction with the room + first requirement (L124-127). `UpdateAsync`: `WHERE id=@Id AND is_active=TRUE`.
9. **Database:** `rooms`, `room_requirements`.
10. **Response:** 201 + Location, or 200.

**Errors:** 409 duplicate code; 404 unknown location.

**Explain like I'm 12:** you add a new fridge to the list, and you must say its first rule card at the same time.

---

### Feature: Deactivate a room
**Who:** Administrator. **Trigger:** "Deactivate" in `RoomsTab.tsx`.

**Path:**
1. **UI:** RoomsTab, with a ConfirmDialog.
2. **Hook:** `useDeactivateRoom` (`rooms.ts:184`).
3. **HTTP:** `DELETE /api/rooms/{id}`.
4. **Auth:** Admin (L109).
5. **Controller:** L108.
6. **Validation:** –.
7. **Service:** `RoomService` deactivate (L282) → `ApplyStatusAsync` with `isActive=false`.
8. **Repository:** same as the status change.
9. **Database:** `rooms.is_active=0`, alerts resolved.
10. **Response:** **200** + `{room, resolvedAlerts}`. Other DELETEs return 204 (Issue I-16).

**Errors:** 409 if the engine is running.

**Explain like I'm 12:** the fridge is taken off the list. Its history stays.

---

### Feature: Manage locations
**Who:** Administrator writes; everyone reads. **Trigger:** `LocationsTab` buttons.

**Path:**
1. **UI:** `fe/features/master-data/LocationsTab.tsx` (a LocationFormDialog with a time-zone list and `PointPreview`).
2. **Hook:** `useLocations` / `useAllLocations(true)`, `useSaveLocation` (L26), `useDeactivateLocation` (L49).
3. **HTTP:** `GET /api/locations[?includeInactive=true]`, `POST`, `PUT /{id}`, `DELETE /{id}`.
4. **Auth:** writes and includeInactive need Admin (`LocationsController.cs:30-50`, `:77`, `:102`, `:121`).
5. **Controller:** `LocationsController`.
6. **Validation:** `LocationRequestValidators` + `TimeZoneValidation`.
7. **Service:** `LocationService`: duplicate → 409; has active rooms → 409 (L113, L153).
8. **Repository:** `LocationRepository` (INSERT L45, UPDATE L51/L63).
9. **Database:** `locations`.
10. **Response:** 200 / 201 / 204.

**Errors:** 409 duplicate or has rooms; 403 for a non-admin asking for inactive locations.

**Explain like I'm 12:** adding or removing a pin on the wall map. You can't remove a pin while fridges still stand there.

---

### Feature: Manage products
**Who:** Administrator writes; everyone reads. **Trigger:** `ProductsTab` buttons.

**Path:**
1. **UI:** `ProductsTab.tsx` (the "held in" column links to rooms).
2. **Hook:** `useProducts(includeInactive)`, `useSaveProduct`, `useDeactivateProduct` (`fe/api/queries/products.ts`).
3. **HTTP:** `GET /api/products[?includeInactive=true]`, `POST`, `PUT /{id}`, `DELETE /{id}`.
4. **Auth:** writes need Admin (L48, L67, L85). The GET has no role check for inactive products (Issue I-15).
5. **Controller:** `ProductsController`.
6. **Validation:** `ProductValidators`.
7. **Service:** `ProductService`: duplicate name → 409; deactivate while in stock → 409 (L99, L133).
8. **Repository:** `ProductRepository` (INSERT L20, UPDATE L27).
9. **Database:** `products`; reads `stock_movements`.
10. **Response:** 200 / 201 / 204.

**Errors:** 409.

**Explain like I'm 12:** adding a new kind of thing to keep cold, with its own "keep between" label.

---

### Feature: Weather "Cities" tab
**Who:** any user. **Trigger:** open `/weather`.

**Path:**
1. **UI:** `fe/features/weather/CitiesTab.tsx` → `CityWeatherCard`. The heat limit = the lowest `heatLimitC` of the city's rooms. `FetchRunStrip` also appears.
2. **Hook:** `useLocations`, `useLatestWeatherForLocations`, `useRooms`, `useFetchRuns`.
3–9. **HTTP to Database:** same as the overview.
10. **Response:** one card per city.

**Errors:** the card says "NO DATA" or shows stale.

**Explain like I'm 12:** the weather for every city as a row of cards.

---

### Feature: Weather readings table and chart
**Who:** any user. **Trigger:** open `/weather/readings`, change filters.

**Path:**
1. **UI:** `ReadingsPage.tsx` (URL state: `locationId`, `type`, `from`, `to`, `page`, `pageSize`) and `ReadingsChart` (lazy, only when one city is chosen).
2. **Hook:** `useWeatherReadings` (`fe/api/queries/weatherReadings.ts:17`).
3. **HTTP:** `GET /api/weather/readings?locationId&type&fromUtc&toUtc&page&pageSize`. `toUtc` = exclusive end − 1 ms.
4. **Auth:** any user.
5. **Controller:** `WeatherController` L32.
6. **Validation:** `WeatherReadingQueryValidator`.
7. **Service:** `WeatherQueryService`.
8. **Repository:** `WeatherReadingRepository` (`valid_at_utc <= @ToUtc`, inclusive).
9. **Database:** `weather_readings`.
10. **Response:** a paged list.

**Errors:** 400 → message.

**Explain like I'm 12:** the raw weather notebook, page by page.

---

### Feature: Fetch runs list and detail
**Who:** any user. **Trigger:** `/weather/runs`, `/weather/runs/:id`.

**Path:**
1. **UI:** `FetchRunsPage.tsx`, `FetchRunDetailPage.tsx` (a per-city attempts table, plus a link to the evaluation via `useEvaluationRuns(1,5,runId)`).
2. **Hook:** `useFetchRunPage` (`fetchRuns.ts:14`, polls 10 s while Running), `useFetchRun` (L25).
3. **HTTP:** `GET /api/weather/fetch-runs?page&pageSize`, `GET /api/weather/fetch-runs/{id}`.
4. **Auth:** any user.
5. **Controller:** `WeatherController` L64, L79.
6. **Validation:** paging.
7. **Service:** `WeatherQueryService`.
8. **Repository:** `WeatherFetchRunRepository`.
9. **Database:** `weather_fetch_runs`, `weather_fetch_attempts`.
10. **Response:** the run plus its attempts.

**Errors:** 404 → not found.

**Explain like I'm 12:** the delivery log. "At 14:00 we phoned 4 cities; Quetta didn't answer."

---

### Feature: Evaluation runs list
**Who:** any user. **Trigger:** `/weather/evaluations[?highlight=id]`.

**Path:**
1. **UI:** `EvaluationsPage.tsx`.
2. **Hook:** `useEvaluationRuns(page, pageSize, fetchRunId?)` (`evaluations.ts:7`).
3. **HTTP:** `GET /api/alerts/evaluations?page&pageSize[&fetchRunId]`.
4. **Auth:** any user.
5. **Controller:** `AlertsController` L117.
6. **Validation:** `EvaluationRunQuery`.
7. **Service:** `AlertService.GetEvaluationRunsAsync` (L139).
8. **Repository:** `AlertEvaluationRunRepository`.
9. **Database:** `alert_evaluation_runs`.
10. **Response:** a paged list with counters.

**Errors:** 400.

**Explain like I'm 12:** the referee's logbook. "14:01, checked 5 fridges, wrote 1 new ticket."

---

### Feature: Simulate a heatwave (demo)
**Who:** Administrator, when `Demo:Enabled` is true. **Trigger:** `/weather/simulate`: pick a preset ("Karachi heatwave 41 °C") or type values, then send.

**Path:**
1. **UI:** `SimulatePage.tsx`:
   - `useDemoStatus(true)`; if the demo is off → `NotBuiltPage`;
   - zod: temperature −60..60, humidity 0..100;
   - `validAt` local → `zonedTimeToUtc`.
2. **Hook:** `useSimulateWeather` (`fe/api/queries/demo.ts:29`).
3. **HTTP:** `POST /api/demo/weather-readings` `{locationId, readingType, temperatureC, humidityPct, validAtUtc}`.
4. **Auth:** Admin (`DemoController.cs:48`). The controller returns 404 if the demo is disabled.
5. **Controller:** `DemoController`.
6. **Validation:** the `SimulateWeatherRequest` validator.
7. **Service:** `DemoService.SimulateAsync` (`App/Demo/Demo.cs:95`):
   - location exists (404, L106);
   - create a finished `Simulated` run;
   - `AddReadingAsync` with `source='simulation'`;
   - add a successful attempt;
   - `EvaluateAsync(Simulation, run.Id)`.
8. **Repository:** `WeatherFetchRunRepository`, `WeatherReadingRepository` (plain INSERT, L34), then the rule engine's repositories.
9. **Database:** `weather_fetch_runs`, `weather_readings`, `weather_fetch_attempts`, `alert_evaluation_runs`, `alerts`, `alert_events`.
10. **Response:** 200 `{fetchRunId, readingId, evaluationRun, changes}`. The UI calls `requestAlertPoll()`, so a Critical toast appears within seconds.

**Errors:**
- 400 → field errors.
- 404 → the tab is hidden (demo off).
- 409 cannot happen here (no ingestion lock). If the evaluation lock is held, the evaluation is `Skipped`.

**Explain like I'm 12:** a fire drill. You tell the system "pretend it's 41 °C in Karachi right now" and watch the alarms go off.

```mermaid
sequenceDiagram
  actor A as Admin
  participant SP as SimulatePage
  participant API as DemoController
  participant DS as DemoService
  participant DB as MySQL
  participant E as AlertEvaluationService
  participant P as useAlertPolling
  A->>SP: preset "Karachi heatwave 41°C"
  SP->>API: POST /api/demo/weather-readings
  API->>API: Demo:Enabled? [Authorize Administrator]
  API->>DS: SimulateAsync(req)
  DS->>DB: INSERT weather_fetch_runs (Simulated, Succeeded)
  DS->>DB: INSERT weather_readings (source='simulation', fetched_at=now)
  DS->>DB: INSERT weather_fetch_attempts (succeeded)
  DS->>E: EvaluateAsync(Simulation, runId)
  E->>DB: KHI rooms: HeatAbove → Raise/Escalate Critical
  E-->>DS: run + changes
  API-->>SP: 200 {changes}
  SP->>P: requestAlertPoll()
  P->>P: GET /api/alerts?changedSinceUtc → toast "Critical: KHI-02 …"
```

---

### Feature: Edit an alert rule
**Who:** Administrator. **Trigger:** `/admin` → `AlertRulesTab` → RuleDialog.

**Path:**
1. **UI:** `AlertRulesTab.tsx`. Client checks: margin 0–30, lookahead an integer 1–168.
2. **Hook:** `useAlertRules`, `useUpdateAlertRule(code)` (`fe/api/queries/admin.ts:16`).
3. **HTTP:** `PUT /api/alert-rules/{code}` `{isActive, severity, margin, lookaheadHours}`.
4. **Auth:** Admin, class-level (`AlertRulesController.cs:13`).
5. **Controller:** L34.
6. **Validation:** `AlertRuleAdmin` (`AlertRuleAdmin.cs:96-110`): a margin only on Near rules, a lookahead only on forecast rules.
7. **Service:** `AlertRuleAdmin.UpdateAsync` (L80). Unknown code → 404 (L92).
8. **Repository:** `AlertRuleRepository` (UPDATE L21), with `updated_by` and `updated_at`.
9. **Database:** `alert_rules`.
10. **Response:** 200 + the rule. The change takes effect at the next evaluation.

**Errors:** 400 field errors; 404.

**Explain like I'm 12:** you turn the alarm's sensitivity knob, for example "warn me when it's within 3 degrees, not 2".

---

### Feature: Manage users (create, edit, reset password)
**Who:** Administrator. **Trigger:** `/admin/users` → `UsersTab` dialogs.

**Path:**
1. **UI:** `UsersTab.tsx` (RoomPicker of active rooms; `generatePassword`).
2. **Hook:** `useUsers`, `useCreateUser`, `useUpdateUser`, `useResetPassword` (`admin.ts:29-63`).
3. **HTTP:** `GET /api/users`, `POST /api/users`, `PUT /api/users/{id}`, `POST /api/users/{id}/reset-password`.
4. **Auth:** Admin, class-level (`UsersController.cs:13`).
5. **Controller:** `UsersController` L25, L34, L50, L67.
6. **Validation:** `UserValidators` (password ≥ 10 characters with a letter and a digit; username regex); unknown room ids → 400.
7. **Service:** `UserService`:
   - Create (L55): hash the password → insert → `ReplaceAssignmentsAsync` (a separate step);
   - Update (L98): self-protection check at L113-117 (422);
   - Reset (L134).
8. **Repository:** `UserRepository` (INSERT L22, UPDATE L28, `SetPasswordSql` L33, `ReplaceAssignmentsAsync` L126 in a transaction).
9. **Database:** `users`, `user_room_assignments`.
10. **Response:** 201 / 200 / 204.

**Errors:** 409 username taken; 422 if you try to demote or deactivate yourself.

**Explain like I'm 12:** the boss makes a new staff badge, says which fridges that person looks after, and can print a new password if they forget theirs.

---

### Feature: Health indicator
**Who:** anyone (anonymous). **Trigger:** `HealthDot` in the top bar, every 60 s.

**Path:**
1. **UI:** `fe/components/layout/HealthDot.tsx`. Its tooltip lists the checks.
2. **Hook:** `useHealth` (`fe/api/queries/health.ts:7`; `acceptStatuses: [503]`).
3. **HTTP:** `GET /health`.
4. **Auth:** `AllowAnonymous` (`Program.cs:67-68`).
5. **Controller:** – (a health-check endpoint, not a controller).
6. **Validation:** –.
7. **Service:** `MySqlHealthCheck`, `WeatherFreshnessHealthCheck`.
8. **Repository:** a small SELECT and the last fetch.
9. **Database:** `weather_fetch_runs` / `weather_fetch_attempts`.
10. **Response:** `{status, totalDurationMs, checks[{name,status,description,durationMs}]}` (`HealthResponseWriter.cs`), 200 or 503.

**Errors:** API down → the dot shows an error state.

**Explain like I'm 12:** a little green light. "Everything is plugged in and the weather is fresh."

---

### Feature: Startup migrations and demo seeding (background, API start)
**Who:** the API process. **Trigger:** `dotnet run` of the API.

**Path:**
1–6. –
7. **Service:**
   - `DatabaseMigrator.Migrate()` (`Program.cs:33`): up to 10 attempts, 3 s apart.
   - If not Production and `Seed:DemoData` is true: `DemoDataSeeder` (`Program.cs:36-40`).
8. **Repository:** DbUp runs the embedded `.sql` scripts in name order and records them in `schemaversions`. The seeder uses plain inserts.
9. **Database:**
   - all tables;
   - the seeder adds users `admin`, `manager`, `operator1`, `operator2`, 5 rooms (KHI-01, KHI-02, LHE-01, ISB-01, QTA-01) with requirements, and 3 products;
   - it assigns operator1 → KHI-01 and KHI-02.
10. **Response:** log lines.

**Errors:** the DB is not up after 10 tries → the API stops with an error.

**Explain like I'm 12:** before the shop opens, someone builds the shelves (tables) and, in practice mode, puts some pretend items on them.
