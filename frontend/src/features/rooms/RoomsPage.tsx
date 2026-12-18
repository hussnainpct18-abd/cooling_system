import { AlertTriangle } from 'lucide-react';
import { Link, useNavigate } from 'react-router';
import { useLocations } from '../../api/queries/locations';
import { useRoomList } from '../../api/queries/rooms';
import type { Room, RoomStatus } from '../../api/types';
import { useAuth } from '../../auth/useAuth';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { EmptyState } from '../../components/ui/EmptyState';
import { FilterBar } from '../../components/ui/FilterBar';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Pagination } from '../../components/ui/Pagination';
import { SearchInput } from '../../components/ui/SearchInput';
import { Select } from '../../components/ui/Select';
import { applyClientTable, nextSort, sortProps } from '../../lib/clientTable';
import { useUrlState } from '../../lib/useUrlState';
import { c, rangeC, rangeP, ROOM_STATUSES } from './roomFormat';
import { RoomStatusBadge } from './roomUi';

const DEFAULTS = { q: '', locationId: '', status: '', sort: 'code', page: '1', pageSize: '25' };

/**
 * /rooms: every room with its effective range, outside limits and open alerts. Search, city and status
 * filters go to the API; sort and paging are in the URL. A Room operator only gets their assigned rooms
 * (the API filters, this page just shows what it gets).
 */
export function RoomsPage() {
  const [url, set] = useUrlState(DEFAULTS);
  const navigate = useNavigate();
  const { hasRole } = useAuth();
  const locations = useLocations();
  const status = ROOM_STATUSES.includes(url.status as RoomStatus) ? (url.status as RoomStatus) : undefined;
  const list = useRoomList({
    locationId: url.locationId ? Number(url.locationId) : undefined,
    status,
    search: url.q || undefined,
  });

  // Search is sent to the API, so the client step only sorts and pages.
  const table = applyClientTable(list.data, { ...url, q: '' }, () => '', sortValue);
  const filterCount = [url.q, url.locationId, url.status].filter(Boolean).length;

  const columns: Column<Room>[] = [
    {
      key: 'code',
      header: 'Room',
      sortValue: 'code',
      cell: (r) => (
        <Link
          to={`/rooms/${r.id}`}
          className="font-semibold hover:text-accent"
          onClick={(e) => e.stopPropagation()}
        >
          {r.code}
          <span className="block text-xs font-normal text-muted">{r.name}</span>
        </Link>
      ),
    },
    { key: 'city', header: 'City', sortValue: 'city', cell: (r) => r.locationName },
    {
      key: 'status',
      header: 'Status',
      cell: (r) => <RoomStatusBadge status={r.status} isActive={r.isActive} />,
    },
    {
      key: 'range',
      header: 'Effective range',
      cell: (r) =>
        r.effective ? (
          <span className="num">
            {rangeC(r.effective.minTempC, r.effective.maxTempC)}
            <span className="block text-xs text-muted">
              {rangeP(r.effective.minHumidityPct, r.effective.maxHumidityPct)}
            </span>
            {r.effective.hasConflict && (
              <Badge tone="critical" icon={<AlertTriangle size={12} aria-hidden="true" />} className="mt-1">
                Conflict
              </Badge>
            )}
          </span>
        ) : (
          <span className="text-muted">No requirement</span>
        ),
    },
    {
      key: 'heat',
      header: 'Outside limits',
      sortValue: 'heat',
      cell: (r) => (
        <span className="num">
          heat {c(r.heatLimitC)}
          <span className="block text-xs text-muted">cold {c(r.coldLimitC)}</span>
        </span>
      ),
    },
    {
      key: 'alerts',
      header: 'Open alerts',
      sortValue: 'alerts',
      cell: (r) =>
        r.openCritical + r.openWarning === 0 ? (
          <span className="text-muted">None</span>
        ) : (
          <Link
            to={`/alerts?locationId=${r.locationId}&roomId=${r.id}`}
            onClick={(e) => e.stopPropagation()}
            className="flex flex-wrap gap-1"
          >
            {r.openCritical > 0 && <Badge tone="critical">{r.openCritical} critical</Badge>}
            {r.openWarning > 0 && <Badge tone="warning">{r.openWarning} warning</Badge>}
            <span className="sr-only">open alerts in {r.code}</span>
          </Link>
        ),
    },
  ];

  return (
    <div className="h-full overflow-y-auto px-3 pb-6 pt-3 md:px-5">
      <FilterBar
        activeCount={filterCount}
        onClear={() => set({ q: '', locationId: '', status: '', page: '1' })}
        className="mb-3"
      >
        <SearchInput
          label="Search rooms"
          value={url.q}
          placeholder="Code or name"
          onChange={(q) => set({ q, page: '1' }, { replace: true })}
        />
        <Select
          label="City"
          value={url.locationId}
          placeholder="All cities"
          options={(locations.data ?? []).map((l) => ({ value: String(l.id), label: l.name }))}
          onChange={(locationId) => set({ locationId, page: '1' })}
        />
        <Select
          label="Status"
          value={url.status}
          placeholder="Any status"
          options={ROOM_STATUSES.map((s) => ({ value: s, label: s }))}
          onChange={(value) => set({ status: value, page: '1' })}
        />
      </FilterBar>

      <GlassPanel className="p-3">
        <DataTable
          caption="Rooms"
          columns={columns}
          rows={table.rows}
          getRowId={(r) => r.id}
          loading={list.isPending}
          error={list.error}
          onRetry={() => void list.refetch()}
          {...sortProps(url.sort)}
          onSortChange={(key) => set({ sort: nextSort(url.sort, key), page: '1' })}
          onOpen={(r) => navigate(`/rooms/${r.id}`)}
          empty={
            <EmptyState title={filterCount > 0 ? 'No rooms match these filters' : 'No rooms yet'}>
              {filterCount === 0 &&
                (hasRole('RoomOperator')
                  ? 'You are not assigned to any room yet. Ask an administrator to assign you.'
                  : hasRole('Administrator')
                    ? 'Create one under Master data > Rooms.'
                    : 'An administrator has not created any rooms yet.')}
            </EmptyState>
          }
        />
        {table.total > table.pageSize && (
          <Pagination
            className="mt-3"
            page={table.page}
            pageSize={table.pageSize}
            total={table.total}
            onPageChange={(page) => set({ page: String(page) })}
            onPageSizeChange={(pageSize) => set({ pageSize: String(pageSize), page: '1' })}
          />
        )}
      </GlassPanel>
    </div>
  );
}

function sortValue(r: Room, key: string) {
  switch (key) {
    case 'city':
      return r.locationName;
    case 'heat':
      return r.heatLimitC;
    case 'alerts':
      return r.openCritical * 1000 + r.openWarning; // critical first, then warning
    default:
      return r.code;
  }
}
