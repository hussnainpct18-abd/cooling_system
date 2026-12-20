# 9. Frontend screen catalog

[← Index](../project-guide.md)

There are **19 routes**, from `frontend/src/routes.tsx`. Everything except `/login` is inside `RequireAuth` → `AppShell` (`routes.tsx:186`). A logged-out visitor is sent to `/login?returnTo=…` (`fe/auth/RequireAuth.tsx:10-11`).

| Route | Page component | Purpose | Roles (frontend guard) | API calls |
|---|---|---|---|---|
| `/login` (L182) | `features/auth/LoginPage.tsx` | Sign in; lists the demo accounts | Public | `POST /api/auth/login` |
| `/` (L58) | `features/overview/OverviewPage.tsx` | Globe / 2D map / list of cities, KPI chips, city sheet with forecast | Any | `GET /api/locations`, `GET /api/locations/{id}/weather/latest` ×N, `GET /api/rooms`, `GET /api/alerts/summary`, `GET /api/weather/fetch-runs?pageSize=1`; Admin: `POST /api/weather/fetch-runs` |
| `/alerts` (L60) | `features/alerts/AlertsPage.tsx` | Filtered alert list + split detail | Any | `GET /api/alerts?…`, `GET /api/alerts/summary`, `GET /api/locations`, `GET /api/rooms?locationId`, `GET /api/alerts/{id}`, POST acknowledge / resolve |
| `/alerts/:id` (L69) | `features/alerts/AlertDetailPage.tsx` | One alert, full page (deep link / print) | Any; Resolve button for Mgr+Admin (`AlertDetailPanel.tsx:94`) | `GET /api/alerts/{id}`, POST acknowledge / resolve |
| `/rooms` (L77) | `features/rooms/RoomsPage.tsx` | Room list (search, city, status) | Any (server limits operators) | `GET /api/rooms?…`, `GET /api/locations` |
| `/rooms/:id` (L78) | `features/rooms/RoomDetailPage.tsx` | Conditions, stock, movements, requirements, actions | Any; Edit / Status / Add requirement are Admin (`RequireRole`) | `GET /api/rooms/{id}`, `/conditions`, `/stock`, `/stock-movements`, `/requirements`, `GET /api/products`; `POST /stock-movements`; Admin: `PUT /api/rooms/{id}`, `PUT /status`, `POST /requirements` |
| `/master-data` (L80, index) | `features/master-data/LocationsTab.tsx` (in `MasterDataLayout`) | Cities table | Any (read-only text for non-admins); edit buttons Admin | `GET /api/locations[?includeInactive=true]`, POST / PUT / DELETE `/api/locations` |
| `/master-data/rooms` | `features/master-data/RoomsTab.tsx` | Rooms table, New / Edit / Deactivate | Any; actions Admin | `GET /api/rooms[?includeInactive=true]`, `POST /api/rooms`, `PUT`, `DELETE` |
| `/master-data/products` | `features/master-data/ProductsTab.tsx` | Products table with "held in" | Any; actions Admin | `GET /api/products[?includeInactive=true]`, POST / PUT / DELETE |
| `/weather` (L90, index) | `features/weather/CitiesTab.tsx` (in `WeatherLayout`) | Weather card per city | Any | as on Overview |
| `/weather/readings` | `features/weather/ReadingsPage.tsx` | Readings table + chart | Any | `GET /api/weather/readings?…` |
| `/weather/runs` | `features/weather/FetchRunsPage.tsx` | Fetch run history | Any | `GET /api/weather/fetch-runs?page&pageSize` (10 s polling while Running) |
| `/weather/runs/:id` | `features/weather/FetchRunDetailPage.tsx` | One run + per-city attempts + link to its evaluation | Any | `GET /api/weather/fetch-runs/{id}`, `GET /api/alerts/evaluations?fetchRunId` |
| `/weather/evaluations` | `features/weather/EvaluationsPage.tsx` | Evaluation run history | Any; "Run evaluation now" Admin | `GET /api/alerts/evaluations`, Admin: `POST /api/alerts/evaluations` |
| `/weather/simulate` (L139-141) | `features/weather/SimulatePage.tsx` | Demo: send a fake reading | `RequireRole ['Administrator'] fallback NotFoundPage`; also needs `Demo:Enabled` | `GET /api/demo/status`, `POST /api/demo/weather-readings`, `GET /api/locations` |
| `/admin` (L151-154, index) | `features/admin/AlertRulesTab.tsx` (in `AdminLayout`) | Edit the 10 alert rules | `RequireRole ['Administrator'] fallback ForbiddenPage` | `GET /api/alert-rules`, `PUT /api/alert-rules/{code}`, `POST /api/alerts/evaluations` |
| `/admin/users` | `features/admin/UsersTab.tsx` | Users, roles, room assignments, reset password | same guard as `/admin` | `GET/POST /api/users`, `PUT /api/users/{id}`, `POST …/reset-password`, `GET /api/rooms` |
| `/dev/ui` (L164) | `features/dev/UiKitPage.tsx` | Component gallery | Only built in DEV (`import.meta.env.DEV`) | none |
| `*` (L165) | `features/placeholders/NotFoundPage.tsx` | Unknown address | Any | none |

On every page, `AppShell` and `TopBar` also call:
- `GET /api/alerts/summary` (60 s);
- `GET /api/alerts?changedSinceUtc` (polling, 60 s);
- `GET /health` (60 s).

Each route has its own error element, `RouteErrorPage` (`routes.tsx:169-175`).
