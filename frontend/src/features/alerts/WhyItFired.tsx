import { Info } from 'lucide-react';
import type { AlertSnapshot } from '../../api/types';
import { SeverityBadge } from '../../components/ui/AlertBadges';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { KeyValueGrid } from '../../components/ui/KeyValueGrid';
import { formatBoth, formatDateTimeLocal } from '../../lib/time';
import { ValueBar } from './ValueBar';

function fmt(value: number | null | undefined, unit: string): string {
  if (value === null || value === undefined) return '—';
  return unit === '°C'
    ? `${value.toFixed(1)} °C`
    : unit === '%'
      ? `${Math.round(value)}%`
      : `${value} ${unit}`;
}

/**
 * "Why it fired", built ONLY from the snapshot the API stored when the alert was raised: the value, the
 * limit, the formula, the room's limits and the rule settings at that moment.
 */
export function WhyItFired({ snapshot, timeZone }: { snapshot: AlertSnapshot; timeZone: string }) {
  const measure = snapshot.measure === 'DataAge' ? 'Data age' : snapshot.measure;
  const over =
    snapshot.value !== null && snapshot.value !== undefined
      ? Math.abs(snapshot.value - snapshot.limit)
      : null;
  const room = snapshot.room;

  return (
    <GlassPanel className="p-5" aria-labelledby="why-heading">
      <h3 id="why-heading" className="label-caps text-sm text-muted">
        Why it fired
      </h3>
      <p className="mt-2 text-base">{snapshot.explanation}</p>

      <div className="num mt-3 flex flex-wrap items-baseline gap-x-6 gap-y-1">
        <span>
          <span className="text-xs uppercase text-muted">{measure} </span>
          <strong className="text-2xl">{fmt(snapshot.value, snapshot.unit)}</strong>
        </span>
        <span>
          <span className="text-xs uppercase text-muted">Limit ({snapshot.comparison.toLowerCase()}) </span>
          <strong className="text-2xl">{fmt(snapshot.limit, snapshot.unit)}</strong>
        </span>
        {over !== null && (
          <span className="text-sm text-muted">
            {snapshot.comparison === 'Above' ? 'Over' : 'Under'} by {fmt(over, snapshot.unit)}
          </span>
        )}
      </div>
      <ValueBar snapshot={snapshot} />

      <p className="num mt-4 rounded-control bg-black/30 p-3 text-sm print:border print:border-[#cccccc] print:bg-transparent">
        {snapshot.formula}
      </p>

      <KeyValueGrid
        className="mt-4"
        items={[
          { label: 'Rule', value: <code>{snapshot.ruleCode}</code> },
          { label: 'Severity then', value: <SeverityBadge severity={snapshot.severity} /> },
          ...(snapshot.criticalLimit !== null && snapshot.criticalLimit !== undefined
            ? [{ label: 'Critical from', value: fmt(snapshot.criticalLimit, snapshot.unit) }]
            : []),
          ...(snapshot.marginC !== null && snapshot.marginC !== undefined
            ? [{ label: 'Margin', value: fmt(snapshot.marginC, '°C') }]
            : []),
          {
            label: 'Effective range then',
            value: `${room.code}: ${fmt(room.minTempC, '°C')} to ${fmt(room.maxTempC, '°C')}, max ${fmt(room.maxHumidityPct, '%')} RH, cooling ${fmt(room.coolingCapacityC, '°C')}`,
          },
          // Older alerts (raised before products were tracked) have no list: the row is left out.
          ...(room.stricterBy && room.stricterBy.length > 0
            ? [{ label: 'Made stricter by', value: room.stricterBy.join(', ') }]
            : []),
          ...(snapshot.readingType && snapshot.readingValidAtUtc
            ? [
                {
                  label: 'Based on',
                  value: `${snapshot.readingType} valid ${formatDateTimeLocal(snapshot.readingValidAtUtc, timeZone)}`,
                },
              ]
            : []),
          { label: 'Evaluated', value: formatBoth(snapshot.evaluatedAtUtc, timeZone) },
        ]}
      />

      <p className="mt-4 flex gap-2 text-xs text-muted">
        <Info size={14} className="mt-0.5 shrink-0" aria-hidden="true" />
        Values are from when the alert was raised. Later rule, requirement or stock changes do not change
        this.
      </p>
    </GlassPanel>
  );
}
