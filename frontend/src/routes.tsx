import { lazy, type ComponentType } from 'react';
import { createBrowserRouter, type RouteObject } from 'react-router';
import { Root } from './Root';
import { RequireAuth } from './auth/RequireAuth';
import { RequireRole } from './auth/RequireRole';
import { AppShell, type RouteHandle } from './components/layout/AppShell';
import { LazyPage as Page } from './components/layout/LazyPage';
import { UiKitPage } from './features/dev/UiKitPage';
import { LoginPage } from './features/auth/LoginPage';
import { OverviewPage } from './features/overview/OverviewPage';
import { ForbiddenPage } from './features/placeholders/ForbiddenPage';
import { NotFoundPage } from './features/placeholders/NotFoundPage';
import { RouteErrorPage } from './features/placeholders/RouteErrorPage';

const handle = (title: string): RouteHandle => ({ title });

/**
 * Each Part 2/3 feature is a separate JavaScript chunk, downloaded the first time its page opens
 * (React.lazy), so the first load stays small. While it downloads, a glass skeleton is shown.
 */
function lazyNamed<M, K extends keyof M>(load: () => Promise<M>, name: K) {
  return lazy(() => load().then((m) => ({ default: m[name] as unknown as ComponentType })));
}
const AlertsPage = lazyNamed(() => import('./features/alerts/AlertsPage'), 'AlertsPage');
const AlertDetailPage = lazyNamed(() => import('./features/alerts/AlertDetailPage'), 'AlertDetailPage');
const WeatherLayout = lazyNamed(() => import('./features/weather/WeatherLayout'), 'WeatherLayout');
const CitiesTab = lazyNamed(() => import('./features/weather/CitiesTab'), 'CitiesTab');
const ReadingsPage = lazyNamed(() => import('./features/weather/ReadingsPage'), 'ReadingsPage');
const FetchRunsPage = lazyNamed(() => import('./features/weather/FetchRunsPage'), 'FetchRunsPage');
const FetchRunDetailPage = lazyNamed(
  () => import('./features/weather/FetchRunDetailPage'),
  'FetchRunDetailPage',
);
const EvaluationsPage = lazyNamed(() => import('./features/weather/EvaluationsPage'), 'EvaluationsPage');
const SimulatePage = lazyNamed(() => import('./features/weather/SimulatePage'), 'SimulatePage');
// Part 3
const RoomsPage = lazyNamed(() => import('./features/rooms/RoomsPage'), 'RoomsPage');
const RoomDetailPage = lazyNamed(() => import('./features/rooms/RoomDetailPage'), 'RoomDetailPage');
const MasterDataLayout = lazyNamed(
  () => import('./features/master-data/MasterDataLayout'),
  'MasterDataLayout',
);
const LocationsTab = lazyNamed(() => import('./features/master-data/LocationsTab'), 'LocationsTab');
const RoomsTab = lazyNamed(() => import('./features/master-data/RoomsTab'), 'RoomsTab');
const ProductsTab = lazyNamed(() => import('./features/master-data/ProductsTab'), 'ProductsTab');
const AdminLayout = lazyNamed(() => import('./features/admin/AdminLayout'), 'AdminLayout');
const AlertRulesTab = lazyNamed(() => import('./features/admin/AlertRulesTab'), 'AlertRulesTab');
const UsersTab = lazyNamed(() => import('./features/admin/UsersTab'), 'UsersTab');

/** A lazy page inside its Suspense + ErrorBoundary wrapper. */
const lazyPage = (Element: ComponentType) => (
  <Page>
    <Element />
  </Page>
);

const appRoutes: RouteObject[] = [
  { index: true, element: <OverviewPage />, handle: handle('Overview') },
  {
    path: 'alerts',
    element: (
      <Page>
        <AlertsPage />
      </Page>
    ),
    handle: handle('Alerts'),
  },
  {
    path: 'alerts/:id',
    element: (
      <Page>
        <AlertDetailPage />
      </Page>
    ),
    handle: handle('Alert'),
  },
  { path: 'rooms', element: lazyPage(RoomsPage), handle: handle('Rooms') },
  { path: 'rooms/:id', element: lazyPage(RoomDetailPage), handle: handle('Room') },
  {
    path: 'master-data',
    element: lazyPage(MasterDataLayout),
    handle: handle('Master data'),
    children: [
      { index: true, element: lazyPage(LocationsTab) },
      { path: 'rooms', element: lazyPage(RoomsTab) },
      { path: 'products', element: lazyPage(ProductsTab) },
    ],
  },
  {
    path: 'weather',
    element: (
      <Page>
        <WeatherLayout />
      </Page>
    ),
    handle: handle('Weather'),
    children: [
      {
        index: true,
        element: (
          <Page>
            <CitiesTab />
          </Page>
        ),
      },
      {
        path: 'readings',
        element: (
          <Page>
            <ReadingsPage />
          </Page>
        ),
      },
      {
        path: 'runs',
        element: (
          <Page>
            <FetchRunsPage />
          </Page>
        ),
      },
      {
        path: 'runs/:id',
        element: (
          <Page>
            <FetchRunDetailPage />
          </Page>
        ),
      },
      {
        path: 'evaluations',
        element: (
          <Page>
            <EvaluationsPage />
          </Page>
        ),
      },
      {
        path: 'simulate',
        element: (
          <RequireRole roles={['Administrator']} fallback={<NotFoundPage />}>
            <Page>
              <SimulatePage />
            </Page>
          </RequireRole>
        ),
      },
    ],
  },
  {
    path: 'admin',
    handle: handle('Admin'),
    element: (
      <RequireRole roles={['Administrator']} fallback={<ForbiddenPage />}>
        {lazyPage(AdminLayout)}
      </RequireRole>
    ),
    children: [
      { index: true, element: lazyPage(AlertRulesTab) },
      { path: 'users', element: lazyPage(UsersTab) },
    ],
  },
  // Component gallery: development builds only.
  ...(import.meta.env.DEV ? [{ path: 'dev/ui', element: <UiKitPage />, handle: handle('UI kit') }] : []),
  { path: '*', element: <NotFoundPage />, handle: handle('Not found') },
];

/** Every page gets its own error element: a crash shows an error inside the shell, not a blank app. */
function withErrorElements(list: RouteObject[]): RouteObject[] {
  return list.map((route) => ({
    ...route,
    errorElement: route.errorElement ?? <RouteErrorPage />,
    children: route.children ? withErrorElements(route.children) : undefined,
  })) as RouteObject[];
}

export const routes: RouteObject[] = [
  {
    element: <Root />,
    errorElement: <RouteErrorPage />,
    children: [
      { path: 'login', element: <LoginPage /> },
      {
        path: '/',
        element: (
          <RequireAuth>
            <AppShell />
          </RequireAuth>
        ),
        errorElement: <RouteErrorPage />,
        children: withErrorElements(appRoutes),
      },
    ],
  },
];

export const createRouter = () => createBrowserRouter(routes);
