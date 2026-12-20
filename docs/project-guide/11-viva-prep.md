# 11. Viva prep per module

[← Index](../project-guide.md)

Each module has 5 questions with short answers you can say out loud. The file references are there so you can open the code if the examiner asks "show me".

## 4.1 Auth & Roles
1. **How does the API know who I am?** From the JWT in the `Authorization: Bearer` header. `AuthSetup` checks its signature, issuer, audience and expiry; `sub` gives the user id (`ApiControllerBase.cs:21`).
2. **Why the same error for a wrong user and a wrong password?** So an attacker cannot find out which usernames exist (`AuthService.cs:20`, `:47-52`).
3. **What breaks if we remove the fallback policy?** Every endpoint without `[Authorize]` becomes public, e.g. alert lists and stock (`AuthSetup.cs:55`).
4. **Why JWT and not server sessions? (why built this way)** The API and the Worker share no memory, and the frontend is a separate app. A signed token needs no session store and works for "other systems" too.
5. **Where is the token kept in the browser, and why?** In memory + `sessionStorage` (`session.ts:18`). It survives a refresh, but is wiped when the tab closes. It is not in `localStorage`, so it doesn't linger.

## 4.2 Locations
1. **Why store a time zone per city?** To show local time next to UTC. The data stays UTC.
2. **Why can't I delete Karachi?** Delete means deactivate, and it is refused while active rooms exist (409, `LocationService.cs:153`).
3. **What breaks if we remove locations?** No weather fetch (it loops over locations), no rooms (FK), no overview map.
4. **Why one weather call per location, not per room? (why built this way)** All rooms in one city share the same outside air. 20 calls instead of 200 (spec §8.6).
5. **How is a bad time zone refused?** `TimeZoneValidation` checks the IANA name → 400.

## 4.3 Storage Rooms
1. **Difference between `status` and `is_active`?** Status = running or not (Active/Maintenance/Offline). `is_active` = still in our list (soft delete).
2. **What happens to alerts when a room goes to Maintenance?** They are resolved as `RoomNotOperational` in the same transaction (`RoomRepository.cs:70-78`).
3. **Why does a status change take the rule-engine lock? (why built this way)** So an evaluation running at that moment cannot re-raise an alert just after we resolved it (`RoomService.cs:286-297`).
4. **What breaks if we remove cooling capacity?** The heat limit becomes just the room's max temperature, so alerts fire far too early (`RoomConditions.cs:92`).
5. **Why must a new room have a first requirement?** The rule engine skips rooms with no requirement. Creating both in one transaction means a room is never "invisible" to the engine.

## 4.4 Room Requirements
1. **Why can't I edit a requirement?** History is insert-only, so an old alert can always be explained with the rule that was valid then.
2. **Why the 5-minute grace?** "Now" from the browser may be a few seconds behind the server clock (`PastGrace`, `RoomService.cs:42`).
3. **How is the current requirement chosen?** The newest row with `effective_from_utc ≤ now` (`RoomRequirementRepository` `CurrentSql`).
4. **What breaks if we remove the unique key `(room_id, effective_from_utc)`?** Two requirements could start at the same moment, and "current" would be ambiguous.
5. **Why a separate table instead of columns on rooms? (why built this way)** To keep history and plan future changes. Migration 0013 moved the old columns into this table.

## 4.5 Products
1. **Why do products have their own ranges?** A room is only safe if it is safe for **every** product inside. The effective range is the intersection.
2. **What is a requirement conflict?** Two products (or a product and the room) need ranges that do not overlap, e.g. bananas 13–15 °C with milk 2–8 °C. This raises a Critical alert.
3. **Why can't I deactivate a product that is in stock?** The rooms holding it would lose its limits silently (409, `ProductService.cs:133`).
4. **What breaks if we remove products?** No stock, and no stricter limits; only the room requirement is used.
5. **Why are product ranges data and not code? (why built this way)** New products appear all the time; an admin adds them without a deploy.

## 4.6 Stock Movements
1. **Where is the stock column?** There isn't one. Stock = `SUM(In) − SUM(Out)` up to a time, a ledger.
2. **How do you stop two people taking the last item?** `SELECT … FOR UPDATE` on the room row inside the transaction (`StockRepository.cs:48`). The second request waits, then sees the new total.
3. **Why can I take stock out of a room in Maintenance but not put it in?** Emptying a broken room must be possible; filling it would put goods at risk (`StockService.cs:117-123`).
4. **What breaks if we remove the row lock?** Two concurrent Outs could both pass the check and push the stock below zero.
5. **Why a ledger and not a quantity column? (why built this way)** Full audit, "stock as of any time" for free, and no lost updates.

