# ColdWatch: project guide (viva prep)

This guide explains the whole project, **Storage Management with Weather Alerts** (DI-322), in simple words. Every claim points to a real file, and to a line where useful.

**How it was made**
- It was written from the code in this repository (branch `frontend2`, commit `d243eac`), not from the README or the spec.
- The database part was checked against the running MySQL schema (read-only `information_schema` queries).
- Where the docs and the code disagree, the code is described, and the difference is listed in [section 10](project-guide/10-issues-found.md).
- "NOT FOUND" or "UNCLEAR" is used where something could not be confirmed.

**Short names used inside**
- `Api/` = `src/StorageAlerts.Api/`
- `App/` = `src/StorageAlerts.Application/`
- `Infra/` = `src/StorageAlerts.Infrastructure/`
- `fe/` = `frontend/src/`
- "L42" = line 42 of the file just named.

## Sections

0. [Table of contents](project-guide/00-table-of-contents.md)
1. [The project in one page](project-guide/01-project-in-one-page.md)
2. [Architecture overview](project-guide/02-architecture.md)
3. [Database guide](project-guide/03-database.md)
4. [Modules (20)](project-guide/04-modules.md)
5. [Feature traces (34, 10 sequence diagrams)](project-guide/05-feature-traces.md)
6. [Cross-cutting topics](project-guide/06-cross-cutting.md)
7. [The 7 brief problems in code](project-guide/07-brief-problems.md)
8. [Endpoint catalog (45)](project-guide/08-endpoint-catalog.md)
9. [Frontend screen catalog (19 routes)](project-guide/09-screen-catalog.md)
10. [Issues found (39)](project-guide/10-issues-found.md)
11. [Viva prep per module](project-guide/11-viva-prep.md)
12. [Brief project summary](project-guide/12-summary.md)

## Counts at a glance

| Thing | Count | Source |
|---|---|---|
| Modules described | 20 | section 4 |
| Features traced | 34 (incl. 4 background flows) | section 5 |
| API endpoints | 44 + `/health` | `src/StorageAlerts.Api/Controllers/*.cs` |
| Database tables | 14 (+ DbUp `schemaversions`) | scripts 0001–0018, live `information_schema` |
| Frontend routes / screens | 19 | `frontend/src/routes.tsx` |
| Backend tests | 72 methods (82 cases) | `tests/StorageAlerts.Tests/` |
| Frontend unit tests | 78 in 17 files | `frontend/src/**/*.test.*` |
