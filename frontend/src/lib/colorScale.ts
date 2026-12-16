/**
 * Colour scales for the map layers. Each scale is a list of stops; a value between two stops gets a
 * linear mix of their colours. The same stops drive the markers AND the legend, so they cannot disagree.
 */

export interface ColorStop {
  value: number;
  color: string; // #RRGGBB
}

export const TEMPERATURE_STOPS: readonly ColorStop[] = [
  { value: -40, color: '#3B82F6' },
  { value: 0, color: '#22C55E' },
  { value: 20, color: '#EAB308' },
  { value: 35, color: '#F97316' },
  { value: 55, color: '#DC2626' },
];

export const HUMIDITY_STOPS: readonly ColorStop[] = [
  { value: 0, color: '#D6B370' },
  { value: 50, color: '#5EEAD4' },
  { value: 100, color: '#2563EB' },
];

function hexToRgb(hex: string): [number, number, number] {
  const n = Number.parseInt(hex.slice(1), 16);
  return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
}

function rgbToHex(r: number, g: number, b: number): string {
  return `#${[r, g, b].map((c) => Math.round(c).toString(16).padStart(2, '0')).join('')}`.toUpperCase();
}

/** Colour for `value` on the scale. Values outside the range are clamped to the end colours. */
export function colorAt(stops: readonly ColorStop[], value: number): string {
  const first = stops[0];
  const last = stops[stops.length - 1];
  if (!first || !last) throw new Error('A colour scale needs at least one stop.');
  if (Number.isNaN(value)) return '#9AA3AF';
  if (value <= first.value) return first.color.toUpperCase();
  if (value >= last.value) return last.color.toUpperCase();

  for (let i = 1; i < stops.length; i++) {
    const lower = stops[i - 1]!;
    const upper = stops[i]!;
    if (value <= upper.value) {
      const t = (value - lower.value) / (upper.value - lower.value);
      const [r1, g1, b1] = hexToRgb(lower.color);
      const [r2, g2, b2] = hexToRgb(upper.color);
      return rgbToHex(r1 + (r2 - r1) * t, g1 + (g2 - g1) * t, b1 + (b2 - b1) * t);
    }
  }
  return last.color.toUpperCase();
}

export const temperatureColor = (celsius: number) => colorAt(TEMPERATURE_STOPS, celsius);
export const humidityColor = (percent: number) => colorAt(HUMIDITY_STOPS, percent);

/** CSS linear-gradient for a legend bar, with each stop at its true position on the scale. */
export function legendGradient(stops: readonly ColorStop[]): string {
  const min = stops[0]?.value ?? 0;
  const max = stops[stops.length - 1]?.value ?? 1;
  const parts = stops.map((s) => `${s.color} ${(((s.value - min) / (max - min)) * 100).toFixed(1)}%`);
  return `linear-gradient(90deg, ${parts.join(', ')})`;
}
