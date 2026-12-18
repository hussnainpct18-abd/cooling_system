import { Outlet, useLocation, useNavigate } from 'react-router';
import { useDemoStatus } from '../../api/queries/demo';
import { useAuth } from '../../auth/useAuth';
import { PillTabs, type PillTab } from '../../components/ui/PillTabs';

type Tab = '/weather' | '/weather/readings' | '/weather/runs' | '/weather/evaluations' | '/weather/simulate';

/**
 * Weather section: PillTabs on top, the chosen page below (nested routes). "Simulate" is shown only to
 * Administrators AND only when GET /api/demo/status says the demo tool is on (404 = off).
 */
export function WeatherLayout() {
  const { pathname } = useLocation();
  const navigate = useNavigate();
  const { hasRole } = useAuth();
  const isAdmin = hasRole('Administrator');
  const demo = useDemoStatus(isAdmin);

  const tabs: PillTab<Tab>[] = [
    { value: '/weather', label: 'Cities' },
    { value: '/weather/readings', label: 'Readings' },
    { value: '/weather/runs', label: 'Fetch runs' },
    { value: '/weather/evaluations', label: 'Evaluations' },
  ];
  if (isAdmin && demo.data?.enabled) tabs.push({ value: '/weather/simulate', label: 'Simulate' });

  const current =
    tabs
      .map((t) => t.value)
      .filter((v) => v !== '/weather')
      .find((v) => pathname.startsWith(v)) ?? '/weather';

  return (
    <div className="h-full overflow-y-auto px-3 pb-6 pt-3 md:px-5">
      <div className="mb-3 max-w-full overflow-x-auto print:hidden">
        <PillTabs label="Weather sections" tabs={tabs} value={current} onChange={(to) => navigate(to)} />
      </div>
      <Outlet />
    </div>
  );
}
