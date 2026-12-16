import { describe, expect, it } from 'vitest';
import { colorAt, humidityColor, legendGradient, temperatureColor, TEMPERATURE_STOPS } from './colorScale';

describe('colour scales', () => {
  it('returns the exact stop colour on a stop', () => {
    expect(temperatureColor(0)).toBe('#22C55E');
    expect(temperatureColor(35)).toBe('#F97316');
    expect(humidityColor(50)).toBe('#5EEAD4');
  });

  it('clamps outside the range', () => {
    expect(temperatureColor(-80)).toBe('#3B82F6');
    expect(temperatureColor(70)).toBe('#DC2626');
    expect(humidityColor(-5)).toBe('#D6B370');
    expect(humidityColor(140)).toBe('#2563EB');
  });

  it('mixes linearly between stops', () => {
    // Halfway between #000000 and #FFFFFF is #808080 (127.5 rounds to 128 = 0x80).
    expect(
      colorAt(
        [
          { value: 0, color: '#000000' },
          { value: 10, color: '#FFFFFF' },
        ],
        5,
      ),
    ).toBe('#808080');
  });

  it('gives grey for NaN instead of a misleading colour', () => {
    expect(temperatureColor(Number.NaN)).toBe('#9AA3AF');
  });

  it('builds a legend gradient with stops at their real positions', () => {
    const css = legendGradient(TEMPERATURE_STOPS);
    expect(css).toContain('#3B82F6 0.0%');
    expect(css).toContain('#22C55E 42.1%'); // (0 - -40) / 95
    expect(css).toContain('#DC2626 100.0%');
  });
});
