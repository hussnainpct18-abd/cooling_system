import { Outlet, useMatches } from 'react-router';
import { useAlertSummary } from '../../api/queries/alerts';
import { useAuth } from '../../auth/useAuth';
import { useAlertPolling } from '../../features/alerts/useAlertPolling';
import { Dock } from '../ui/Dock';
import { navItemsFor } from './navItems';
import { TopBar } from './TopBar';

export interface RouteHandle {
  title?: string;
}

/**
 * Frame around every signed-in page: dock + top bar + page. Pages may draw full-screen behind it
 * (the Overview globe does); the bars float on top. It also runs the alert poller (one per tab, for every
 * page) and the summary query behind the dock badge.
 */
export function AppShell() {
  const { user } = useAuth();
  const summary = useAlertSummary();
  useAlertPolling(Boolean(user));
  const nav = navItemsFor(user?.role, summary.data?.criticalOpen ?? 0);
  const matches = useMatches();
  const title =
    [...matches]
      .reverse()
      .map((m) => (m.handle as RouteHandle | undefined)?.title)
      .find(Boolean) ?? 'ColdWatch';

  return (
    <div className="relative flex h-full min-h-0">
      <a
        href="#main"
        className="sr-only z-50 rounded-control bg-accent px-3 py-2 text-on-accent focus:not-sr-only focus:fixed focus:left-3 focus:top-3"
      >
        Skip to content
      </a>
      <div className="relative z-20 hidden p-4 pr-0 md:flex md:items-center print:hidden">
        <Dock items={nav} />
      </div>
      <div className="relative flex min-w-0 flex-1 flex-col">
        <TopBar title={title} />
        <main id="main" tabIndex={-1} className="relative min-h-0 flex-1 pb-20 focus:outline-none md:pb-0">
          <Outlet />
        </main>
      </div>
      <div className="md:hidden print:hidden">
        <Dock items={nav} />
      </div>
    </div>
  );
}
