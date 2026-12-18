import { Outlet, useLocation, useNavigate } from 'react-router';
import { useAuth } from '../../auth/useAuth';
import { PillTabs, type PillTab } from '../../components/ui/PillTabs';

type Tab = '/master-data' | '/master-data/rooms' | '/master-data/products';

const TABS: PillTab<Tab>[] = [
  { value: '/master-data', label: 'Locations' },
  { value: '/master-data/rooms', label: 'Rooms' },
  { value: '/master-data/products', label: 'Products' },
];

/** /master-data: Locations | Rooms | Products. Administrators edit; every other role reads. */
export function MasterDataLayout() {
  const { pathname } = useLocation();
  const navigate = useNavigate();
  const { hasRole } = useAuth();
  const current =
    TABS.map((t) => t.value)
      .filter((v) => v !== '/master-data')
      .find((v) => pathname.startsWith(v)) ?? '/master-data';

  return (
    <div className="h-full overflow-y-auto px-3 pb-6 pt-3 md:px-5">
      <div className="mb-3 flex flex-wrap items-center gap-3">
        <h2 className="label-caps text-xl">Master data</h2>
        <PillTabs label="Master data sections" tabs={TABS} value={current} onChange={(to) => navigate(to)} />
        {!hasRole('Administrator') && (
          <p className="text-sm text-muted">Read only: only an Administrator can change master data.</p>
        )}
      </div>
      <Outlet />
    </div>
  );
}
