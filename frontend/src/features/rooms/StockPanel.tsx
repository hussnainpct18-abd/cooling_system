import { useId } from 'react';
import { useRoomStock } from '../../api/queries/rooms';
import type { Room, StockItem } from '../../api/types';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { EmptyState } from '../../components/ui/EmptyState';
import { GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { formatStamp, toLocalInputValue, zonedTimeToUtc, zoneAbbreviation } from '../../lib/time';
import { qty, rangeC, rangeP } from './roomFormat';

/**
 * Current stock, or stock "as of" a past moment. The picker is the room's LOCAL time; it is turned into
 * UTC before it goes to the API (?asOfUtc=...). The URL keeps the local value (?asOf=2026-12-17T14:00).
 */
export function StockPanel({
  room,
  asOf,
  onAsOfChange,
}: {
  room: Room;
  asOf: string;
  onAsOfChange: (value: string) => void;
}) {
  const inputId = useId();
  const asOfUtc = asOf ? zonedTimeToUtc(asOf, room.timeZone).toISOString() : undefined;
  const stock = useRoomStock(room.id, asOfUtc);
  const now = toLocalInputValue(new Date(), room.timeZone);

  const columns: Column<StockItem>[] = [
    {
      key: 'product',
      header: 'Product',
      cell: (s) => <span className="font-semibold">{s.productName}</span>,
    },
    {
      key: 'quantity',
      header: 'Quantity',
      className: 'text-right',
      cell: (s) => (
        <span className="num font-semibold">
          {qty(s.quantity)} {s.unit}
        </span>
      ),
    },
    {
      key: 'needs',
      header: 'Needs',
      cell: (s) => (
        <span className="num text-xs">
          {rangeC(s.minTempC, s.maxTempC)}
          <span className="block text-muted">{rangeP(s.minHumidityPct, s.maxHumidityPct)}</span>
        </span>
      ),
    },
    {
      key: 'last',
      header: 'Last movement',
      cell: (s) => <span className="num text-xs">{formatStamp(s.lastMovementAtUtc, room.timeZone)}</span>,
    },
  ];

  return (
    <GlassPanel className="p-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h2 className="label-caps text-sm">{asOf ? 'Stock as of' : 'Current stock'}</h2>
          {stock.data && (
            <p className="num text-xs text-muted">{formatStamp(stock.data.asOfUtc, room.timeZone)}</p>
          )}
        </div>
        <div className="flex items-end gap-2">
          <div className="flex flex-col gap-1.5">
            <label htmlFor={inputId} className="label-caps text-xs text-muted">
              As of ({zoneAbbreviation(room.timeZone)})
            </label>
            <input
              id={inputId}
              type="datetime-local"
              value={asOf}
              max={now}
              onChange={(e) => onAsOfChange(e.target.value)}
              className="min-h-11 rounded-control border border-glass-border bg-black/30 px-3 text-sm text-text focus:border-accent focus:outline-none"
            />
          </div>
          {asOf && <GlassButton onClick={() => onAsOfChange('')}>Now</GlassButton>}
        </div>
      </div>

      <DataTable
        className="mt-3"
        caption={asOf ? `Stock in ${room.code} as of the chosen time` : `Current stock in ${room.code}`}
        columns={columns}
        rows={stock.data?.items}
        getRowId={(s) => s.productId}
        loading={stock.isPending}
        error={stock.error}
        onRetry={() => void stock.refetch()}
        empty={
          <EmptyState title={asOf ? 'The room was empty then' : 'The room is empty'}>
            {asOf
              ? 'No product had a quantity above zero at that time.'
              : 'Record a movement IN to add stock.'}
          </EmptyState>
        }
      />
      <p className="mt-3 text-xs text-muted">
        Stock is never edited: it is the sum of every movement in minus every movement out, up to the chosen
        time. To correct a mistake, record a movement the other way.
      </p>
    </GlassPanel>
  );
}
