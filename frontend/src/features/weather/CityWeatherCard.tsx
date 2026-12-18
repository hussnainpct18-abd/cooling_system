import { lazy, Suspense } from 'react';
import { Link } from 'react-router';
import type { LatestWeatherResponse, LocationResponse } from '../../api/types';
import { Badge } from '../../components/ui/Badge';
import { ErrorState } from '../../components/ui/ErrorState';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { KeyValueGrid } from '../../components/ui/KeyValueGrid';
import { Skeleton } from '../../components/ui/Skeleton';
import { formatPercent, formatTempC } from '../../lib/format';
import { formatBoth, relative } from '../../lib/time';
import { forecastWindow } from '../overview/cityData';

const ForecastChart = lazy(() => import('../overview/ForecastChart'));

/** One city: current observation, freshness, a 48 h chart with the city's lowest room heat limit. */
export function CityWeatherCard({
  location,
  latest,
  isPending,
  error,
  onRetry,
  heatLimitC,
}: {
  location: LocationResponse;
  latest: LatestWeatherResponse | undefined;
  isPending: boolean;
  error: unknown;
  onRetry: () => void;
  heatLimitC?: number;
}) {
  const obs = latest?.observation;
  const fresh = latest?.freshness;

  return (
    <GlassPanel className="flex flex-col gap-4 p-5" aria-labelledby={`city-${location.id}`}>
      <header className="flex items-start justify-between gap-2">
        <div>
          <h2 id={`city-${location.id}`} className="label-caps text-lg">
            {location.name}
          </h2>
          <p className="text-xs text-muted">
            {location.countryCode} · {location.timeZone}
          </p>
        </div>
        {fresh &&
          (fresh.isStale ? (
            <Badge tone="stale">
              Stale
              {fresh.ageMinutes !== null && fresh.ageMinutes !== undefined
                ? ` · ${fresh.ageMinutes} min`
                : ''}
            </Badge>
          ) : (
            <Badge tone="ok">Fresh</Badge>
          ))}
      </header>

      {isPending ? (
        <Skeleton className="h-64" />
      ) : error || !latest ? (
        <ErrorState error={error} title="No weather for this city" onRetry={onRetry} />
      ) : (
        <>
          {obs ? (
            <div>
              <p className="num text-4xl font-semibold">
                {formatTempC(obs.temperatureC)}{' '}
                <span className="text-lg text-muted">{formatPercent(obs.humidityPct)} RH</span>
              </p>
              <KeyValueGrid
                className="mt-2"
                items={[
                  { label: 'Valid at', value: formatBoth(obs.validAtUtc, latest.timeZone) },
                  {
                    label: 'Fetched',
                    value: fresh?.lastSuccessfulFetchUtc ? relative(fresh.lastSuccessfulFetchUtc) : 'never',
                  },
                  { label: 'Source', value: obs.source },
                ]}
              />
            </div>
          ) : (
            <p className="text-sm text-muted">No current observation stored.</p>
          )}
          {(() => {
            const window = forecastWindow(latest, new Date());
            return window.length > 0 ? (
              <Suspense fallback={<Skeleton className="h-56" />}>
                <ForecastChart readings={window} timeZone={latest.timeZone} heatLimitC={heatLimitC} />
              </Suspense>
            ) : (
              <p className="text-sm text-muted">No forecast for the next 48 hours.</p>
            );
          })()}
        </>
      )}

      <div className="flex flex-wrap gap-3 text-sm">
        <Link className="text-accent hover:underline" to={`/weather/readings?locationId=${location.id}`}>
          Readings
        </Link>
        <Link className="text-accent hover:underline" to={`/alerts?locationId=${location.id}`}>
          Alerts in this city
        </Link>
      </div>
    </GlassPanel>
  );
}
