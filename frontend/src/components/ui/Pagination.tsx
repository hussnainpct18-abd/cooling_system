import { ChevronLeft, ChevronRight } from 'lucide-react';
import { cn } from '../../lib/cn';
import { GlassButton } from './GlassButton';
import { Select } from './Select';

const PAGE_SIZES = [25, 50, 100] as const;

/** "1–50 of 128", previous/next and the page size (25/50/100). Paging is done by the API. */
export function Pagination({
  page,
  pageSize,
  total,
  onPageChange,
  onPageSizeChange,
  className,
}: {
  page: number;
  pageSize: number;
  total: number;
  onPageChange: (page: number) => void;
  onPageSizeChange: (pageSize: number) => void;
  className?: string;
}) {
  const first = total === 0 ? 0 : (page - 1) * pageSize + 1;
  const last = Math.min(page * pageSize, total);
  const lastPage = Math.max(1, Math.ceil(total / pageSize));

  return (
    <nav
      aria-label="Pagination"
      className={cn('flex flex-wrap items-center justify-between gap-3', className)}
    >
      <p className="num text-sm text-muted" aria-live="polite">
        {first}–{last} of {total}
      </p>
      <div className="flex items-center gap-2">
        <Select
          label="Rows per page"
          hideLabel
          value={String(pageSize)}
          onChange={(v) => onPageSizeChange(Number(v))}
          options={PAGE_SIZES.map((s) => ({ value: String(s), label: `${s} / page` }))}
        />
        <GlassButton
          iconOnly
          aria-label="Previous page"
          icon={<ChevronLeft size={18} aria-hidden="true" />}
          disabled={page <= 1}
          onClick={() => onPageChange(page - 1)}
        />
        <span className="num text-sm text-muted">
          {page} / {lastPage}
        </span>
        <GlassButton
          iconOnly
          aria-label="Next page"
          icon={<ChevronRight size={18} aria-hidden="true" />}
          disabled={page >= lastPage}
          onClick={() => onPageChange(page + 1)}
        />
      </div>
    </nav>
  );
}
