import { Link } from 'react-router';
import { useAlertSummary } from '../../api/queries/alerts';
import { Badge } from '../../components/ui/Badge';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { cn } from '../../lib/cn';

/** Only numbers the backend really has: weather freshness here, alert counts in AlertKpiChips below. */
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

/** Open Critical / Warning counts (GET /api/alerts/summary). Each chip opens the filtered Alerts page. */
export function AlertKpiChips() {
  const { data } = useAlertSummary();
  if (!data) return null;
  const chip = 'glass flex min-h-11 items-center gap-2 rounded-panel px-4 py-2 hover:bg-white/10';
  return (
    <>
      <Link to="/alerts?state=Open&severity=Critical" className={chip}>
        <span className="h-2.5 w-2.5 rounded-full bg-critical" aria-hidden="true" />
        <span className="num text-lg font-semibold">{data.criticalOpen}</span>
        <span className="label-caps text-xs text-muted">Critical open</span>
      </Link>
      <Link to="/alerts?state=Open&severity=Warning" className={chip}>
        <span className="h-2.5 w-2.5 rounded-full bg-warning" aria-hidden="true" />
        <span className="num text-lg font-semibold">{data.warningOpen}</span>
        <span className="label-caps text-xs text-muted">Warning open</span>
      </Link>
    </>
  );
}
