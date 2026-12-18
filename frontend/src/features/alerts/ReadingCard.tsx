import { Link } from 'react-router';
import type { WeatherReading } from '../../api/types';
import { Badge } from '../../components/ui/Badge';
import { KeyValueGrid } from '../../components/ui/KeyValueGrid';
import { formatPercent, formatTempC } from '../../lib/format';
import { formatBoth } from '../../lib/time';

/** One stored weather reading an alert points at (append-only, so it is exactly what the engine saw). */
export function ReadingCard({
  title,
  reading,
  timeZone,
}: {
  title: string;
  reading: WeatherReading | null | undefined;
  timeZone: string;
}) {
  return (
    <section aria-label={title} className="rounded-control border border-glass-border p-4">
      <div className="flex items-center justify-between gap-2">
        <h4 className="label-caps text-xs text-muted">{title}</h4>
        {reading && (
          <Badge tone={reading.readingType === 'Forecast' ? 'warning' : 'neutral'}>
            {reading.readingType}
          </Badge>
        )}
      </div>
      {!reading ? (
        <p className="mt-2 text-sm text-muted">No reading (stale-data alerts have none).</p>
      ) : (
        <>
          <p className="num mt-2 text-2xl font-semibold">
            {formatTempC(reading.temperatureC)}{' '}
            <span className="text-base text-muted">{formatPercent(reading.humidityPct)} RH</span>
          </p>
          <KeyValueGrid
            className="mt-2"
            items={[
              { label: 'Valid at', value: formatBoth(reading.validAtUtc, timeZone) },
              { label: 'Fetched at', value: formatBoth(reading.fetchedAtUtc, timeZone) },
              { label: 'Source', value: reading.source },
              {
                label: 'Fetch run',
                value: (
                  <Link
                    className="text-accent underline-offset-2 hover:underline"
                    to={`/weather/runs/${reading.fetchRunId}`}
                  >
                    #{reading.fetchRunId}
                  </Link>
                ),
              },
              { label: 'Reading id', value: `#${reading.id}` },
            ]}
          />
        </>
      )}
    </section>
  );
}
