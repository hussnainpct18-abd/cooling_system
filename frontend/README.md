# ColdWatch frontend

The web app for **Storage Management with Weather Alerts** (DI-322 Project 2): login, and an Overview
globe that shows the latest weather and data freshness for every monitored city.

It only shows what the API really returns. Screens whose backend does not exist yet (Alerts, Rooms)
say so and show no data.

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

| Command           | What it does                                                                                                                                                                        |
| ----------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `npm run dev`     | Dev server on port 5173 with hot reload and the `/api` proxy.                                                                                                                       |
| `npm run build`   | Type-checks (`tsc -b`), then builds `dist/` for production.                                                                                                                         |
| `npm run preview` | Serves the built `dist/` locally.                                                                                                                                                   |
| `npm test`        | Runs all tests once (Vitest, jsdom). `npm run test:watch` keeps watching.                                                                                                           |
| `npm run lint`    | ESLint.                                                                                                                                                                             |
| `npm run format`  | Prettier on the whole frontend (generated files excluded).                                                                                                                          |
| `npm run gen:api` | Regenerates `src/api/generated/schema.ts` from <http://localhost:5080/swagger/v1/swagger.json>. The API must be running. Run it after any backend DTO change and commit the result. |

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
│   │   └── queries/           auth, locations, weather, health hooks
│   ├── auth/                  AuthProvider, useAuth, RequireAuth, RequireRole, session storage, JWT decode
│   ├── components/
│   │   ├── ui/                GlassPanel, GlassButton/AccentButton, PillTabs, Badge, Legend, Skeleton,
│   │   │                      EmptyState, ErrorState, Dock, Sheet, Dialog, Menu, Field, Spinner, Tooltip
│   │   └── layout/            AppShell, TopBar, Clock, HealthDot, UserMenu, navItems
│   ├── features/
│   │   ├── auth/              LoginPage, login schema, globe backdrop, dev-only demo accounts
│   │   ├── overview/          OverviewPage, GlobeView (3D), Map2D (fallback), markers, layers, day strip,
│   │   │                      KPI chip, fetch-run strip, city sheet + chart, city list, cityData.ts
│   │   ├── placeholders/      Alerts/Rooms ("needs backend"), Weather/Admin ("Part 2"), 404, crash page
│   │   └── dev/               /dev/ui component gallery (development builds only)
│   ├── lib/                   time.ts, colorScale.ts, format.ts, preferences.ts, webgl.ts, cn.ts
│   ├── styles/                tokens.css (design tokens) + globals.css
│   ├── test/setup.ts          jest-dom matchers, jsdom stubs (no WebGL, matchMedia)
│   ├── routes.tsx, Root.tsx   Route table; Root puts AuthProvider inside the router
│   └── main.tsx               QueryClient, RouterProvider, Toaster
└── (config) vite.config.ts, tailwind.config.ts, eslint.config.js, tsconfig*.json, .prettierrc.json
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
- `localDayKey(utc, zone)` → `2026-12-17`: which **local** day an instant belongs to. The day strip and the
  day high/low use it, so 01:00 PKT counts as the next day even though it is still the previous day in UTC.

Intl calls Pakistan time `GMT+5`, so a small map in `time.ts` names it `PKT`. Zones not in the map use
Intl's name.

---

## 8. Tests

`npm test` runs 36 tests with no API or browser needed:

| File                                 | What it proves                                                                                                                                                                                                                   |
| ------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `lib/time.test.ts`                   | Local vs UTC formatting, PKT label, local-day boundaries, relative times.                                                                                                                                                        |
| `lib/colorScale.test.ts`             | Exact stop colours, clamping, linear mixing, NaN → grey, legend positions.                                                                                                                                                       |
| `api/client.test.ts`                 | Bearer header; ProblemDetails → `ApiError` (detail, correlationId, traceId, field errors, Retry-After); a 401 with a token ends the session but a 401 from login does not; 403 toast; network error; 503 accepted for `/health`. |
| `auth/jwt.test.ts`                   | Display-only JWT decoding; garbage input → null.                                                                                                                                                                                 |
| `auth/RequireRole.test.tsx`          | RoomOperator and RegionalManager do not see Admin or "Fetch weather now"; an Administrator does; the active dock item has `aria-current`.                                                                                        |
| `features/auth/LoginPage.test.tsx`   | Validation messages without calling the API; server error + reference shown; button disabled while submitting; redirect to `returnTo`; show/hide password.                                                                       |
| `features/overview/cityData.test.ts` | Local-day summaries, covered days, 48 h window, marker text, STALE label, NO DATA, freshness layer.                                                                                                                              |

**Not tested yet:** the brief asks for a _LiveFeed_ test. There is no live feed, because the API has no
alerts endpoint to feed it (see _Not built_), so there is nothing to test.

---

## 9. Not built (needs backend, planned for Part 2)

- **Alerts** (dock item, globe "Alerts" layer, live feed, alert KPI chips): no alerts table, rule engine or
  `/api/alerts`. The layer is disabled with "Needs backend" and the screen says so.
- **Rooms**: no rooms table or endpoints.
- **Weather** and **Admin** screens: the endpoints exist. The screens come in Part 2. "Fetch weather now"
  is already on the Overview for Administrators.

---

## 10. Credits

- Earth textures `public/textures/earth-blue-marble.jpg` and `earth-topology.png`: **NASA Visible Earth, Blue
  Marble** imagery (public domain, credit NASA). Copied from the `three-globe` package's example images (MIT).
- Weather data: [Open-Meteo](https://open-meteo.com/) (CC BY 4.0), fetched by the backend.

---

## 11. Troubleshooting

| Problem                                                           | Fix                                                                                                                                                                                                |
| ----------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Login says **Can't reach the server** / the health dot is red     | The API is not running on `VITE_DEV_API_TARGET` (default `http://localhost:5080`). Start it (root README), then retry.                                                                             |
| Every request returns **401** right after login                   | The API's `Jwt:SigningKey` changed (for example, it was regenerated) while you were signed in. Sign in again.                                                                                      |
| API refuses to start: `Jwt:SigningKey ... at least 32 characters` | Set the signing key with user-secrets (root README, _Getting started_).                                                                                                                            |
| `Port 5173 is in use`                                             | Another Vite is running. Stop it, or run `npm run dev -- --port 5174` and add `http://localhost:5174` to the API's `Cors:AllowedOrigins` if you call the API directly (not needed with the proxy). |
| CORS error in the browser console                                 | You set `VITE_API_BASE_URL` to the API's address. Leave it empty in development (the proxy avoids CORS), or add your origin to `Cors:AllowedOrigins`.                                              |
| The globe is replaced by a flat map                               | No WebGL (old GPU, remote desktop, or a browser setting), or **2D map** is ticked in the user menu. The 2D map shows the same data.                                                                |
| `npm ci` fails with `EBADENGINE` or odd syntax errors             | Node is too old. Install Node 20.19+ or 22.12+.                                                                                                                                                    |
| Types do not match the API after a backend change                 | Start the API and run `npm run gen:api`, then `npm run build` to see what changed.                                                                                                                 |
