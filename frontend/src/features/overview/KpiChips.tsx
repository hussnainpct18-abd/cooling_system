import { Badge } from '../../components/ui/Badge';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { cn } from '../../lib/cn';

/**
 * Only numbers the backend really has. Alert counts ("3 critical") need the alerts API (Part 2), so they
 * are not shown rather than faked.
 */
export function KpiChips({ fresh, total, loading }: { fresh: number; total: number; loading: boolean }) {
  const allFresh = fresh === total && total > 0;
  return (
    <GlassPanel className="flex items-center gap-3 px-4 py-2.5" aria-live="polite">
      <span className="label-caps text-xs text-muted">Fresh weather</span>
      <span className={cn('num text-lg font-semibold', loading && 'text-muted')}>
        {loading ? '…' : `${fresh} of ${total}`}
      </span>
      {!loading && total > 0 && (
        <Badge tone={allFresh ? 'ok' : 'stale'}>{allFresh ? 'All fresh' : `${total - fresh} stale`}</Badge>
      )}
    </GlassPanel>
  );
}
