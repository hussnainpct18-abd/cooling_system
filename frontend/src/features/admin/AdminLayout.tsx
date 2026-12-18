import { Outlet, useLocation, useNavigate } from 'react-router';
import { PillTabs, type PillTab } from '../../components/ui/PillTabs';

type Tab = '/admin' | '/admin/users';

const TABS: PillTab<Tab>[] = [
  { value: '/admin', label: 'Alert rules' },
  { value: '/admin/users', label: 'Users' },
];

/** /admin: Administrator only (the route is wrapped in RequireRole and the API answers 403 to anyone else). */
export function AdminLayout() {
  const { pathname } = useLocation();
  const navigate = useNavigate();
  const current: Tab = pathname.startsWith('/admin/users') ? '/admin/users' : '/admin';
  return (
    <div className="h-full overflow-y-auto px-3 pb-6 pt-3 md:px-5">
      <div className="mb-3 flex flex-wrap items-center gap-3">
        <h2 className="label-caps text-xl">Admin</h2>
        <PillTabs label="Admin sections" tabs={TABS} value={current} onChange={(to) => navigate(to)} />
      </div>
      <Outlet />
    </div>
  );
}
