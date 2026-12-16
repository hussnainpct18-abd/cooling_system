import { Outlet, useMatches } from 'react-router';
import { useAuth } from '../../auth/useAuth';
import { Dock } from '../ui/Dock';
import { navItemsFor } from './navItems';
import { TopBar } from './TopBar';

export interface RouteHandle {
  title?: string;
}

/**
 * Frame around every signed-in page: dock + top bar + page. Pages may draw full-screen behind it
 * (the Overview globe does); the bars float on top.
 */
export function AppShell() {
  const { user } = useAuth();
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
      <div className="relative z-20 hidden p-4 pr-0 md:flex md:items-center">
        <Dock items={navItemsFor(user?.role)} />
      </div>
      <div className="relative flex min-w-0 flex-1 flex-col">
        <TopBar title={title} />
        <main id="main" tabIndex={-1} className="relative min-h-0 flex-1 pb-20 focus:outline-none md:pb-0">
          <Outlet />
        </main>
      </div>
      <div className="md:hidden">
        <Dock items={navItemsFor(user?.role)} />
      </div>
    </div>
  );
}
