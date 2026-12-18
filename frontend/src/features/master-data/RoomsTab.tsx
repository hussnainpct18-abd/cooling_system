import { useState } from 'react';
import { useNavigate } from 'react-router';
import { isApiError } from '../../api/errors';
import { useDeactivateRoom, useRoomList } from '../../api/queries/rooms';
import type { Room } from '../../api/types';
import { useAuth } from '../../auth/useAuth';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { ConfirmDialog } from '../../components/ui/Dialog';
import { EmptyState } from '../../components/ui/EmptyState';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Pagination } from '../../components/ui/Pagination';
import { applyClientTable, nextSort, sortProps } from '../../lib/clientTable';
import { useUrlState } from '../../lib/useUrlState';
import { RoomFormDialog } from '../rooms/RoomFormDialog';
import { c, pct } from '../rooms/roomFormat';
import { RoomStatusBadge } from '../rooms/roomUi';
import { RowButton, TableToolbar } from './TableToolbar';
import { ROOM_TABLE_DEFAULTS } from './tableDefaults';

/** /master-data/rooms: room master data (codes, capacities). Stock and requirements are on the room page. */
export function RoomsTab() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('Administrator');
  const navigate = useNavigate();
  const list = useRoomList({ includeInactive: isAdmin || undefined });
  const [url, set] = useUrlState(ROOM_TABLE_DEFAULTS);
  const [editing, setEditing] = useState<Room | 'new' | null>(null);
  const [deactivating, setDeactivating] = useState<Room | null>(null);
  const [deactivateError, setDeactivateError] = useState<string>();
  const deactivate = useDeactivateRoom();

  const table = applyClientTable(
    list.data,
    url,
    (r) => `${r.code} ${r.name} ${r.locationName}`,
    (r, key) => (key === 'city' ? r.locationName : key === 'cooling' ? r.coolingCapacityC : r.code),
  );

  const columns: Column<Room>[] = [
    {
      key: 'code',
      header: 'Room',
      sortValue: 'code',
      cell: (r) => (
        <span className="font-semibold">
          {r.code}
          <span className="block text-xs font-normal text-muted">{r.name}</span>
        </span>
      ),
    },
    { key: 'city', header: 'City', sortValue: 'city', cell: (r) => r.locationName },
    {
      key: 'status',
      header: 'Status',
      cell: (r) => <RoomStatusBadge status={r.status} isActive={r.isActive} />,
    },
    {
      key: 'storage',
      header: 'Storage capacity',
      cell: (r) =>
        r.storageCapacity ? (
          `${Number(r.storageCapacity)} ${r.capacityUnit ?? ''}`
        ) : (
          <span className="text-muted">—</span>
        ),
    },
    {
      key: 'cooling',
      header: 'Cooling / heating / dehumidify',
      sortValue: 'cooling',
      cell: (r) => (
        <span className="num">
          {c(r.coolingCapacityC)} / {c(r.heatingCapacityC)} / {pct(r.dehumidifyCapacityPct)}
        </span>
      ),
    },
    ...(isAdmin
      ? [
          {
            key: 'actions',
            header: 'Actions',
            cell: (r: Room) =>
              r.isActive ? (
                <div className="flex flex-wrap">
                  <RowButton label={`Edit ${r.code}`} onClick={() => setEditing(r)}>
                    Edit
                  </RowButton>
                  <RowButton label={`Deactivate ${r.code}`} danger onClick={() => setDeactivating(r)}>
                    Deactivate
                  </RowButton>
                </div>
              ) : (
                <span className="text-xs text-muted">Deactivated</span>
              ),
          },
        ]
      : []),
  ];

  return (
    <GlassPanel className="p-3">
      <TableToolbar
        searchLabel="Search rooms"
        q={url.q}
        onSearch={(q) => set({ q, page: '1' }, { replace: true })}
        newLabel="New room"
        onNew={() => setEditing('new')}
      />
      <DataTable
        caption="Rooms master data"
        columns={columns}
        rows={table.rows}
        getRowId={(r) => r.id}
        loading={list.isPending}
        error={list.error}
        onRetry={() => void list.refetch()}
        {...sortProps(url.sort)}
        onSortChange={(key) => set({ sort: nextSort(url.sort, key), page: '1' })}
        onOpen={(r) => navigate(`/rooms/${r.id}`)}
        empty={<EmptyState title={url.q ? 'No room matches' : 'No rooms yet'} />}
      />
      {table.total > 25 && (
        <Pagination
          className="mt-3"
          page={table.page}
          pageSize={table.pageSize}
          total={table.total}
          onPageChange={(page) => set({ page: String(page) })}
          onPageSizeChange={(size) => set({ pageSize: String(size), page: '1' })}
        />
      )}

      <RoomFormDialog
        room={editing === 'new' ? undefined : (editing ?? undefined)}
        open={editing !== null}
        onClose={() => setEditing(null)}
      />
      <ConfirmDialog
        open={deactivating !== null}
        title={`Deactivate ${deactivating?.code ?? ''}?`}
        confirmLabel="Deactivate"
        busy={deactivate.isPending}
        onCancel={() => {
          setDeactivating(null);
          setDeactivateError(undefined);
        }}
        onConfirm={() =>
          deactivating &&
          deactivate.mutate(deactivating.id, {
            onSuccess: () => setDeactivating(null),
            onError: (e) => setDeactivateError(isApiError(e) ? e.userMessage : 'Could not deactivate.'),
          })
        }
      >
        <p>
          The rule engine stops checking the room and its open alerts are resolved. Its history (stock
          movements, requirements, alerts) is kept. Only an empty room can be deactivated.
        </p>
        {deactivateError && (
          <p role="alert" className="mt-2 text-critical">
            {deactivateError}
          </p>
        )}
      </ConfirmDialog>
    </GlassPanel>
  );
}
