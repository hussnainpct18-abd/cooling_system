import { GlassPanel } from '../../components/ui/GlassPanel';
import { GradientLegend, KeyLegend } from '../../components/ui/Legend';
import { HUMIDITY_STOPS, TEMPERATURE_STOPS } from '../../lib/colorScale';
import type { Layer } from './cityData';

const staleSwatch = (
  <span className="h-3 w-3 rounded-full border-[1.5px] border-dashed border-stale" aria-hidden="true" />
);

export function OverviewLegend({ layer, staleAfterMinutes }: { layer: Layer; staleAfterMinutes?: number }) {
  const staleText = staleAfterMinutes
    ? `Stale (older than ${staleAfterMinutes} min): treat as unknown`
    : 'Stale: treat as unknown';
  return (
    <GlassPanel className="flex w-72 flex-col gap-4 p-4">
      {layer === 'humidity' ? (
        <GradientLegend title="Humidity · day max" stops={HUMIDITY_STOPS} unit="%" />
      ) : layer === 'alerts' ? (
        <KeyLegend
          title="Open alerts in the city's rooms"
          items={[
            {
              swatch: <span className="h-3 w-3 rounded-full bg-critical" aria-hidden="true" />,
              label: 'At least one Critical',
            },
            {
              swatch: <span className="h-3 w-3 rounded-full bg-warning" aria-hidden="true" />,
              label: 'Warnings only',
            },
            {
              swatch: <span className="h-3 w-3 rounded-full bg-ok" aria-hidden="true" />,
              label: 'No open alerts',
            },
          ]}
        />
      ) : layer === 'freshness' ? (
        <KeyLegend
          title="Data freshness"
          items={[
            {
              swatch: <span className="h-3 w-3 rounded-full bg-ok" aria-hidden="true" />,
              label: 'Fresh: minutes since last fetch',
            },
          ]}
        />
      ) : (
        <GradientLegend title="Temperature · day max" stops={TEMPERATURE_STOPS} unit="°" />
      )}
      <KeyLegend title="Markers" items={[{ swatch: staleSwatch, label: staleText }]} />
      <p className="text-xs text-muted">
        Pill: high / low of the forecast hours in that local day (for today: the hours still to come).
      </p>
    </GlassPanel>
  );
}
