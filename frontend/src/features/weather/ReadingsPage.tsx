import { Info } from 'lucide-react';
import { lazy, Suspense } from 'react';
import { Link } from 'react-router';
import { useLocations } from '../../api/queries/locations';
import { useWeatherReadings, type ReadingParams } from '../../api/queries/weatherReadings';
import type { ReadingType, WeatherReading } from '../../api/types';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { DateRangePicker } from '../../components/ui/DateRangePicker';
import { EmptyState } from '../../components/ui/EmptyState';
import { FilterBar } from '../../components/ui/FilterBar';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Pagination } from '../../components/ui/Pagination';
import { Select } from '../../components/ui/Select';
import { Skeleton } from '../../components/ui/Skeleton';
import { formatPercent, formatTempC } from '../../lib/format';
import { formatBoth, localDayRangeToUtc, zoneAbbreviation } from '../../lib/time';
import { useUrlState } from '../../lib/useUrlState';

const ReadingsChart = lazy(() => import('./ReadingsChart'));

const DEFAULTS = { locationId: '', type: '', from: '', to: '', page: '1', pageSize: '50' };

/** /weather/readings: the stored readings, filtered by the API (city, type, valid-at range), paged. */
export function ReadingsPage() {
  const [url, set] = useUrlState(DEFAULTS);
  const locations = useLocations();
  const city = locations.data?.find((l) => String(l.id) === url.locationId);
  const zone = city?.timeZone ?? locations.data?.[0]?.timeZone ?? 'UTC';
  const nameById = new Map((locations.data ?? []).map((l) => [l.id, l.name]));

  const range = localDayRangeToUtc(url.from || undefined, url.to || undefined, zone);
  const params: ReadingParams = {
    locationId: city?.id,
    type: url.type === 'Observation' || url.type === 'Forecast' ? (url.type as ReadingType) : undefined,
    fromUtc: range.fromUtc,
    // The API's toUtc is inclusive; the exclusive "next midnight" minus 1 ms keeps the last day whole.
    toUtc: range.toUtc ? new Date(Date.parse(range.toUtc) - 1).toISOString() : undefined,
    page: Math.max(1, Number(url.page) || 1),
    pageSize: [25, 50, 100].includes(Number(url.pageSize)) ? Number(url.pageSize) : 50,
  };
  const readings = useWeatherReadings(params);
  const change = (patch: Partial<typeof DEFAULTS>) => set({ ...patch, page: '1' });
  const active = (url.locationId ? 1 : 0) + (url.type ? 1 : 0) + (url.from || url.to ? 1 : 0);

  const columns: Column<WeatherReading>[] = [
    {
      key: 'valid',
      header: 'Valid at',
      cell: (r) => <span className="num whitespace-nowrap">{formatBoth(r.validAtUtc, zone)}</span>,
    },
    ...(city
      ? []
      : [
          {
            key: 'city',
            header: 'City',
            cell: (r: WeatherReading) => nameById.get(r.locationId) ?? `#${r.locationId}`,
          },
        ]),
    {
      key: 'type',
      header: 'Type',
      cell: (r) => <Badge tone={r.readingType === 'Forecast' ? 'warning' : 'neutral'}>{r.readingType}</Badge>,
    },
    {
      key: 'temp',
      header: 'Temp °C',
      cell: (r) => <span className="num">{formatTempC(r.temperatureC)}</span>,
    },
    {
      key: 'hum',
      header: 'Humidity %',
      cell: (r) => <span className="num">{formatPercent(r.humidityPct)}</span>,
    },
    {
      key: 'fetched',
      header: 'Fetched at',
      cell: (r) => <span className="num whitespace-nowrap">{formatBoth(r.fetchedAtUtc, zone)}</span>,
    },
    {
      key: 'run',
      header: 'Fetch run',
      cell: (r) => (
        <Link className="num text-accent hover:underline" to={`/weather/runs/${r.fetchRunId}`}>
          #{r.fetchRunId}
        </Link>
      ),
    },
    {
      key: 'source',
      header: 'Source',
      cell: (r) => (r.source === 'simulation' ? <Badge tone="accent">simulation</Badge> : r.source),
    },
  ];

  return (
    <div className="flex flex-col gap-3">
      <FilterBar
        activeCount={active}
        onClear={() => set({ locationId: '', type: '', from: '', to: '', page: '1' })}
      >
        <Select
          label="City"
          placeholder="All cities"
          value={url.locationId}
          onChange={(locationId) => change({ locationId })}
          options={(locations.data ?? []).map((l) => ({ value: String(l.id), label: l.name }))}
          className="w-44"
        />
        <Select
          label="Type"
          placeholder="Observation + forecast"
          value={url.type}
          onChange={(type) => change({ type })}
          options={[
            { value: 'Observation', label: 'Observation' },
            { value: 'Forecast', label: 'Forecast' },
          ]}
          className="w-56"
        />
        <DateRangePicker
          legend="Valid at"
          zoneLabel={zoneAbbreviation(zone)}
          from={url.from}
          to={url.to}
          onChange={({ from, to }) => change({ from, to })}
        />
      </FilterBar>

      <p className="flex gap-2 text-xs text-muted">
        <Info size={14} className="mt-0.5 shrink-0" aria-hidden="true" />
        Forecasts are never overwritten. A newer forecast for the same hour is a new row, so alerts always
        point to the exact data they used.
      </p>

      <GlassPanel className="p-4">
        {!city ? (
          <p className="text-sm text-muted">Choose a city to see its readings as a chart.</p>
        ) : readings.data && readings.data.items.length > 0 ? (
          <Suspense fallback={<Skeleton className="h-56" />}>
            <ReadingsChart readings={readings.data.items} timeZone={zone} />
          </Suspense>
        ) : readings.isPending ? (
          <Skeleton className="h-56" />
        ) : (
          <p className="text-sm text-muted">No readings to chart.</p>
        )}
      </GlassPanel>

      <GlassPanel className="flex flex-col gap-3 p-3">
        <DataTable
          caption="Weather readings"
          columns={columns}
          rows={readings.data?.items}
          getRowId={(r) => r.id}
          loading={readings.isPending}
          error={readings.error}
          onRetry={() => void readings.refetch()}
          className="max-h-[60vh]"
          empty={<EmptyState title="No readings match these filters" />}
        />
        {readings.data && readings.data.totalCount > 0 && (
          <Pagination
            page={readings.data.page}
            pageSize={readings.data.pageSize}
            total={readings.data.totalCount}
            onPageChange={(page) => set({ page: String(page) })}
            onPageSizeChange={(pageSize) => set({ pageSize: String(pageSize), page: '1' })}
          />
        )}
      </GlassPanel>
    </div>
  );
}