## 4.7 Weather Ingestion
1. **What happens if Open-Meteo is down?** Retry ×3 with backoff, a 10 s attempt timeout, a 60 s total; a circuit breaker after many failures. That city's attempt is marked failed, and the run is `PartialFailure` or `Failed`.
2. **Why does the Worker use a lock if it's the only process?** The API can also start a fetch (admin button), and you could run two Workers. `GET_LOCK` keeps it to one at a time.
3. **Why `INSERT IGNORE`?** The same reading arriving twice is harmless; the unique key drops it.
4. **What breaks if we remove the Worker?** No new weather. After 6 h every room gets StaleData alerts.
5. **Why a separate Worker process? (why built this way)** Slow third-party calls never block web requests, and the API can restart without missing the schedule (and the reverse).

## 4.8 Rule Engine
1. **What is the order of the rules?** Per family: observation Above → observation Near → forecast. The first match wins (`AlertRules.cs:99-129`).
2. **What does "stale" do?** Heat/Cold/Humidity become **Unknown**: no new alert, and no clear check. A StaleData alert is raised instead.
3. **How is the heat limit computed?** The effective max temperature (strictest of room + products) + the room's cooling capacity (`RoomConditions.cs:92`).
4. **What breaks if we remove `AlertLifecycle`?** Every run would insert a new alert, and alerts would never resolve by themselves: an alert storm.
5. **Why is the logic in code but the thresholds in a table? (why built this way)** The logic needs tests and review; the numbers need quick tuning by an admin.

## 4.9 Alerts
1. **What stops duplicate alerts?** The generated `open_key` with a UNIQUE index: one unresolved alert per room+family (`0010_create_alerts.sql:33-36`).
2. **What is `row_version` for?** Optimistic concurrency. If two people act at once, the second gets 409 instead of overwriting.
3. **Why does `serverTimeUtc` subtract 5 seconds?** So a change saved while the query runs is picked up next time. A duplicate is harmless; a miss is not.
4. **What breaks if we remove `alert_events`?** No audit trail of who acknowledged or resolved, and no timeline.
5. **Why can operators acknowledge but not resolve? (why built this way)** The person at the room confirms they've seen it. A manager decides it is really handled.

## 4.10 Alert Rules admin
1. **What can an admin change?** On/off, severity, margin (Near rules) and lookahead hours (forecast rules).
2. **When does a change take effect?** At the next evaluation; the rules are loaded at the start of each run.
3. **What breaks if we remove the margin/lookahead shape check?** Meaningless settings could be saved, e.g. a lookahead on an observation rule (`AlertRuleAdmin.cs:96-110`).
4. **Why are the codes fixed? (why built this way)** Each code matches a code path in `AlertRules.cs`; new rules need code and tests.
5. **What happens to open alerts if I switch a rule off?** They auto-resolve after 3 runs as `ConditionCleared` (see Issue I-06).

## 4.11 Users admin
1. **Why can't I remove my own admin role?** So the system cannot be left with no administrator by accident (`UserService.cs:113-117`).
2. **How are passwords stored?** As an ASP.NET Identity PBKDF2 hash with a salt (`AspNetPasswordHasher.cs`).
3. **What breaks if we remove `user_room_assignments`?** `RoomAccess` has no list of assigned rooms (`RoomAccess.cs:44` → `UserRepository.GetAssignedRoomIdsAsync`), so operator scoping for rooms and stock cannot work.
4. **Why a join table? (why built this way)** Many-to-many: rooms can have several operators.
5. **Is user creation atomic?** No. The user and their assignments are two steps (Issue I-14).

## 4.12 Demo Simulation
1. **Why does a simulation create a fetch run?** Every reading must belong to a run (FK), and the audit trail must show it was `Simulated`.
2. **How do you tell demo data from real data?** `source = 'simulation'`, and the run's trigger `Simulated`.
3. **What breaks if `Demo:Enabled` is false?** `GET /api/demo/status` returns 404, the tab hides, and POST returns 404.
4. **Why evaluate immediately? (why built this way)** So the examiner sees the alert within seconds instead of waiting an hour.
5. **Any side effect?** A simulated reading becomes the "latest" until the next real fetch (Issue I-11).

