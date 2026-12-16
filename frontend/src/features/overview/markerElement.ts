import type { MarkerModel } from './cityData';

/**
 * The 3D globe (globe.gl) places plain DOM elements, not React components, so the marker pill is built
 * here by hand. textContent (never innerHTML) is used for names that come from the API.
 * The 2D map uses the React <CityMarker>, styled with the same classes.
 */
export const MARKER_CLASSES =
  'glass-strong pointer-events-auto flex min-h-9 whitespace-nowrap -translate-x-1/2 -translate-y-1/2 cursor-pointer items-center gap-2 rounded-full px-3 text-sm font-semibold text-text';

export function createMarkerElement(marker: MarkerModel, onSelect: (id: number) => void): HTMLElement {
  const button = document.createElement('button');
  button.type = 'button';
  button.className = MARKER_CLASSES + (marker.stale ? ' marker-stale' : '');
  button.setAttribute('aria-label', marker.ariaLabel);
  // globe.gl turns pointer events off on its overlay; markers must opt back in.
  button.style.pointerEvents = 'auto';
  button.addEventListener('click', (event) => {
    event.stopPropagation();
    onSelect(marker.id);
  });

  const dot = document.createElement('span');
  dot.setAttribute('aria-hidden', 'true');
  dot.className = 'h-2.5 w-2.5 shrink-0 rounded-full';
  dot.style.background = marker.color ?? 'var(--stale)';
  if (!marker.color) dot.style.border = '1.5px dashed var(--stale)';
  if (!marker.color) dot.style.background = 'transparent';

  const name = document.createElement('span');
  name.className = 'label-caps text-xs text-muted';
  name.textContent = marker.name;

  const value = document.createElement('span');
  value.className = 'num';
  value.textContent = marker.value;

  button.append(dot, name, value);
  return button;
}
