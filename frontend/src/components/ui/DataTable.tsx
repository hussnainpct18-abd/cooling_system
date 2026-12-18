import { ArrowDown, ArrowUpDown } from 'lucide-react';
import { useRef, type KeyboardEvent, type ReactNode } from 'react';
import { cn } from '../../lib/cn';
import { EmptyState } from './EmptyState';
import { ErrorState } from './ErrorState';
import { Skeleton } from './Skeleton';

export interface Column<T> {
  key: string;
  header: string;
  cell: (row: T) => ReactNode;
  /** When set, the header is a sort button for this API sort value. */
  sortValue?: string;
  className?: string;
}

/**
 * A real <table> (so screen readers announce rows and columns) with:
 * - sortable headers: buttons with aria-sort on the <th>; sorting itself is done by the API;
 * - selectable rows: click, or keyboard Up/Down to move and Enter to open;
 * - a sticky header inside a scroll box (horizontal scroll on small screens);
 * - skeleton rows while loading, EmptyState when empty, ErrorState with Retry on failure.
 */
export function DataTable<T>({
  caption,
  columns,
  rows,
  getRowId,
  loading = false,
  error,
  onRetry,
  empty,
  sort,
  sortDirection = 'descending',
  onSortChange,
  selectedId,
  onOpen,
  rowClassName,
  className,
}: {
  caption: string;
  columns: Column<T>[];
  rows: T[] | undefined;
  getRowId: (row: T) => string | number;
  loading?: boolean;
  error?: unknown;
  onRetry?: () => void;
  empty?: ReactNode;
  sort?: string;
  /** Direction of the active sort (API lists sort descending; client-sorted tables may sort A to Z). */
  sortDirection?: 'ascending' | 'descending';
  onSortChange?: (sortValue: string) => void;
  selectedId?: string | number | null;
  onOpen?: (row: T) => void;
  rowClassName?: (row: T) => string | undefined;
  className?: string;
}) {
  const bodyRef = useRef<HTMLTableSectionElement>(null);

  function onRowKeyDown(event: KeyboardEvent<HTMLTableRowElement>, row: T) {
    const rowsEls = Array.from(bodyRef.current?.querySelectorAll<HTMLTableRowElement>('tr[data-row]') ?? []);
    const index = rowsEls.indexOf(event.currentTarget);
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      rowsEls[index + (event.key === 'ArrowDown' ? 1 : -1)]?.focus();
    } else if (event.key === 'Enter' && onOpen) {
      event.preventDefault();
      onOpen(row);
    }
  }

  if (error && !rows) {
    return <ErrorState error={error} onRetry={onRetry} />;
  }

  const showSkeleton = loading && !rows;

  return (
    <div className={cn('overflow-auto rounded-control', className)}>
      <table className="w-full min-w-[640px] border-separate border-spacing-0 text-left text-sm">
        <caption className="sr-only">{caption}</caption>
        <thead>
          <tr>
            {columns.map((col) => {
              const active = col.sortValue !== undefined && sort === col.sortValue;
              return (
                <th
                  key={col.key}
                  scope="col"
                  aria-sort={col.sortValue ? (active ? sortDirection : 'none') : undefined}
                  className={cn(
                    'label-caps sticky top-0 z-10 border-b border-glass-border bg-[rgba(22,24,29,0.95)] px-3 py-2.5 text-xs font-semibold text-muted',
                    col.className,
                  )}
                >
                  {col.sortValue && onSortChange ? (
                    <button
                      type="button"
                      onClick={() => onSortChange(col.sortValue!)}
                      className={cn('inline-flex items-center gap-1 uppercase', active && 'text-text')}
                    >
                      {col.header}
                      {active ? (
                        <ArrowDown
                          size={14}
                          aria-hidden="true"
                          className={sortDirection === 'ascending' ? 'rotate-180' : undefined}
                        />
                      ) : (
                        <ArrowUpDown size={14} aria-hidden="true" className="opacity-50" />
                      )}
                      <span className="sr-only">
                        {active
                          ? sortDirection === 'ascending'
                            ? '(sorted A to Z, lowest first)'
                            : '(sorted, newest or highest first)'
                          : '(sort)'}
                      </span>
                    </button>
                  ) : (
                    col.header
                  )}
                </th>
              );
            })}
          </tr>
        </thead>
        <tbody ref={bodyRef}>
          {showSkeleton &&
            Array.from({ length: 6 }, (_, i) => (
              <tr key={`skeleton-${i}`} aria-hidden="true">
                {columns.map((col) => (
                  <td key={col.key} className="border-b border-glass-border px-3 py-3">
                    <Skeleton className="h-4 w-full max-w-[140px]" />
                  </td>
                ))}
              </tr>
            ))}
          {rows?.map((row) => {
            const id = getRowId(row);
            const selected =
              selectedId !== undefined && selectedId !== null && String(selectedId) === String(id);
            return (
              <tr
                key={id}
                data-row
                tabIndex={onOpen ? 0 : undefined}
                aria-current={selected ? 'true' : undefined}
                onClick={onOpen ? () => onOpen(row) : undefined}
                onKeyDown={onOpen ? (e) => onRowKeyDown(e, row) : undefined}
                className={cn(
                  'transition-colors duration-150',
                  onOpen && 'cursor-pointer hover:bg-white/5 focus-visible:bg-white/10',
                  selected && 'bg-white/10',
                  rowClassName?.(row),
                )}
              >
                {columns.map((col) => (
                  <td
                    key={col.key}
                    className={cn('border-b border-glass-border px-3 py-2.5 align-top', col.className)}
                  >
                    {col.cell(row)}
                  </td>
                ))}
              </tr>
            );
          })}
        </tbody>
      </table>
      {rows && rows.length === 0 && (empty ?? <EmptyState title="Nothing here" />)}
      {error && rows ? (
        <p role="alert" className="p-3 text-sm text-critical">
          Could not refresh. Showing the last loaded data.
        </p>
      ) : null}
    </div>
  );
}
