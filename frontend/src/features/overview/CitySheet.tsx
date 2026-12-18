import { TriangleAlert } from 'lucide-react';
import { lazy, Suspense } from 'react';
import { Link } from 'react-router';
import { Badge } from '../../components/ui/Badge';
import { ErrorState } from '../../components/ui/ErrorState';
import { Sheet } from '../../components/ui/Sheet';
import { Skeleton } from '../../components/ui/Skeleton';
import { formatPercent, formatTemp, formatTempC } from '../../lib/format';
import { formatBoth, formatDateTimeLocal, formatDayKey, relative } from '../../lib/time';
import { forecastWindow, summarizeDay, type CityState } from './cityData';

// Recharts is ~400 kB: load it the first time a city sheet shows a chart.
const ForecastChart = lazy(() => import('./ForecastChart'));

/** Details for one city: current observation, freshness, the chosen day's range and a 48 h chart. */
export function CitySheet({
  city,
  dayKey,
  onClose,
  onRetry,
}: {
  city: CityState | null;
  dayKey: string;
  onClose: () => void;
  onRetry: () => void;
}) {
  const location = city?.location;
  const latest = city?.latest;
  const now = new Date();

  return (
    <Sheet
      open={city !== null}
      onClose={onClose}
      title={location?.name ?? ''}
      subtitle={location ? `${location.countryCode} · ${location.timeZone}` : undefined}
    >
      {!city ? null : city.isPending ? (
        <div className="flex flex-col gap-3">
          <Skeleton className="h-24" />
          <Skeleton className="h-56" />
        </div>
      ) : city.isError || !latest ? (
        <ErrorState error={city.error} title="No weather for this city" onRetry={onRetry} />
      ) : (
        <div className="flex flex-col gap-5">
          {latest.freshness.isStale && (
            <div
              role="alert"
              className="flex gap-2 rounded-control border border-dashed border-stale bg-stale/10 p-3 text-sm"
            >
              <TriangleAlert size={18} className="mt-0.5 shrink-0 text-stale" aria-hidden="true" />
              <p>
                <strong>Stale data.</strong>{' '}
                {latest.freshness.lastSuccessfulFetchUtc
                  ? `Last successful fetch ${relative(latest.freshness.lastSuccessfulFetchUtc)}, older than ${latest.freshness.staleAfterMinutes} minutes.`
                  : 'This city has never been fetched successfully.'}{' '}
                Treat these numbers as unknown.
              </p>
            </div>
          )}

          <section aria-label="Current observation">
            <p className="label-caps mb-1 text-xs text-muted">Now</p>
            {latest.observation ? (
              <>
                <div className="flex items-baseline gap-4">
                  <span className="num text-5xl font-semibold">
                    {formatTempC(latest.observation.temperatureC)}
                  </span>
                  <span className="num text-xl text-muted">
                    {formatPercent(latest.observation.humidityPct)} RH
                  </span>
                </div>
                <dl className="num mt-3 grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
                  <dt className="text-muted">Valid at</dt>
                  <dd>{formatBoth(latest.observation.validAtUtc, latest.timeZone)}</dd>
                  <dt className="text-muted">Fetched</dt>
                  <dd>
                    {latest.freshness.lastSuccessfulFetchUtc
                      ? relative(latest.freshness.lastSuccessfulFetchUtc)
                      : 'never'}
                    {latest.freshness.isStale ? (
                      <Badge tone="stale" className="ml-2">
                        Stale
                      </Badge>
                    ) : (
                      <Badge tone="ok" className="ml-2">
                        Fresh
                      </Badge>
                    )}
                  </dd>
                  <dt className="text-muted">Source</dt>
                  <dd>{latest.observation.source}</dd>
                </dl>
              </>
            ) : (
              <p className="text-sm text-muted">No current observation stored.</p>
            )}
          </section>

          <DayRange city={city} dayKey={dayKey} />

          {(() => {
            const window = forecastWindow(latest, now);
            return window.length > 0 ? (
              <Suspense fallback={<Skeleton className="h-56" />}>
                <ForecastChart readings={window} timeZone={latest.timeZone} />
              </Suspense>
            ) : (
              <p className="text-sm text-muted">No forecast for the next 48 hours.</p>
            );
          })()}

          <nav aria-label="More for this city" className="flex flex-wrap gap-3 text-sm">
            <Link className="text-accent hover:underline" to={`/alerts?locationId=${latest.locationId}`}>
              Alerts in this city
            </Link>
            <Link
              className="text-accent hover:underline"
              to={`/weather/readings?locationId=${latest.locationId}`}
            >
              Readings
            </Link>
          </nav>

          {latest.forecast.length > 0 && (
            <p className="text-xs text-muted">
              Forecast up to{' '}
              {formatDateTimeLocal(latest.forecast[latest.forecast.length - 1]!.validAtUtc, latest.timeZone)}{' '}
              local.
            </p>
          )}
        </div>
      )}
    </Sheet>
  );
}

function DayRange({ city, dayKey }: { city: CityState; dayKey: string }) {
  const day = city.latest ? summarizeDay(city.latest, dayKey) : null;
  return (
    <section aria-label="Selected day">
      <p className="label-caps mb-1 text-xs text-muted">{formatDayKey(dayKey)} · local day</p>
      {day ? (
        <p className="num text-sm">
          High <strong>{formatTemp(day.maxTemp, 1)}</strong> · Low{' '}
          <strong>{formatTemp(day.minTemp, 1)}</strong> · Humidity {formatPercent(day.minHumidity)}–
          {formatPercent(day.maxHumidity)}
        </p>
      ) : (
        <p className="text-sm text-muted">The forecast does not cover this day.</p>
      )}
    </section>
  );
}
