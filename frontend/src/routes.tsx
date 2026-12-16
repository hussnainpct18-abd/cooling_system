import { createBrowserRouter, type RouteObject } from 'react-router';
import { Root } from './Root';
import { RequireAuth } from './auth/RequireAuth';
import { RequireRole } from './auth/RequireRole';
import { AppShell, type RouteHandle } from './components/layout/AppShell';
import { UiKitPage } from './features/dev/UiKitPage';
import { LoginPage } from './features/auth/LoginPage';
import { OverviewPage } from './features/overview/OverviewPage';
import { AdminPage, AlertsPage, RoomsPage, WeatherPage } from './features/placeholders/NotBuiltPage';
import { NotFoundPage } from './features/placeholders/NotFoundPage';
import { RouteErrorPage } from './features/placeholders/RouteErrorPage';

const handle = (title: string): RouteHandle => ({ title });

const appRoutes: RouteObject[] = [
  { index: true, element: <OverviewPage />, handle: handle('Overview') },
  { path: 'alerts', element: <AlertsPage />, handle: handle('Alerts') },
  { path: 'rooms', element: <RoomsPage />, handle: handle('Rooms') },
  { path: 'weather', element: <WeatherPage />, handle: handle('Weather') },
  {
    path: 'admin',
    handle: handle('Admin'),
    element: (
      <RequireRole roles={['Administrator']} fallback={<NotFoundPage />}>
        <AdminPage />
      </RequireRole>
    ),
  },
  // Component gallery: development builds only.
  ...(import.meta.env.DEV ? [{ path: 'dev/ui', element: <UiKitPage />, handle: handle('UI kit') }] : []),
  { path: '*', element: <NotFoundPage />, handle: handle('Not found') },
];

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
        children: appRoutes,
      },
    ],
  },
];

export const createRouter = () => createBrowserRouter(routes);
