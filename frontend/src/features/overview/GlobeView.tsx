import { useEffect, useImperativeHandle, useMemo, useRef, forwardRef } from 'react';
import Globe, { type GlobeMethods } from 'react-globe.gl';
import { useElementSize } from '../../lib/useElementSize';
import { HOME_VIEW, type MarkerModel } from './cityData';
import { createMarkerElement } from './markerElement';

/**
 * 3D globe (react-globe.gl on three.js). Loaded with React.lazy, so the ~1.5 MB of WebGL code is only
 * downloaded when a globe is actually shown.
 *
 * Texture: NASA Blue Marble, served from /public/textures (no external request).
 */
export interface GlobeHandle {
  recenter: () => void;
  flyTo: (lat: number, lng: number) => void;
}

interface Props {
  markers?: MarkerModel[];
  onSelect?: (id: number) => void;
  autoRotate: boolean;
  /** Login background: no markers, no interaction, dimmed. */
  ambient?: boolean;
}

const GlobeView = forwardRef<GlobeHandle, Props>(function GlobeView(
  { markers = [], onSelect, autoRotate, ambient = false },
  ref,
) {
  const [containerRef, size] = useElementSize<HTMLDivElement>();
  const globeRef = useRef<GlobeMethods | undefined>(undefined);
  const onSelectRef = useRef(onSelect);
  onSelectRef.current = onSelect;

  useImperativeHandle(ref, () => ({
    recenter: () => globeRef.current?.pointOfView(HOME_VIEW, 900),
    flyTo: (lat, lng) => globeRef.current?.pointOfView({ lat, lng, altitude: 0.9 }, 900),
  }));

  // Auto-rotate until the user drags or zooms (then it stops for good: they are looking at something).
  useEffect(() => {
    const globe = globeRef.current;
    if (!globe) return;
    const controls = globe.controls();
    controls.autoRotate = autoRotate;
    controls.autoRotateSpeed = ambient ? 0.35 : 0.25;
    controls.enableZoom = !ambient;
    const stop = () => {
      controls.autoRotate = false;
    };
    controls.addEventListener('start', stop);
    return () => controls.removeEventListener('start', stop);
  }, [autoRotate, ambient, size.width]);

  const elements = useMemo(() => markers.map((m) => ({ ...m })), [markers]);

  return (
    <div
      ref={containerRef}
      className={ambient ? 'absolute inset-0 opacity-45' : 'absolute inset-0'}
      aria-hidden={ambient || undefined}
    >
      {size.width > 0 && (
        <Globe
          ref={globeRef}
          width={size.width}
          height={size.height}
          backgroundColor="rgba(0,0,0,0)"
          globeImageUrl="/textures/earth-blue-marble.jpg"
          bumpImageUrl="/textures/earth-topology.png"
          showAtmosphere
          atmosphereColor="#8fb3ff"
          atmosphereAltitude={0.14}
          enablePointerInteraction={!ambient}
          onGlobeReady={() => globeRef.current?.pointOfView(HOME_VIEW, 0)}
          htmlElementsData={elements}
          htmlLat="lat"
          htmlLng="lng"
          htmlAltitude={0.01}
          htmlTransitionDuration={0}
          htmlElement={(d) => createMarkerElement(d as MarkerModel, (id) => onSelectRef.current?.(id))}
          htmlElementVisibilityModifier={(el, visible) => {
            el.style.opacity = visible ? '1' : '0';
            el.style.pointerEvents = visible ? 'auto' : 'none';
            el.tabIndex = visible ? 0 : -1;
          }}
        />
      )}
    </div>
  );
});

export default GlobeView;
