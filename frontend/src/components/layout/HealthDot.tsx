import { useHealth } from '../../api/queries/health';
import { cn } from '../../lib/cn';
import { relative } from '../../lib/time';
import { Tooltip } from '../ui/Tooltip';

const LABEL = { Healthy: 'API healthy', Degraded: 'API degraded', Unhealthy: 'API unhealthy' } as const;

/**
 * Dot + word showing GET /health (polled every 60 s). Hover or focus shows each check
 * ("mysql", "weather-freshness") with its message.
 */
export function HealthDot() {
  const { data, error, dataUpdatedAt, isPending } = useHealth();
  const status = error ? 'Unreachable' : (data?.status ?? 'Checking');
  const tone =
    status === 'Healthy'
      ? 'bg-ok'
      : status === 'Degraded'
        ? 'bg-warning'
        : status === 'Checking'
          ? 'bg-stale'
          : 'bg-critical';
  const label = error ? 'API unreachable' : data ? LABEL[data.status] : 'Checking API';

  return (
    <Tooltip
      content={
        <div className="flex flex-col gap-2">
          <p className="label-caps text-xs text-muted">System health</p>
          {error && <p>No answer from /health. The API may be stopped.</p>}
          {isPending && <p>Checking…</p>}
          {data?.checks.map((check) => (
            <div key={check.name}>
              <p className="font-semibold">
                {check.name}: <span className="font-normal">{check.status}</span>
              </p>
              {check.description && <p className="text-muted">{check.description}</p>}
            </div>
          ))}
          {dataUpdatedAt > 0 && (
            <p className="text-xs text-muted">Checked {relative(new Date(dataUpdatedAt))}</p>
          )}
        </div>
      }
    >
      {(describedBy) => (
        <button
          type="button"
          aria-describedby={describedBy}
          className="glass flex min-h-11 items-center gap-2 rounded-full px-3 text-xs font-semibold uppercase tracking-wide"
        >
          <span aria-hidden="true" className={cn('h-2.5 w-2.5 rounded-full', tone)} />
          <span className="hidden sm:inline">{label}</span>
          <span className="sr-only sm:hidden">{label}</span>
        </button>
      )}
    </Tooltip>
  );
}
