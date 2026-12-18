# ColdWatch frontend

The web app for **Storage Management with Weather Alerts** (DI-322 Project 2): login, an Overview globe
with the latest weather and data freshness per city (Part 1), the **Alerts center** and the **Weather**
pages (Part 2), **Rooms** (stock, movements, requirements), **Master data** and **Admin** (Part 3).

It only shows what the API really returns. Every calculation (effective range, outside limits, 48 h risk,
stock "as of") comes from the API; the frontend only formats it.

| Desktop (1440 px)                                           | Phone (390 px)                                                       |
| ----------------------------------------------------------- | -------------------------------------------------------------------- |
| ![Overview](../docs/screenshots/overview-desktop.png)       | ![Overview on a phone](../docs/screenshots/overview-phone.png)       |
| ![Room detail](../docs/screenshots/room-detail-desktop.png) | ![Room detail on a phone](../docs/screenshots/room-detail-phone.png) |

More in [docs/screenshots](../docs/screenshots/) (made by `npm run screenshots`).

---

## 1. Stack, with the reason for each tool

| Tool                               | Why                                                                                                                                        |
| ---------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| **Vite 7**                         | Fast dev server with hot reload, plus a dev proxy so the browser and API share one origin (no CORS in development).                        |
| **React 18 + TypeScript (strict)** | Components plus compile-time checks. `strict` and `noUncheckedIndexedAccess` catch null/undefined bugs before runtime.                     |
| **Tailwind CSS 3**                 | Utility classes read their colours from our CSS variables (`src/styles/tokens.css`), so the theme is defined once.                         |
| **React Router 7 (data router)**   | Nested routes, `handle` for page titles, and an error page for any route that crashes. Version 7 because v6 has a known security advisory. |
| **TanStack Query 5**               | Caching, polling (`refetchInterval`), retries and loading/error states for every API call, without writing that code by hand.              |
| **openapi-typescript**             | Generates the API types from the API's own Swagger file (`npm run gen:api`), so the frontend cannot drift from the backend.                |
| **react-hook-form + zod 4**        | Form state with few re-renders. zod puts the validation rules (the same limits as the API) in one schema.                                  |
| **react-globe.gl (three.js)**      | Ready-made 3D globe with HTML markers. Lazy-loaded, so only the globe pages download three.js.                                             |
| **Recharts 3**                     | Declarative React charts for the 48-hour forecast. Lazy-loaded with the city panel.                                                        |
| **lucide-react**                   | Consistent, tree-shaken SVG icons (no emoji, no icon font).                                                                                |
| **sonner**                         | Small toast library for "Session expired", permission errors and "Reference: …" messages.                                                  |
| **Vitest + React Testing Library** | Uses the same config as Vite. Tests drive components the way a user would (by role and label).                                             |
| **Playwright + axe-core**          | Real-browser smoke tests against the running app, automatic accessibility checks, and the README screenshots.                              |
| **ESLint 9 + Prettier**            | Lint for real bugs (hooks rules); Prettier settles formatting.                                                                             |

---

## 2. Setup

Prerequisites: **Node.js 20.19+ or 22.12+** (`node -v`) and the API running on <http://localhost:5080>
(see the root README).

```bash
cd frontend
cp .env.example .env        # optional, the defaults work. Windows PowerShell: Copy-Item .env.example .env
npm ci                      # installs the exact versions in package-lock.json
npm run dev                 # http://localhost:5173
```

Sign in with a demo account (development only, see the root README _Demo accounts_), e.g. `operator1`.

### Environment variables (`.env`, git-ignored; `.env.example` is the committed template)

| Variable              | Default                 | Meaning                                                                                                                                                                                                                             |
| --------------------- | ----------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `VITE_API_BASE_URL`   | _(empty)_               | Empty = call `/api/...` on the same origin (the Vite proxy forwards it in development). Set it to e.g. `https://api.example.com` only if the API is on another origin; then that origin must be in the API's `Cors:AllowedOrigins`. |
| `VITE_DEV_API_TARGET` | `http://localhost:5080` | Where the dev proxy sends `/api` and `/health`.                                                                                                                                                                                     |

