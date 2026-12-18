import { MapPinOff } from 'lucide-react';
import { useMemo } from 'react';
import { useLocations } from '../../api/queries/locations';
import { useRooms } from '../../api/queries/rooms';
import { useLatestWeatherForLocations } from '../../api/queries/weather';
import { EmptyState } from '../../components/ui/EmptyState';
import { ErrorState } from '../../components/ui/ErrorState';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Skeleton } from '../../components/ui/Skeleton';
import { FetchRunStrip } from '../overview/FetchRunStrip';
import { CityWeatherCard } from './CityWeatherCard';

/**
 * /weather: one card per active location. The dashed line in each chart is the LOWEST heat limit of the
 * city's rooms (GET /api/rooms heatLimitC): above it, at least one room is at risk.
 */
export function CitiesTab() {
  const locations = useLocations();
  const active = useMemo(() => (locations.data ?? []).filter((l) => l.isActive), [locations.data]);
  const weather = useLatestWeatherForLocations(active.map((l) => l.id));
  const rooms = useRooms();

  if (locations.isError) {
    return (
      <GlassPanel strong className="mx-auto max-w-md">
        <ErrorState error={locations.error} onRetry={() => void locations.refetch()} />
      </GlassPanel>
    );
  }

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap gap-2">
        <FetchRunStrip />
      </div>
      {locations.isPending ? (
        <div className="grid gap-3 lg:grid-cols-2">
          <Skeleton className="h-96" />
          <Skeleton className="h-96" />
        </div>
      ) : active.length === 0 ? (
        <GlassPanel strong className="mx-auto max-w-md">
          <EmptyState icon={<MapPinOff size={28} />} title="No active locations" />
        </GlassPanel>
      ) : (
        <div className="grid gap-3 lg:grid-cols-2">
          {active.map((location, i) => {
            const q = weather[i];
            const limits = (rooms.data ?? [])
              .filter((r) => r.locationId === location.id)
              .flatMap((r) => (typeof r.heatLimitC === 'number' ? [r.heatLimitC] : []));
            return (
              <CityWeatherCard
                key={location.id}
                location={location}
                latest={q?.data}
                isPending={q?.isPending ?? true}
                error={q?.error}
                onRetry={() => void q?.refetch()}
                heatLimitC={limits.length > 0 ? Math.min(...limits) : undefined}
              />
            );
          })}
        </div>
      )}
    </div>
  );
}
