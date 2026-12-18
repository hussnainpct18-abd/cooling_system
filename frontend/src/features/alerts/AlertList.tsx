import { BellOff } from 'lucide-react';
import type { AlertListResponse } from '../../api/types';
import { DataTable } from '../../components/ui/DataTable';
import { EmptyState } from '../../components/ui/EmptyState';
import { Pagination } from '../../components/ui/Pagination';
import { cn } from '../../lib/cn';
import { useReducedMotion } from '../../lib/preferences';
import { alertColumns } from './alertColumns';
import { usePollState } from './useAlertPolling';

/** The alerts table + pagination. Rows that just arrived (or escalated to Critical) flash briefly. */
export function AlertList({
  data,
  isPending,
  error,
  onRetry,
  sort,
  onSortChange,
  selectedId,
  onOpen,
  onPageChange,
  onPageSizeChange,
  hasFilters,
}: {
  data: AlertListResponse | undefined;
  isPending: boolean;
  error: unknown;
  onRetry: () => void;
  sort: string;
  onSortChange: (sort: string) => void;
  selectedId: number | null;
  onOpen: (id: number) => void;
  onPageChange: (page: number) => void;
  onPageSizeChange: (size: number) => void;
  hasFilters: boolean;
}) {
  const { highlighted } = usePollState();
  const reducedMotion = useReducedMotion();

  return (
    <div className="flex min-h-0 flex-col gap-3">
      <DataTable
        caption="Alerts"
        columns={alertColumns}
        rows={data?.items}
        getRowId={(a) => a.id}
        loading={isPending}
        error={error}
        onRetry={onRetry}
        sort={sort}
        onSortChange={onSortChange}
        selectedId={selectedId}
        onOpen={(a) => onOpen(a.id)}
        rowClassName={(a) => cn(highlighted.has(a.id) && !reducedMotion && 'row-flash')}
        className="max-h-[65vh] lg:max-h-[calc(100vh-330px)]"
        empty={
          <EmptyState
            icon={<BellOff size={28} />}
            title={hasFilters ? 'No alerts match these filters' : 'No alerts'}
          >
            {hasFilters
              ? 'Try another state or clear the filters.'
              : 'Every room is inside its limits right now. New alerts appear here within a minute.'}
          </EmptyState>
        }
      />
      {data && data.totalCount > 0 && (
        <Pagination
          page={data.page}
          pageSize={data.pageSize}
          total={data.totalCount}
          onPageChange={onPageChange}
          onPageSizeChange={onPageSizeChange}
        />
      )}
    </div>
  );
}