Nothing secret belongs in these: every `VITE_` value is copied into the JavaScript sent to the browser.

---

## 3. Scripts

| Command               | What it does                                                                                                                                                                        |
| --------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `npm run dev`         | Dev server on port 5173 with hot reload and the `/api` proxy.                                                                                                                       |
| `npm run build`       | Type-checks (`tsc -b`), then builds `dist/` for production.                                                                                                                         |
| `npm run preview`     | Serves the built `dist/` locally.                                                                                                                                                   |
| `npm test`            | Runs all tests once (Vitest, jsdom). `npm run test:watch` keeps watching.                                                                                                           |
| `npm run lint`        | ESLint.                                                                                                                                                                             |
| `npm run format`      | Prettier on the whole frontend (generated files excluded).                                                                                                                          |
| `npm run e2e`         | Playwright smoke tests (4) in Google Chrome against the **running** app (API + `npm run dev`). `E2E_BASE_URL` changes the address (default `http://127.0.0.1:5173`).                |
| `npm run e2e:a11y`    | axe accessibility checks (WCAG 2.1 A/AA rules) on 10 pages.                                                                                                                         |
| `npm run screenshots` | Writes desktop (1440 px) and phone (390 px) screenshots to `../docs/screenshots/`.                                                                                                  |
| `npm run gen:api`     | Regenerates `src/api/generated/schema.ts` from <http://localhost:5080/swagger/v1/swagger.json>. The API must be running. Run it after any backend DTO change and commit the result. |

---

## 4. Folder structure

```
frontend/
├── public/textures/          Earth textures (NASA Blue Marble, see Credits)
├── src/
│   ├── api/
│   │   ├── client.ts          The only place that calls fetch: base URL, Bearer token, timeout, 401/403
│   │   ├── errors.ts          ApiError (from ProblemDetails) + toastApiError ("Reference: …")
│   │   ├── types.ts           Short names for the generated types (+ hand-written /health type)
│   │   ├── queryKeys.ts       Every TanStack Query key
│   │   ├── generated/         schema.ts from `npm run gen:api` (do not edit)
│   │   └── queries/           one file per endpoint group: auth, locations, weather, health, rooms,
│   │                          alerts, alertDetail (ack/resolve), fetchRuns, evaluations, demo,
│   │                          products, admin (alert rules + users)
│   ├── auth/                  AuthProvider, useAuth, RequireAuth, RequireRole, session storage, JWT decode
│   ├── components/
│   │   ├── ui/                GlassPanel, GlassButton/AccentButton, PillTabs, Badge, Legend, Skeleton,
│   │   │                      EmptyState, ErrorState, Dock, Sheet, Dialog (+FormDialog), Menu, Field,
│   │   │                      Spinner, Tooltip; Part 2: DataTable, Pagination, Select, MultiSelect,
│   │   │                      DateRangePicker, SearchInput, FilterBar, KeyValueGrid, Timeline, TextArea,
│   │   │                      AlertBadges (SeverityBadge, StateBadge, FamilyIcon)
│   │   ├── layout/            AppShell, TopBar, Clock, HealthDot, UserMenu, navItems, LazyPage
│   │   └── ErrorBoundary.tsx  Catches a crash in the whole app or in one page
│   ├── features/
│   │   ├── auth/              LoginPage, login schema, globe backdrop, dev-only demo accounts
│   │   ├── overview/          OverviewPage, GlobeView (3D), Map2D (fallback), markers, layers, day strip,
│   │   │                      KPI chip, fetch-run strip, city sheet + chart, city list, cityData.ts
│   │   ├── alerts/            AlertsPage, filters, table, polling + merge, detail panel/page,
│   │   │                      why-it-fired, value bar, reading cards, timeline, acknowledge/resolve dialogs
│   │   ├── weather/           Weather tabs: cities, readings, fetch runs (+detail), evaluations, simulate
│   │   ├── rooms/             RoomsPage, RoomDetailPage, ConditionsPanels, StockPanel, MovementHistory,
│   │   │                      RecordMovementDialog, RequirementSheet, AddRequirementDialog,
│   │   │                      ChangeStatusDialog, RoomFormDialog, schemas + formatting helpers
│   │   ├── master-data/       MasterDataLayout, LocationsTab, RoomsTab, ProductsTab, PointPreview
│   │   ├── admin/             AdminLayout, AlertRulesTab, UsersTab, password generator
│   │   ├── placeholders/      404, 403, API unreachable, crash page, "not built" page
│   │   └── dev/               /dev/ui component gallery (development builds only)
│   ├── lib/                   time.ts, colorScale.ts, format.ts, preferences.ts, webgl.ts, cn.ts,
│   │                          useUrlState.ts, useMediaQuery.ts, useNow.ts, clientTable.ts (search/sort/page
│   │                          of small lists), forms.ts (number boxes, server errors → fields), useOnOpen.ts
│   ├── styles/                tokens.css (design tokens) + globals.css
│   ├── test/                  setup.ts (jest-dom, jsdom stubs), server.ts (MSW), render.tsx (providers),
│   │                          alertFixtures.ts, roomFixtures.ts
│   ├── routes.tsx, Root.tsx   Route table; Root puts AuthProvider inside the router
│   └── main.tsx               QueryClient, RouterProvider, Toaster
├── e2e/                       Playwright: smoke.spec.ts, a11y.spec.ts, screenshots.spec.ts, helpers.ts
└── (config) vite.config.ts, playwright.config.ts, tailwind.config.ts, eslint.config.js, tsconfig*.json, .prettierrc.json
```

