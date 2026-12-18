import { AlertTriangle, CloudOff, Flame, Package, Snowflake, Droplets } from 'lucide-react';
import { Link } from 'react-router';
import type { EffectiveBound, Room, RoomConditions } from '../../api/types';
import { Badge } from '../../components/ui/Badge';
import { ErrorState } from '../../components/ui/ErrorState';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Skeleton } from '../../components/ui/Skeleton';
import { formatStamp } from '../../lib/time';
import { c, pct } from './roomFormat';

/**
 * The three "why" panels of a room: effective range, outside limits, next 48 h risk. Every number and
 * formula comes from GET /api/rooms/{id}/conditions: the frontend never re-calculates them.
 */
export function ConditionsPanels({
  room,
  conditions,
  isPending,
  error,
  onRetry,
}: {
  room: Room;
  conditions: RoomConditions | undefined;
  isPending: boolean;
  error: unknown;
  onRetry: () => void;
}) {
  if (error && !conditions) {
    return (
      <GlassPanel className="p-4">
        <ErrorState error={error} onRetry={onRetry} title="Could not load the room conditions" />
      </GlassPanel>
    );
  }
  if (isPending || !conditions) {
    return (
      <div className="grid gap-3 lg:grid-cols-3" aria-busy="true">
        {[0, 1, 2].map((i) => (
          <GlassPanel key={i} className="p-4">
            <Skeleton className="h-5 w-32" />
            <Skeleton className="mt-3 h-16 w-full" />
          </GlassPanel>
        ))}
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-3">
      {conditions.conflicts.length > 0 && <ConflictPanel conditions={conditions} />}
      <div className="grid gap-3 lg:grid-cols-3">
        <EffectivePanel room={room} conditions={conditions} />
        <LimitsPanel conditions={conditions} />
        <RiskPanel room={room} conditions={conditions} />
      </div>
    </div>
  );
}

export function ConflictPanel({ conditions }: { conditions: RoomConditions }) {
  return (
    <section
      aria-labelledby="conflict-title"
      className="rounded-panel border border-critical/60 bg-critical/15 p-4"
    >
      <h2 id="conflict-title" className="label-caps flex items-center gap-2 text-sm text-critical">
        <AlertTriangle size={16} aria-hidden="true" /> Requirement conflict
      </h2>
      <ul className="mt-2 flex flex-col gap-1 text-sm">
        {conditions.conflicts.map((conflict) => (
          <li key={conflict.measure}>{conflict.message}</li>
        ))}
      </ul>
      <p className="mt-2 text-xs text-muted">
        No setting can keep every product safe. Move one of the products to another room.
      </p>
    </section>
  );
}

function Bound({ label, bound, unit }: { label: string; bound: EffectiveBound; unit: '°C' | '%' }) {
  return (
    <div className="flex items-baseline justify-between gap-2">
      <dt className="text-muted">{label}</dt>
      <dd className="num text-right">
        <span className="font-semibold">{unit === '°C' ? c(bound.value) : pct(bound.value)}</span>
        <span className="block text-xs text-muted">
          {bound.productId ? bound.source : 'room requirement'}
        </span>
      </dd>
    </div>
  );
}

function EffectivePanel({ room, conditions }: { room: Room; conditions: RoomConditions }) {
  return (
    <GlassPanel className="p-4">
      <h2 className="label-caps text-sm">Effective range</h2>
      <p className="mt-1 text-xs text-muted">
        Room requirement since {formatStamp(conditions.requirement.effectiveFromUtc, room.timeZone)}, made
        stricter by the products in stock.
      </p>
      <dl className="mt-3 flex flex-col gap-2 text-sm">
        <Bound label="Min temperature" bound={conditions.minTemp} unit="°C" />
        <Bound label="Max temperature" bound={conditions.maxTemp} unit="°C" />
        <Bound label="Min humidity" bound={conditions.minHumidity} unit="%" />
        <Bound label="Max humidity" bound={conditions.maxHumidity} unit="%" />
      </dl>
      <div className="mt-3 flex flex-wrap items-center gap-1.5 text-xs">
        <Package size={14} aria-hidden="true" className="text-muted" />
        {conditions.stricterProducts.length === 0 ? (
          <span className="text-muted">No product makes it stricter.</span>
        ) : (
          <>
            <span className="text-muted">Stricter because of</span>
            {conditions.stricterProducts.map((p) => (
              <Badge key={p.productId} tone="accent">
                {p.name}
              </Badge>
            ))}
          </>
        )}
      </div>
    </GlassPanel>
  );
}

function LimitsPanel({ conditions }: { conditions: RoomConditions }) {
  const rows = [
    {
      icon: <Flame size={16} aria-hidden="true" />,
      label: 'Heat limit',
      value: c(conditions.heatLimitC),
      formula: conditions.heatFormula,
    },
    {
      icon: <Snowflake size={16} aria-hidden="true" />,
      label: 'Cold limit',
      value: c(conditions.coldLimitC),
      formula: conditions.coldFormula,
    },
    {
      icon: <Droplets size={16} aria-hidden="true" />,
      label: 'Humidity limit',
      value: pct(conditions.humidityLimitPct),
      formula: conditions.humidityFormula,
    },
  ];
  return (
    <GlassPanel className="p-4">
      <h2 className="label-caps text-sm">Outside limits</h2>
      <p className="mt-1 text-xs text-muted">The outside weather this room&apos;s equipment can handle.</p>
      <ul className="mt-3 flex flex-col gap-3 text-sm">
        {rows.map((r) => (
          <li key={r.label}>
            <p className="flex items-center gap-2">
              <span className="text-muted">{r.icon}</span>
              {r.label}
              <span className="num ml-auto text-base font-semibold">{r.value}</span>
            </p>
            <p className="mt-0.5 text-xs text-muted">{r.formula}</p>
          </li>
        ))}
      </ul>
    </GlassPanel>
  );
}

function RiskPanel({ room, conditions }: { room: Room; conditions: RoomConditions }) {
  const openAlerts = room.openCritical + room.openWarning;
  return (
    <GlassPanel className="p-4">
      <h2 className="label-caps text-sm">Next {conditions.nextRiskHours} h risk</h2>
      {conditions.weatherIsStale ? (
        <p className="mt-3 flex gap-2 text-sm text-warning">
          <CloudOff size={16} className="mt-0.5 shrink-0" aria-hidden="true" />
          The weather for {room.locationName} is out of date, so the risk is unknown (never assumed safe).
        </p>
      ) : conditions.nextRisk.length === 0 ? (
        <p className="mt-3 text-sm text-muted">
          No forecast hours stored for the next {conditions.nextRiskHours} h.
        </p>
      ) : (
        <ul className="mt-3 flex flex-col gap-2 text-sm">
          {conditions.nextRisk.map((r) => (
            <li key={r.family} className="flex gap-2">
              <Badge tone={r.exceedsLimit ? 'critical' : 'ok'}>{r.exceedsLimit ? 'Over' : 'OK'}</Badge>
              <span>
                {r.text}
                <span className="num block text-xs text-muted">
                  worst at {formatStamp(r.worstAtUtc, room.timeZone)}
                </span>
              </span>
            </li>
          ))}
        </ul>
      )}
      <Link
        to={`/alerts?locationId=${room.locationId}&roomId=${room.id}`}
        className="mt-4 inline-flex min-h-11 items-center text-sm font-semibold text-accent hover:underline"
      >
        {openAlerts === 0 ? 'No open alerts. See alert history' : `See ${openAlerts} open alert(s)`}
      </Link>
    </GlassPanel>
  );
}
