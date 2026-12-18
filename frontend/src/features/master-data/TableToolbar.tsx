import { Plus } from 'lucide-react';
import type { ReactNode } from 'react';
import { RequireRole } from '../../auth/RequireRole';
import { AccentButton } from '../../components/ui/GlassButton';
import { SearchInput } from '../../components/ui/SearchInput';

/** Search box + the Administrator's "New …" button, above every master-data table. */
export function TableToolbar({
  searchLabel,
  q,
  onSearch,
  newLabel,
  onNew,
  children,
}: {
  searchLabel: string;
  q: string;
  onSearch: (q: string) => void;
  newLabel: string;
  onNew: () => void;
  children?: ReactNode;
}) {
  return (
    <div className="mb-3 flex flex-wrap items-end justify-between gap-3">
      <div className="flex flex-wrap items-end gap-3">
        <SearchInput label={searchLabel} value={q} onChange={onSearch} placeholder="Type to filter" />
        {children}
      </div>
      <RequireRole roles={['Administrator']}>
        <AccentButton icon={<Plus size={16} aria-hidden="true" />} onClick={onNew}>
          {newLabel}
        </AccentButton>
      </RequireRole>
    </div>
  );
}

/** Small row buttons (Edit, Deactivate…). They stop the click so the row itself does not open. */
export function RowButton({
  children,
  onClick,
  danger = false,
  label,
}: {
  children: ReactNode;
  onClick: () => void;
  danger?: boolean;
  label: string;
}) {
  return (
    <button
      type="button"
      aria-label={label}
      onClick={(e) => {
        e.stopPropagation();
        onClick();
      }}
      className={
        'min-h-11 rounded-full px-3 text-xs font-semibold uppercase tracking-wide hover:bg-white/10 ' +
        (danger ? 'text-critical' : 'text-accent')
      }
    >
      {children}
    </button>
  );
}