---

## 5. Design tokens ("Orbit" theme)

All colours, radii and the glass effect are CSS variables in [`src/styles/tokens.css`](src/styles/tokens.css),
mapped to Tailwind names in `tailwind.config.ts` (`bg-glass`, `text-muted`, `bg-accent`, `rounded-panel`, …).

| Token                                           | Value                                                     | Use                                                                     |
| ----------------------------------------------- | --------------------------------------------------------- | ----------------------------------------------------------------------- |
| `--bg`                                          | `#06080B`                                                 | Page background                                                         |
| `--glass` / `--glass-strong`                    | `rgba(22,24,29,.55)` / `.78`, `blur(18px) saturate(140%)` | Panels / sheets and text-heavy panels                                   |
| `--glass-border`                                | `rgba(255,255,255,.09)`                                   | 1px panel border                                                        |
| `--text` / `--text-muted`                       | `#F4F4F1` / 70 %                                          | Text. Muted was raised from 66 % to 70 % for WCAG AA contrast on glass. |
| `--accent` (+ `#111` text)                      | `#F7C948`                                                 | Primary action, focus ring                                              |
| `--selected` (+ `#111` text)                    | `#FFFFFF`                                                 | Active dock item / selected pill                                        |
| `--critical` / `--warning` / `--ok` / `--stale` | `#FF5A4E` / `#FFA62B` / `#4ADE80` / `#9AA3AF`             | Status                                                                  |
| Radii                                           | panels 24px, controls 14px, pills 999px                   |                                                                         |

Temperature scale: −40 `#3B82F6` → 0 `#22C55E` → 20 `#EAB308` → 35 `#F97316` → 55 `#DC2626`.
Humidity scale: 0 `#D6B370` → 50 `#5EEAD4` → 100 `#2563EB`. Both are in `lib/colorScale.ts`, which drives both the
markers and the legend, so the two always agree.

Rules: Inter Tight, UPPERCASE labels, `tabular-nums` for numbers, no text under 12px, no neon glows or gradient
text. Animations are 150–250 ms fades and switch off with `prefers-reduced-motion` or **Reduce motion** in the user
menu. Every status has a word or shape next to its colour (e.g. stale = grey **dashed** ring + the word `STALE`).

