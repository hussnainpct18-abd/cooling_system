import { Sheet } from '../../components/ui/Sheet';
import type { CityState, MarkerModel } from './cityData';

/**
 * The same cities as the globe, as a plain list. For keyboard and screen-reader users, and anyone who
 * prefers reading to spinning a globe.
 */
export function CityList({
  open,
  onClose,
  cities,
  markers,
  onSelect,
  layerLabel,
  dayLabel,
}: {
  open: boolean;
  onClose: () => void;
  cities: CityState[];
  markers: MarkerModel[];
  onSelect: (id: number) => void;
  layerLabel: string;
  dayLabel: string;
}) {
  return (
    <Sheet open={open} onClose={onClose} title="Cities" subtitle={`${layerLabel} · ${dayLabel}`}>
      <ul className="flex flex-col gap-1.5">
        {cities.map((city) => {
          const marker = markers.find((m) => m.id === city.location.id);
          return (
            <li key={city.location.id}>
              <button
                type="button"
                onClick={() => onSelect(city.location.id)}
                className="flex min-h-12 w-full items-center gap-3 rounded-control px-3 text-left hover:bg-white/10"
              >
                <span
                  aria-hidden="true"
                  className="h-3 w-3 shrink-0 rounded-full"
                  style={
                    marker?.color ? { background: marker.color } : { border: '1.5px dashed var(--stale)' }
                  }
                />
                <span className="flex-1 font-semibold">{city.location.name}</span>
                <span className="num text-sm text-muted">{marker?.value ?? '…'}</span>
              </button>
            </li>
          );
        })}
      </ul>
    </Sheet>
  );
}
