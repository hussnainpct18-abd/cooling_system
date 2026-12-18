import { cn } from '../../lib/cn';
import type { MarkerModel } from './cityData';
import { MARKER_CLASSES, markerLabel } from './markerElement';

/** React version of the marker pill, used by the 2D map. Same look as the globe markers. */
export function CityMarker({
  marker,
  onSelect,
  style,
}: {
  marker: MarkerModel;
  onSelect: (id: number) => void;
  style?: React.CSSProperties;
}) {
  return (
    <button
      type="button"
      aria-label={markerLabel(marker)}
      onClick={() => onSelect(marker.id)}
      className={cn(MARKER_CLASSES, 'absolute', marker.stale && 'marker-stale')}
      style={style}
    >
      <span
        aria-hidden="true"
        className="h-2.5 w-2.5 shrink-0 rounded-full"
        style={marker.color ? { background: marker.color } : { border: '1.5px dashed var(--stale)' }}
      />
      <span className="label-caps text-xs text-muted">{marker.name}</span>{' '}
      <span className="num">{marker.value}</span>
    </button>
  );
}