Accessibility: yellow focus ring on every control, _Skip to content_ link, `aria-label` on icon buttons and markers,
Escape closes sheets/dialogs/menus, focus is trapped in sheets and returns to the opener, **List view** shows the
globe's data as a list, and the chart has a "Show as table" version.

---

## 6. Login, tokens and roles

- `POST /api/auth/login` returns a JWT (60 min by default) and the user (`id`, `username`, `displayName`, `role`).
- **Where the token lives:** in memory, plus a copy in **sessionStorage** so a page refresh keeps you signed in.
  - _Why not localStorage:_ sessionStorage is per tab and is cleared when the tab closes, so the token is around
    for less time.
  - _Trade-off:_ any JavaScript running on the page could read it (XSS). We reduce that risk: no third-party
    scripts, React escapes all output, and API text is never put into `innerHTML` (the globe markers use
    `textContent`).
  - _The safer option_ is an httpOnly cookie, which scripts cannot read. It needs CSRF protection and a backend
    change, so it is listed as future work.
- **Expiry:** the app reads `exp` from the token and signs out at that moment ("Session expired"). If the API
  ever answers **401** to a request that carried a token, the app does the same: it clears the session and goes to
  `/login?returnTo=<page>`. After you sign in again, you return to that page (only paths inside the app are
  accepted, so `returnTo` cannot redirect you to another site).
- **403** shows the toast "You don't have permission for this". **Network down** shows "Can't reach the server"
  with a Retry button.
- **Roles in the UI:** the JWT is decoded **for display only**: name, role, which menu items to show. The
  Admin dock item and "Fetch weather now" appear only for Administrators. This is convenience, not security:
  the API checks the role again on every request (`[Authorize(Roles = "Administrator")]`), so changing the token
  in the browser breaks its signature, and the API answers 401.

---

## 7. Time

