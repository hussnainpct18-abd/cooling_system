import { FilterX } from 'lucide-react';
import type { ReactNode } from 'react';
import { cn } from '../../lib/cn';
import { Badge } from './Badge';
import { GlassButton } from './GlassButton';
import { GlassPanel } from './GlassPanel';

/** Glass strip around filter controls, with the number of active filters and "Clear filters". */
export function FilterBar({
  children,
  activeCount,
  onClear,
  className,
}: {
  children: ReactNode;
  activeCount: number;
  onClear: () => void;
  className?: string;
}) {
  return (
    <GlassPanel className={cn('flex flex-col gap-3 p-4', className)} role="search" aria-label="Filters">
      <div className="flex flex-wrap items-end gap-4">{children}</div>
      <div className="flex items-center gap-3">
        <Badge tone={activeCount > 0 ? 'accent' : 'neutral'}>
          {activeCount === 0 ? 'No filters' : `${activeCount} active`}
        </Badge>
        <GlassButton
          icon={<FilterX size={16} aria-hidden="true" />}
          onClick={onClear}
          disabled={activeCount === 0}
          className="min-h-9"
        >
          Clear filters
        </GlassButton>
      </div>
    </GlassPanel>
  );
}
