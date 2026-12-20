# 12. Brief project summary

[← Index](../project-guide.md)

## What the system does
ColdWatch watches cold-storage rooms in four Pakistani cities.
- Every hour it downloads the weather (now + 3 days of hourly forecast) from Open-Meteo.
- It works out what each room can survive: the room's requirement, made stricter by the products inside, plus the room's cooling, heating and drying capacity.
- It raises Heat, Cold, Humidity, StaleData and RequirementConflict alerts.
- Staff see the alerts on a web app:
  - operators acknowledge them and record stock;
  - managers resolve them;
  - admins manage cities, rooms, products, users and the alert thresholds.

## How it fits together
- **Processes.** Four run side by side: MySQL, the ASP.NET Core API (port 5080), the Worker (hourly timer) and the React app (port 5173).
- **Shared logic.** The API and the Worker use the same Application layer (services + rule engine) and the same Dapper repositories.
- **Hourly flow.** The Worker fetches → stores readings → calls the rule engine → the engine writes alerts and events.
- **Frontend.** The React app calls the REST API with a JWT. It polls `GET /api/alerts?changedSinceUtc` every 60 s, merges the changes into its cached lists, and shows a toast for new Critical alerts.

## The 5 key design decisions and why
1. **One open alert per room + family, enforced by the database.** A generated `open_key` column has a UNIQUE index. Repeats bump a counter, and three clear runs auto-resolve the alert. *Why:* this stops alert storms even if two processes race.
2. **Stale weather is "unknown", never "safe".** No weather for 6 h → a StaleData alert, and the other alerts are neither raised nor cleared. *Why:* a broken feed must never look like good news.
3. **Resilient, isolated fetching.** Polly timeouts, retries and a circuit breaker; one call per city; each city saved separately; a MySQL `GET_LOCK` so only one run happens at a time. *Why:* Open-Meteo is a third party we don't control.
4. **Append-only history.** Readings, alert events, fetch and evaluation runs, requirements (insert-only, never in the past) and stock (a ledger). Each alert also keeps a snapshot of "why". *Why:* audit. Any decision can be explained months later.
5. **Store UTC, show local; pull, not push.** All times are UTC in the DB, and the provider is asked for unix time. Clients poll with a 5 s overlap. *Why:* there are no time-zone bugs in the data, and no webhooks to secure; a 60 s delay is fine for hourly weather.

## What is finished
- The full backend:
  - 44 endpoints + `/health`;
  - 18 migrations and 14 tables;
  - JWT roles, plus operator room scoping for rooms and stock;
  - the rule engine with 10 editable rules;
  - stock with a no-negative guarantee;
  - the demo simulator;
  - ProblemDetails errors with correlation ids.
- The full frontend: 19 routes, including the 3D globe, the alerts center with live merge and toasts, rooms and stock, master data, weather audit pages and admin.
- Tests:
  - 72 backend test methods;
  - 78 frontend unit tests;
  - 4 e2e smoke tests, 10 accessibility page checks and screenshots.

## What is not built, and why
- **E-mail, SMS, push or SignalR delivery.** Out of scope by the spec (§3). Pull is enough for hourly data.
- **A forecast-accuracy report.** The data is stored, but there is no screen for it.
- **Alert scoping for operators.** Alerts are visible to every role (Issue I-02); this is a gap, not a choice.
- **Other missing items:** refresh tokens and token revocation; history tables for master-data edits; DB integration tests; Dockerfiles and CI; a retention job for old forecasts.

## With another month
- Scope alerts to an operator's rooms.
- Make escalation refresh the snapshot.
- Add a SignalR push, with polling as the fallback.
- Add a forecast-vs-actual accuracy page.
- Integration tests against a throw-away MySQL, and Playwright on a fresh DB.
- Dockerfiles plus a CI pipeline.
- Refresh tokens or an httpOnly cookie, and rate-limit login.
- Drop the redundant index, and clean up the spec's outdated sections.
- Offline stock recording for operators.
- Urdu translation.
- Clustering of globe markers for many cities.

(The spec's own list is in `docs/specification.md` §12.)