The API stores and returns UTC (`…Z`). `lib/time.ts` converts to a city's zone **only for display**, with
`Intl.DateTimeFormat` and an explicit `timeZone` (never the browser's zone by accident):

- `formatLocal(utc, zone)` → `20:45`
- `formatBoth(utc, zone)` → `20:45 PKT · 15:45 UTC` (the top bar clock and "Valid at")
- `relative(utc)` → `8 minutes ago`
- `formatStamp(utc, zone)` → `Thu 17 Dec, 14:00 PKT`: the one date format used in tables, history and toasts
- `localDayKey(utc, zone)` → `2026-12-17`: which **local** day an instant belongs to. The day strip and the
  day high/low use it, so 01:00 PKT counts as the next day even though it is still the previous day in UTC.

Intl calls Pakistan time `GMT+5`, so a small map in `time.ts` names it `PKT`. Zones not in the map use
Intl's name.

---

## 8. Part 2: Alerts and Weather

### Pages

| Route                                | Page                                  | What it does                                                                                                                                                                                                         |
| ------------------------------------ | ------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `/alerts`                            | `features/alerts/AlertsPage`          | Summary chips (click = filter), filters, sortable table, detail panel on the right (desktop) or a full-screen sheet (phone). "Updated 12 s ago" + Refresh. Tab title `(2) Alerts · ColdWatch` = open Critical count. |
| `/alerts/:id`                        | `AlertDetailPage`                     | The same detail as a full page: a link you can send, and the print view.                                                                                                                                             |
| `/weather`                           | `weather/CitiesTab`                   | One card per city: latest observation, freshness, 48 h chart with each room's heat limit as a dashed line. "Fetch weather now" for admins.                                                                           |
| `/weather/readings`                  | `ReadingsPage`                        | Stored readings filtered by city, type and valid-at range (API-side), chart + table + paging.                                                                                                                        |
| `/weather/runs`, `/weather/runs/:id` | `FetchRunsPage`, `FetchRunDetailPage` | Fetch-run history and one run's per-city attempts and its rule-engine run. Refreshes every 10 s while a run is `Running`.                                                                                            |
| `/weather/evaluations`               | `EvaluationsPage`                     | Rule-engine runs (trigger, counters, status). "Run evaluation now" for admins.                                                                                                                                       |
| `/weather/simulate`                  | `SimulatePage`                        | Admin only, and only when `GET /api/demo/status` says the demo is on (404 = tab hidden). Presets, then a result list linking to each alert. Banner: simulated rows are marked `simulation`.                          |

Every page is lazy-loaded (`React.lazy` in `routes.tsx`), so each is its own download.

### Filters in the URL (`lib/useUrlState.ts`)

All Alerts filters, the sort, the page and the selected alert live in the query string, e.g.
`/alerts?severity=Critical&locationId=1&selected=10`. So a filtered view is a link you can share, it survives
a refresh, and Back undoes the last filter change. Defaults are left out of the URL (default state = Open +
Acknowledged). A list you emptied on purpose is written as `state=` so it is not read as "use the default".
Every filter is sent to the API (`features/alerts/filters.ts → toApiParams`): the server filters, the browser
never filters a partial list.

The **Raised** dates are local days in the chosen city (or UTC with no city). `lib/time.ts → localDayRangeToUtc`
turns them into a UTC range with an exclusive end: 17 Dec in Karachi = `2026-12-16T19:00Z` up to (not including)
`2026-12-17T19:00Z`.

### Polling and merge (`features/alerts/useAlertPolling.ts`, `mergeAlerts.ts`)

1. Every 60 s `useAlertPolling` (mounted once, in `AppShell`) calls `GET /api/alerts?changedSinceUtc=<last serverTimeUtc>`.
   It pauses while the browser tab is hidden and polls at once when you come back.
2. `mergeAlerts` patches every cached list page: changed alerts are replaced in place, alerts that no longer
   match the page's filters drop out, new matching ones are added on page 1, the API's order is kept.
   `matchesFilters` mirrors the API's WHERE clause.
3. A **new or escalated** Critical alert gives a toast "Critical: KHI-02 Frozen heat above limit" with a
   **View** button, and its row flashes for 4 s (no flash with reduced motion). Repeats never toast.
4. The summary (chips, dock badge, Overview alert chips) is refreshed after every poll.

Why polling and not WebSockets: see `docs/specification.md` §8.5.

### Acknowledge / resolve (`api/queries/alertDetail.ts`)

- **Acknowledge**: any role, note optional. **Resolve**: Regional manager or Administrator, note required
  (zod in the dialog, and the API checks again). Operators do not see the Resolve button; the API answers 403
  if they try anyway.
- **Optimistic update:** the badge and a "Saving…" timeline entry appear at once (`onMutate`). The server's
  answer replaces them (`onSuccess`). On any error the old caches are put back (`onError`).
- The request carries `expectedVersion` (the alert's `version`). If someone else changed the alert first, the
  API answers **409**: the app reloads the alert and shows "This alert changed while you were looking. We loaded
  the latest version."
- **400** puts the API's field error under the note field and keeps the dialog open. **403** shows the
  permission toast and rolls back.
- Afterwards the lists and the summary are invalidated, so the dock badge and Overview chips agree.

### Why it fired, and the print view

The detail panel (`AlertDetailPanel`) builds "Why it fired" **only from the alert's snapshot**: value,
limit, formula (`Limit 34°C = room max -18°C + cooling capacity 52°C`), the room's limits _at that time_,
the rule code. Then status counters ("2 of 3 clear checks"), first and latest reading cards (linked to their
fetch run), and the timeline (oldest first; "System" when the rule engine acted).
**Print / Save as PDF** uses the browser's print dialog; `@media print` in `globals.css` + Tailwind's
`print:` variant give a white page without the dock, top bar or buttons.

### Demo walkthrough (5 minutes)

Start MySQL, the API, the Worker and `npm run dev` (root README). Then:

1. **admin** → Weather → **Simulate** → preset **Karachi heatwave 41°C** → Send. The result lists the raised
   alerts; two toasts "Critical: KHI-01 … / KHI-02 …" appear; the dock's Alerts item shows **2**.
2. Send it **again**: nothing new is raised, the result says "repeated"; on Alerts the Seen column shows ×2.
3. **Alerts**: click the **2 Critical open** chip (the URL changes), click KHI-02: "Why it fired" shows
   41 °C vs. the 34 °C heat limit and the formula. Use ↓/↑ and Enter in the table.
4. Sign in as **operator1** in another browser (or after signing out): open the alert, **Acknowledge** with a
   note. No Resolve button.
5. Sign in as **manager**: **Resolve** with an empty note → "A note is required". Type a note → Resolved, the
   timeline shows both people. (Resolve the same alert from a second tab first to see the 409 message.)
6. **Print / Save as PDF** on `/alerts/<id>`: white audit page.
7. **Weather → Fetch runs**: the simulated runs (trigger `Simulated`) and their evaluation. **Evaluations**:
   `Simulation` and `AfterFetch` runs with their counters.
8. Tip: to show auto-resolve, send **Back to normal** for Karachi three times; the Heat alerts resolve with
   "Condition cleared" after the third clear check.

---

## 8b. Part 3: Rooms, Master data, Admin

### Pages

| URL                                         | Who                                                              | What                                                                                                                                                                                                                                                                                                                                                                                                                                                              |
| ------------------------------------------- | ---------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `/rooms`                                    | everyone (operators: only their assigned rooms; the API filters) | Search, city and status filters (in the URL), effective range, open alert counts with a link to Alerts.                                                                                                                                                                                                                                                                                                                                                           |
| `/rooms/:id`                                | same                                                             | Header (Edit room, Change status: Administrator). Panels: **effective range** (since when, which product made a bound stricter, conflict panel), **outside limits** with their formulas, **next 48 h risk** with a link to the room's alerts. **Current stock** with an "As of" picker (local time, sent as UTC). **Movement history** (paged, filters in the URL). **Record movement**. **Requirement history** sheet + **Add new requirement** (Administrator). |
| `/master-data` (Locations, Rooms, Products) | everyone reads, Administrator writes                             | Tables with search, sort and paging in the URL; create/edit dialogs; Deactivate with a confirm dialog. Locations: time zone list from `Intl.supportedValuesOf('timeZone')` (default Asia/Karachi) and a map-point preview. Rooms: capacity help texts and a heat-limit preview. Products: the rooms that hold each product.                                                                                                                                       |
| `/admin` (Alert rules, Users)               | Administrator (others see the 403 page)                          | Rule table + edit dialog with the banner "Changes apply to future evaluations only…", and **Run evaluation now**. Users: create (password generator + strength hint), change role and rooms, deactivate (not yourself), reset password. A password is never shown again after the form closes.                                                                                                                                                                    |

### Record movement (`features/rooms/RecordMovementDialog.tsx`)

1. In / Out tabs, product, quantity, reference. The zod schema (`roomSchemas.ts`) gets the **available**
   quantity for Out, so "more than the stock" is refused before any request.
2. For **In**, the dialog asks the API `GET /api/rooms/{id}/conditions?withProductId=` and shows whether the product
   would make the range stricter or cause a conflict. The frontend does **not** compute this itself.
3. `POST /api/rooms/{id}/stock-movements`. A 400 is mapped to its fields, a 422 ("Stock can never go below zero",
   room not Active) is shown under the quantity, and the dialog stays open.
4. Success: toast "Recorded 10 litre Milk in · Now 98 in the room.", and rooms, stock, movements, products and
   alerts are refreshed.

### Forms

- Every create/edit dialog is a `FormDialog`: if the form has changes, closing it asks **"Discard changes?"**
  (Keep editing | Discard).
- A dialog fills its form **once when it opens** (`lib/useOnOpen.ts`). Without this, a background refetch would
  give the dialog a new object and wipe what the user typed.
- Number boxes use `valueAsNumber`; an empty box is `NaN` and `lib/forms.ts` turns it into "X is required".

### Errors, loading and empty states

- `ErrorBoundary` around the whole app and around every page (it resets when the URL changes), plus the router's
  error page. Network errors show **API unreachable** with a Retry button; unknown URLs show **404**; a page
  your role cannot open shows **403**.
- Every list has a skeleton while loading, an empty state that says what to do, and an error state with Retry.

### Accessibility and performance

- `npm run e2e:a11y` runs axe on 10 pages with no violations. Keyboard: every action is a button or link, dialogs
  trap focus and give it back to the button that opened them, touch targets are at least 44 px.
- One `h1` per page (the top bar title).
- Every page is lazy-loaded. Production build (`npm run build`): main bundle 525 kB (168 kB gzip); the globe
  (three.js) 1.95 MB (550 kB gzip) loads only on the Overview; charts 373 kB (103 kB gzip) load with the first
  chart. Earth textures: 1.46 MB + 0.38 MB.

### Security

No token in a URL or a log line; no `dangerouslySetInnerHTML`; signing out clears every cached API answer
(`queryClient.clear()`); the role in the token only decides what to show, the API checks it again.

---

## 9. Tests

`npm test` runs 78 tests with no API or browser needed. HTTP is answered by **MSW** (Mock Service Worker,
`src/test/server.ts`) with fixtures shaped like the generated API types, so the real `apiFetch` → TanStack Query →
component path runs:

| File                                           | What it proves                                                                                                                                                                                                                   |
| ---------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `lib/time.test.ts`                             | Local vs UTC formatting, PKT label, local-day boundaries, relative times, Karachi local day → UTC range.                                                                                                                         |
| `lib/colorScale.test.ts`                       | Exact stop colours, clamping, linear mixing, NaN → grey, legend positions.                                                                                                                                                       |
| `api/client.test.ts`                           | Bearer header; ProblemDetails → `ApiError` (detail, correlationId, traceId, field errors, Retry-After); a 401 with a token ends the session but a 401 from login does not; 403 toast; network error; 503 accepted for `/health`. |
| `auth/jwt.test.ts`                             | Display-only JWT decoding; garbage input → null.                                                                                                                                                                                 |
| `auth/RequireRole.test.tsx`                    | RoomOperator and RegionalManager do not see Admin or "Fetch weather now"; an Administrator does; the active dock item has `aria-current`.                                                                                        |
| `features/auth/LoginPage.test.tsx`             | Validation messages without calling the API; server error + reference shown; button disabled while submitting; redirect to `returnTo`; show/hide password.                                                                       |
| `features/overview/cityData.test.ts`           | Local-day summaries, covered days, 48 h window, marker text, STALE label, NO DATA, freshness layer.                                                                                                                              |
| `lib/useUrlState.test.tsx`                     | Defaults when the URL is empty; repeated keys → list; defaults left out of the URL; an emptied list kept as `state=`.                                                                                                            |
| `features/alerts/mergeAlerts.test.ts`          | New alert added and reported; repeat replaced in place; resolved alert leaves an open view; other city ignored; SeverityDesc order; page 2 counts but does not insert.                                                           |
| `features/alerts/AlertActions.test.tsx`        | Resolve hidden for operators; note required (no API call); optimistic Resolved then rollback + 409 message; 403 rollback; Acknowledge optimistic ("Saving…") then the server's answer and `expectedVersion` sent.                |
| `features/alerts/AlertDetail.test.tsx`         | Why-it-fired from the snapshot fixture; timeline oldest first with "System"; "The forecast did not come true."                                                                                                                   |
| `features/rooms/RecordMovementDialog.test.tsx` | An OUT larger than the stock is refused before calling the API; a server 422 is shown under the quantity; IN previews a conflict, sends the movement and shows the toast; "Discard changes?" before closing a form with input.   |
| `features/rooms/AddRequirementDialog.test.tsx` | min < max checked before calling the API; a 409 (same start time) is shown and the dialog stays open.                                                                                                                            |
| `features/admin/password.test.ts`              | The generated password passes the server rule; the strength hint says what is missing.                                                                                                                                           |
| `lib/clientTable.test.ts`                      | Search, A–Z sort, descending sort with empty values last, page clamping, sort toggle.                                                                                                                                            |
| `lib/forms.test.ts`                            | Empty number box refused; 400 field errors mapped to fields; 422 message returned.                                                                                                                                               |
| `features/weather/WeatherTabs.test.tsx`        | Simulate tab: shown for admin with demo on, hidden on 404, hidden (and never asked) for non-admins; fetch-run status badges; polling interval only while Running.                                                                |

**Browser tests (Playwright, `npm run e2e`)** run against the real API and database (development data):

1. `admin` signs in and the Overview lists the 4 seeded cities.
2. Heatwave simulation → acknowledge → resolve.
3. `operator1` sees only the Karachi rooms, records Milk In 10 and Out 4; an Out larger than the stock is refused.
4. An Administrator adds a requirement about a year ahead; the history shows it as **Upcoming**.

These tests **write to the development database** (movements, one future requirement per run, alert changes).

**Not tested here:** the 60 s polling timer itself (it is plain TanStack Query `refetchInterval`); the merge
logic it calls is tested in `mergeAlerts.test.ts`.

---

## 10. Not built

- The **Simulate** page is development-only (`Demo:Enabled`).
- No live push (SignalR), no offline mode, no translations: see _Another month_ in the specification.

---

## 11. Credits

- Earth textures `public/textures/earth-blue-marble.jpg` and `earth-topology.png`: **NASA Visible Earth, Blue
  Marble** imagery (public domain, credit NASA). Copied from the `three-globe` package's example images (MIT).
- Weather data: [Open-Meteo](https://open-meteo.com/) (CC BY 4.0), fetched by the backend.

---

## 12. Troubleshooting

| Problem                                                           | Fix                                                                                                                                                                                                |
| ----------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Login says **Can't reach the server** / the health dot is red     | The API is not running on `VITE_DEV_API_TARGET` (default `http://localhost:5080`). Start it (root README), then retry.                                                                             |
| Every request returns **401** right after login                   | The API's `Jwt:SigningKey` changed (for example, it was regenerated) while you were signed in. Sign in again.                                                                                      |
| API refuses to start: `Jwt:SigningKey ... at least 32 characters` | Set the signing key with user-secrets (root README, _Getting started_).                                                                                                                            |
| `Port 5173 is in use`                                             | Another Vite is running. Stop it, or run `npm run dev -- --port 5174` and add `http://localhost:5174` to the API's `Cors:AllowedOrigins` if you call the API directly (not needed with the proxy). |
| CORS error in the browser console                                 | You set `VITE_API_BASE_URL` to the API's address. Leave it empty in development (the proxy avoids CORS), or add your origin to `Cors:AllowedOrigins`.                                              |
| The globe is replaced by a flat map                               | No WebGL (old GPU, remote desktop, or a browser setting), or **2D map** is ticked in the user menu. The 2D map shows the same data.                                                                |
| `npm ci` fails with `EBADENGINE` or odd syntax errors             | Node is too old. Install Node 20.19+ or 22.12+.                                                                                                                                                    |
| `npm run e2e` cannot find a browser                               | Playwright uses the installed Google Chrome. Install it, or run `npx playwright install chromium` and remove `channel: 'chrome'` from `playwright.config.ts`.                                      |
| `npm run e2e` fails on the login step                             | The API or `npm run dev` is not running, or the demo users do not exist (Development + `Seed:DemoData`). Set `E2E_BASE_URL` if the app is not on port 5173.                                        |
| Types do not match the API after a backend change                 | Start the API and run `npm run gen:api`, then `npm run build` to see what changed.                                                                                                                 |