## 4.13 Health & Observability
1. **What does `/health` check?** That MySQL is reachable, and weather freshness per city.
2. **What is the correlation id for?** One id per request, in the response, the logs and the error body, so a user's "reference" finds the log line.
3. **Why 503 with `Retry-After` when the DB is down?** It is a temporary outage, not a bug; clients know to try again later.
4. **What breaks if we remove `RequestLoggingMiddleware`?** No per-request log line with status and duration.
5. **Why is `/health` anonymous? (why built this way)** Load balancers and monitors call it without a token. It shows no private data.

## 4.14 Frontend Shell & Theme
1. **Where do polling and toasts start?** In `AppShell`, so they run on every page.
2. **Why no retries on 4xx?** A retry cannot fix "not found" or "forbidden" (`main.tsx`).
3. **What breaks if we remove `LazyPage`'s ErrorBoundary?** A crash in one page blanks the whole app.
4. **Why lazy-load pages? (why built this way)** The first load stays small; the globe and the charts load only when needed.
5. **How is reduced motion handled?** The OS setting or the user preference (`preferences.ts`) stops the globe's rotation.

## 4.15 Overview Globe
1. **What if the browser has no WebGL?** It falls back to the 2D map (`webgl.ts`, `force2D`).
2. **Why text on markers, not only colour?** Accessibility: colour-blind users and screen readers ("STALE", "NO DATA").
3. **How often does it refresh?** Weather every 5 min; the alert summary every 60 s.
4. **What breaks if we remove `cityData.ts`?** No marker labels or day summaries; it is the data → view mapping.
5. **Why a globe and not just a table? (why built this way)** Managers see at a glance which region is at risk; the list view is still there for accessibility.

## 4.16 Alerts Center UI
1. **How do new alerts appear without reloading?** `useAlertPolling` fetches changes since the cursor, and `mergeAlerts` patches the cached pages.
2. **What is optimistic update?** The badge changes at once; if the server says no (409/403), it rolls back.
3. **Why are filters in the URL?** Shareable links, and back/forward work.
4. **What breaks if we remove the visibility check?** Hidden tabs keep polling and waste requests.
5. **Why polling and not WebSockets? (why built this way)** It is simpler, works through any proxy, and weather changes hourly, so a 60 s delay is fine (spec §8.5).

## 4.17 Weather UI
1. **Why does the fetch-run page poll every 10 s?** Only while a run is `Running`, to show it finish.
2. **Why subtract 1 ms from `toUtc`?** The UI uses an exclusive end; the API end is inclusive.
3. **What breaks if we remove the Evaluations tab?** You can't see which fetch led to which alerts.
4. **Why show fetch attempts per city? (why built this way)** Partial failures are visible; you can see that "Quetta failed, others OK".
5. **Who sees Simulate?** An Administrator, and only if the demo is enabled.

## 4.18 Rooms & Stock UI
1. **How does the UI stop an Out larger than the stock?** zod checks it against the shown stock, and the server checks it again under a lock (422).
2. **What is the conflict preview?** `GET /conditions?withProductId` before saving an In.
3. **What breaks if we remove the "as of" picker?** You can't see past stock; the API still supports `asOfUtc`.
4. **Why is the room code validated on both sides? (why built this way)** Fast feedback in the browser; the server is the real guard.
5. **What happens on a 403 room?** `ForbiddenPage`.

## 4.19 Master Data UI
1. **Why client-side sort and paging?** The lists are small (cities, rooms, products), and `applyClientTable` is enough.
2. **What do non-admins see?** Read-only tables and a note.
3. **What breaks if the time-zone list is removed?** Admins would type zones by hand; the server would still validate them.
4. **Why soft delete? (why built this way)** Old alerts and movements still reference those rows (FKs, audit).
5. **Known limit?** The fixed `> 25` pagination threshold (Issue I-27).

## 4.20 Admin UI
1. **How is the page protected?** `RequireRole ['Administrator']` on the route, plus `[Authorize]` on every endpoint.
2. **Why generate passwords in the browser?** It is convenient for the admin, and it uses `crypto.getRandomValues`. The server re-checks the rule.
3. **What breaks if the frontend guard is removed?** Non-admins see the page but every call returns 403.
4. **Why disable role/active when editing yourself? (why built this way)** It mirrors the server rule, so the admin isn't surprised by a 422.
5. **Can the admin run the engine from here?** Yes, "Run evaluation now" in AlertRulesTab, to test a rule change immediately.
