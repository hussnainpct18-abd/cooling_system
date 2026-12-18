import { Crosshair, List, MapPinOff } from 'lucide-react';
import { lazy, Suspense, useMemo, useRef, useState } from 'react';
import { useLocations } from '../../api/queries/locations';
import { useRooms } from '../../api/queries/rooms';
import { useLatestWeatherForLocations } from '../../api/queries/weather';
import { EmptyState } from '../../components/ui/EmptyState';
import { ErrorState } from '../../components/ui/ErrorState';
import { GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Skeleton } from '../../components/ui/Skeleton';
import { Spinner } from '../../components/ui/Spinner';
import { usePreferences, useReducedMotion } from '../../lib/preferences';
import { formatDayKey, localDayKey } from '../../lib/time';
import { hasWebGL } from '../../lib/webgl';
import { buildMarker, coveredDays, LAYER_LABELS, type CityState, type Layer } from './cityData';
import { CityList } from './CityList';
import { CitySheet } from './CitySheet';
import { DayStrip } from './DayStrip';
import { FetchRunStrip } from './FetchRunStrip';
import { AlertKpiChips, KpiChips } from './KpiChips';
import { LayerMenu } from './LayerMenu';
import { OverviewLegend } from './OverviewLegend';
import type { GlobeHandle } from './GlobeView';
import Map2D from './Map2D';

// three.js is large: only download it when the 3D globe is really going to be shown.
const GlobeView = lazy(() => import('./GlobeView'));

/**
 * Overview: every active location on a globe, coloured by the chosen layer for the chosen local day.
 * Data: GET /api/locations, then GET /api/locations/{id}/weather/latest for each (in parallel).
 */
