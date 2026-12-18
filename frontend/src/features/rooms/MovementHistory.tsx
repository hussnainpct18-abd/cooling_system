import { ArrowDownToLine, ArrowUpFromLine } from 'lucide-react';
import { useRoomMovements } from '../../api/queries/rooms';
import type { Product, Room, StockMovement } from '../../api/types';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { DateRangePicker } from '../../components/ui/DateRangePicker';
import { EmptyState } from '../../components/ui/EmptyState';
import { FilterBar } from '../../components/ui/FilterBar';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Pagination } from '../../components/ui/Pagination';
import { Select } from '../../components/ui/Select';
import { formatStamp, zoneAbbreviation } from '../../lib/time';
import { toMovementParams, type MovementUrl } from './movementParams';
import { qty } from './roomFormat';

/** Paged movement history, newest first. Filters (product, direction, local days) are in the URL. */
export function MovementHistory({
  room,
  products,
  url,
  set,
}: {
  room: Room;
  products: Product[] | undefined;
  url: MovementUrl;
  set: (patch: Partial<MovementUrl>) => void;
}) {
  const params = toMovementParams(url, room.timeZone);
  const movements = useRoomMovements(room.id, params);
  const filterCount = [url.mvProduct, url.mvDir, url.mvFrom, url.mvTo].filter(Boolean).length;

  const columns: Column<StockMovement>[] = [
    {
      key: 'when',
      header: 'When',
      cell: (m) => <span className="num text-xs">{formatStamp(m.occurredAtUtc, room.timeZone)}</span>,
    },
    { key: 'product', header: 'Product', cell: (m) => m.productName },
    {
      key: 'direction',
      header: 'Direction',
      cell: (m) =>
        m.direction === 'In' ? (
          <Badge tone="ok" icon={<ArrowDownToLine size={12} aria-hidden="true" />}>
            In
          </Badge>
        ) : (
          <Badge tone="warning" icon={<ArrowUpFromLine size={12} aria-hidden="true" />}>
            Out
          </Badge>
        ),
    },
    {
      key: 'quantity',
      header: 'Quantity',
      className: 'text-right',
      cell: (m) => (
        <span className="num font-semibold">
          {m.direction === 'In' ? '+' : '−'}
          {qty(m.quantity)} {m.unit}
        </span>
      ),
    },
    {
      key: 'reference',
      header: 'Reference',
      cell: (m) => m.reference ?? <span className="text-muted">—</span>,
    },
    { key: 'by', header: 'Recorded by', cell: (m) => m.recordedByName },
  ];

  return (
    <GlassPanel className="p-4">
      <h2 className="label-caps text-sm">Movement history</h2>
      <FilterBar
        className="mt-3"
        activeCount={filterCount}
        onClear={() => set({ mvProduct: '', mvDir: '', mvFrom: '', mvTo: '', mvPage: '1' })}
      >
        <Select
          label="Product"
          value={url.mvProduct}
          placeholder="All products"
          options={(products ?? []).map((p) => ({ value: String(p.id), label: p.name }))}
          onChange={(mvProduct) => set({ mvProduct, mvPage: '1' })}
        />
        <Select
          label="Direction"
          value={url.mvDir}
          placeholder="In and out"
          options={[
            { value: 'In', label: 'In' },
            { value: 'Out', label: 'Out' },
          ]}
          onChange={(mvDir) => set({ mvDir, mvPage: '1' })}
        />
        <DateRangePicker
          legend="Days"
          from={url.mvFrom}
          to={url.mvTo}
          zoneLabel={zoneAbbreviation(room.timeZone)}
          onChange={({ from, to }) => set({ mvFrom: from, mvTo: to, mvPage: '1' })}
        />
      </FilterBar>

      <DataTable
        className="mt-3"
        caption={`Stock movements in ${room.code}`}
        columns={columns}
        rows={movements.data?.items}
        getRowId={(m) => m.id}
        loading={movements.isPending}
        error={movements.error}
        onRetry={() => void movements.refetch()}
        empty={
          <EmptyState title={filterCount > 0 ? 'No movements match these filters' : 'No movements yet'} />
        }
      />
      {movements.data && movements.data.totalCount > 0 && (
        <Pagination
          className="mt-3"
          page={params.page}
          pageSize={params.pageSize}
          total={movements.data.totalCount}
          onPageChange={(page) => set({ mvPage: String(page) })}
          onPageSizeChange={(size) => set({ mvSize: String(size), mvPage: '1' })}
        />
      )}
    </GlassPanel>
  );
}
