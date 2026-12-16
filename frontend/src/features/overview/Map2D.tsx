import { forwardRef, useImperativeHandle, useMemo } from 'react';
import type { MarkerModel } from './cityData';
import { CityMarker } from './CityMarker';
import type { GlobeHandle } from './GlobeView';

/**
 * Flat fallback for browsers without WebGL, for "2D map" in the user menu and for reduced motion users who
 * prefer it. The Blue Marble texture is an equirectangular projection, so a lat/lng maps to x/y linearly:
 * x = (lng + 180) / 360, y = (90 - lat) / 180. We crop the image to the area around the cities.
 */
const PADDING_DEG = 7;

function viewBox(markers: MarkerModel[]) {
  if (markers.length === 0) return { west: 55, east: 85, north: 40, south: 20 };
  const lats = markers.map((m) => m.lat);
  const lngs = markers.map((m) => m.lng);
  let west = Math.min(...lngs) - PADDING_DEG;
  let east = Math.max(...lngs) + PADDING_DEG;
  let north = Math.max(...lats) + PADDING_DEG;
  let south = Math.min(...lats) - PADDING_DEG;
  // Keep a 3:2 shape so the map is not stretched.
  const width = east - west;
  const height = north - south;
  if (width / height < 1.5) {
    const extra = (height * 1.5 - width) / 2;
    west -= extra;
    east += extra;
  } else {
    const extra = (width / 1.5 - height) / 2;
    north += extra;
    south -= extra;
  }
  return { west, east, north, south };
}

const Map2D = forwardRef<GlobeHandle, { markers: MarkerModel[]; onSelect: (id: number) => void }>(
  function Map2D({ markers, onSelect }, ref) {
    useImperativeHandle(ref, () => ({ recenter: () => {}, flyTo: () => {} }));
    const box = useMemo(() => viewBox(markers), [markers]);
    const spanLng = box.east - box.west;
    const spanLat = box.north - box.south;

    // Size and offset of the full world image so that only `box` is visible.
    const imageStyle: React.CSSProperties = {
      width: `${(360 / spanLng) * 100}%`,
      height: `${(180 / spanLat) * 100}%`,
      left: `${(-(box.west + 180) / spanLng) * 100}%`,
      top: `${(-(90 - box.north) / spanLat) * 100}%`,
    };

    return (
      <div className="absolute inset-0 flex items-center justify-center p-4 pb-40 pt-28 md:px-28">
        <div className="relative aspect-[3/2] max-h-full w-full max-w-5xl overflow-hidden rounded-panel border border-glass-border">
          <img
            src="/textures/earth-blue-marble.jpg"
            alt=""
            className="absolute max-w-none opacity-80"
            style={imageStyle}
          />
          {markers.map((m) => (
            <CityMarker
              key={m.id}
              marker={m}
              onSelect={onSelect}
              style={{
                left: `${((m.lng - box.west) / spanLng) * 100}%`,
                top: `${((box.north - m.lat) / spanLat) * 100}%`,
              }}
            />
          ))}
          <p className="absolute bottom-2 right-3 text-xs text-muted">2D map · NASA Blue Marble</p>
        </div>
      </div>
    );
  },
);

export default Map2D;