export function OverviewPage() {
  const locations = useLocations();
  const activeLocations = useMemo(() => (locations.data ?? []).filter((l) => l.isActive), [locations.data]);
  const weatherQueries = useLatestWeatherForLocations(activeLocations.map((l) => l.id));

  const [layer, setLayer] = useState<Layer>('temperature');
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [listOpen, setListOpen] = useState(false);
  const [chosenDay, setChosenDay] = useState<string | null>(null);
  const globeRef = useRef<GlobeHandle>(null);

  const prefs = usePreferences();
  const reducedMotion = useReducedMotion();
  const use3D = !prefs.force2D && hasWebGL();

  const rooms = useRooms();
  const cities: CityState[] = activeLocations.map((location, i) => {
    const q = weatherQueries[i];
    const cityRooms = rooms.data?.filter((r) => r.locationId === location.id);
    return {
      alerts: cityRooms && {
        critical: cityRooms.reduce((sum, r) => sum + r.openCritical, 0),
        warning: cityRooms.reduce((sum, r) => sum + r.openWarning, 0),
      },
      location,
      latest: q?.data,
      isPending: q?.isPending ?? true,
      isError: q?.isError ?? false,
      error: q?.error,
    };
  });

  const zone = activeLocations[0]?.timeZone ?? 'UTC';
  const today = localDayKey(new Date(), zone);
  const loaded = cities.flatMap((c) => (c.latest ? [c.latest] : []));
  const days = coveredDays(loaded).filter((d) => d >= today);
  const dayKey = chosenDay && days.includes(chosenDay) ? chosenDay : (days[0] ?? today);
  const dayLabel = dayKey === today ? 'today' : formatDayKey(dayKey);

  const markers = cities.map((c) => buildMarker(c, layer, dayKey, dayLabel));
  const freshCount = cities.filter((c) => c.latest && !c.latest.freshness.isStale).length;
  const weatherLoading = cities.some((c) => c.isPending);
  const staleAfter = loaded[0]?.freshness.staleAfterMinutes;
  const selected = cities.find((c) => c.location.id === selectedId) ?? null;

  function select(id: number) {
    setListOpen(false);
    setSelectedId(id);
    const c = cities.find((x) => x.location.id === id);
    if (c) globeRef.current?.flyTo(c.location.latitude, c.location.longitude);
  }

  // Whole-page states: locations failed / still loading / none configured.
  if (locations.isError) {
    return (
      <div className="flex h-full items-center justify-center p-4">
        <GlassPanel strong className="max-w-md">
          <ErrorState error={locations.error} onRetry={() => void locations.refetch()} />
        </GlassPanel>
      </div>
    );
  }

  const daySelector =
    weatherLoading && days.length === 0 ? (
      <Skeleton className="h-11 w-72 rounded-full" />
    ) : (
      <DayStrip days={days} value={dayKey} today={today} onChange={setChosenDay} />
    );

  const map = use3D ? (
    <Suspense
      fallback={
        <div className="absolute inset-0 flex items-center justify-center text-muted">
          <Spinner label="Loading globe" />
        </div>
      }
    >
      <GlobeView ref={globeRef} markers={markers} onSelect={select} autoRotate={!reducedMotion} />
    </Suspense>
  ) : (
    <Map2D ref={globeRef} markers={markers} onSelect={select} />
  );

  return (
    <div className="absolute inset-0">
      {map}

      {/* Top-left: KPIs and last fetch run */}
      <div className="pointer-events-none absolute left-3 right-3 top-3 flex flex-col items-start gap-2 md:left-5">
        <div className="pointer-events-auto flex flex-wrap gap-2">
          <KpiChips
            fresh={freshCount}
            total={activeLocations.length}
            loading={locations.isPending || weatherLoading}
          />
          <AlertKpiChips />
          <FetchRunStrip />
        </div>
      </div>

      {/* Desktop (md+): layers top-right on wide screens, view buttons bottom-right, legend bottom-left, days bottom-centre */}
      <div className="absolute right-5 top-3 hidden lg:block">
        <LayerMenu value={layer} onChange={setLayer} />
      </div>
      <div className="absolute bottom-4 right-5 hidden flex-col items-end gap-2 md:flex">
        <div className="lg:hidden">
          <LayerMenu value={layer} onChange={setLayer} placement="top" />
        </div>
        <div className="flex gap-2">
          {use3D && (
            <GlassButton
              icon={<Crosshair size={16} aria-hidden="true" />}
              onClick={() => globeRef.current?.recenter()}
            >
              Recenter
            </GlassButton>
          )}
          <GlassButton
            icon={<List size={16} aria-hidden="true" />}
            onClick={() => setListOpen(true)}
            disabled={cities.length === 0}
          >
            List view
          </GlassButton>
        </div>
      </div>
      <div className="absolute bottom-4 left-5 hidden md:block">
        <OverviewLegend layer={layer} staleAfterMinutes={staleAfter} />
      </div>
      <div className="absolute bottom-4 left-1/2 hidden max-w-[40%] -translate-x-1/2 overflow-x-auto rounded-full md:block xl:max-w-none">
        {daySelector}
      </div>

      {/* Phone (<md): one stack above the bottom navigation bar */}
      <div className="absolute inset-x-3 bottom-24 flex flex-col items-center gap-2 md:hidden">
        <div className="flex gap-2">
          <LayerMenu value={layer} onChange={setLayer} placement="top" />
          <GlassButton
            iconOnly
            aria-label="List view"
            icon={<List size={18} aria-hidden="true" />}
            onClick={() => setListOpen(true)}
            disabled={cities.length === 0}
          />
        </div>
        <div className="max-w-full overflow-x-auto rounded-full">{daySelector}</div>
      </div>

      {locations.isPending && (
        <div className="absolute inset-0 flex items-center justify-center">
          <GlassPanel className="flex items-center gap-3 px-5 py-3">
            <Spinner label="Loading locations" /> <span className="text-sm">Loading locations…</span>
          </GlassPanel>
        </div>
      )}

      {locations.isSuccess && activeLocations.length === 0 && (
        <div className="absolute inset-0 flex items-center justify-center p-4">
          <GlassPanel strong className="max-w-md">
            <EmptyState icon={<MapPinOff size={28} />} title="No active locations">
              An Administrator can add one under Master data &gt; Locations. The worker then fetches its
              weather on the next run.
            </EmptyState>
          </GlassPanel>
        </div>
      )}

      <CitySheet
        city={selected}
        dayKey={dayKey}
        onClose={() => setSelectedId(null)}
        onRetry={() => {
          const i = cities.findIndex((c) => c.location.id === selectedId);
          void weatherQueries[i]?.refetch();
        }}
      />
      <CityList
        open={listOpen}
        onClose={() => setListOpen(false)}
        cities={cities}
        markers={markers}
        onSelect={select}
        layerLabel={LAYER_LABELS[layer]}
        dayLabel={dayLabel}
      />
    </div>
  );
}
