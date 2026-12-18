import type { AlertSnapshot } from '../../api/types';

/**
 * Thermometer-like bar: where the triggering value sits against the limit (and the Critical limit).
 * The numbers are written next to it, so the bar is only a visual aid (aria-hidden).
 */
export function ValueBar({ snapshot }: { snapshot: AlertSnapshot }) {
  const { value, limit, criticalLimit } = snapshot;
  if (value === null || value === undefined) return null;
  const points = [value, limit, criticalLimit ?? limit];
  const span = Math.max(...points) - Math.min(...points) || 1;
  const min = Math.min(...points) - span * 0.25;
  const max = Math.max(...points) + span * 0.25;
  const pct = (v: number) => `${((v - min) / (max - min)) * 100}%`;
  const color = snapshot.severity === 'Critical' ? 'var(--critical)' : 'var(--warning)';

  return (
    <div aria-hidden="true" className="relative mt-3 h-3 rounded-full bg-white/10">
      <div
        className="absolute inset-y-0 left-0 rounded-full"
        style={{ width: pct(value), background: color, opacity: 0.85 }}
      />
      <div className="absolute -top-1 h-5 w-0.5 bg-text" style={{ left: pct(limit) }} title="Limit" />
      {criticalLimit !== null && criticalLimit !== undefined && criticalLimit !== limit && (
        <div className="absolute -top-1 h-5 w-0.5 bg-critical" style={{ left: pct(criticalLimit) }} />
      )}
    </div>
  );
}
