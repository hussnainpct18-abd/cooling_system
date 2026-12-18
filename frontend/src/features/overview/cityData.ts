import type { LatestWeatherResponse, LocationResponse, WeatherReading } from '../../api/types';
import { humidityColor, temperatureColor } from '../../lib/colorScale';
import { formatPercent, formatTemp } from '../../lib/format';
import { localDayKey } from '../../lib/time';

/**
 * Pure functions that turn API answers into what the Overview draws. Kept free of React so they are easy
 * to unit-test and to explain.
 */

export type Layer = 'temperature' | 'humidity' | 'alerts' | 'freshness';

export const LAYER_LABELS: Record<Layer, string> = {
  temperature: 'Temperature',
  humidity: 'Humidity',
  alerts: 'Alerts',
  freshness: 'Data freshness',
};

/** Starting camera for the globe: over Pakistan, where the seeded locations are. */
export const HOME_VIEW = { lat: 29.5, lng: 69.5, altitude: 0.85 };

export interface DaySummary {
  minTemp: number;
  maxTemp: number;
  minHumidity: number;
  maxHumidity: number;
  readings: number;
}

/** Readings of the latest fetch that fall on `dayKey` in the city's own zone (forecast + observation). */
function readingsOnDay(latest: LatestWeatherResponse, dayKey: string): WeatherReading[] {
  const all = latest.observation ? [latest.observation, ...latest.forecast] : latest.forecast;
  return all.filter((r) => localDayKey(r.validAtUtc, latest.timeZone) === dayKey);
}

/** Max/min temperature and humidity for one local day, or null if the forecast does not cover it. */
export function summarizeDay(latest: LatestWeatherResponse, dayKey: string): DaySummary | null {
  const readings = readingsOnDay(latest, dayKey);
  if (readings.length === 0) return null;
  const temps = readings.map((r) => r.temperatureC);
  const hums = readings.map((r) => r.humidityPct);
  return {
    minTemp: Math.min(...temps),
    maxTemp: Math.max(...temps),
    minHumidity: Math.min(...hums),
    maxHumidity: Math.max(...hums),
    readings: readings.length,
  };
}

/** Sorted local days ("2026-12-16") that at least one city's data covers. */
export function coveredDays(latest: LatestWeatherResponse[]): string[] {
  const days = new Set<string>();
  for (const l of latest) {
    if (l.observation) days.add(localDayKey(l.observation.validAtUtc, l.timeZone));
    for (const r of l.forecast) days.add(localDayKey(r.validAtUtc, l.timeZone));
  }
  return [...days].sort();
}

/** Chart points for the next `hours` hours (plus the last hour, so "now" sits inside the chart). */
export function forecastWindow(latest: LatestWeatherResponse, now: Date, hours = 48): WeatherReading[] {
  const from = now.getTime() - 60 * 60_000;
  const to = now.getTime() + hours * 60 * 60_000;
  return latest.forecast
    .filter((r) => {
      const t = new Date(r.validAtUtc).getTime();
      return t >= from && t <= to;
    })
    .sort((a, b) => a.validAtUtc.localeCompare(b.validAtUtc));
}

export interface MarkerModel {
  id: number;
  name: string;
  lat: number;
  lng: number;
  /** Main text on the pill, e.g. "31° / 18°" or "STALE". */
  value: string;
  /** Words for screen readers, e.g. "Karachi: high 31°, low 18° on Wed 16". */
  ariaLabel: string;
  /** Colour of the dot; null = grey "unknown". */
  color: string | null;
  stale: boolean;
  loading: boolean;
  failed: boolean;
}

export interface CityState {
  location: LocationResponse;
  latest?: LatestWeatherResponse;
  isPending: boolean;
  isError: boolean;
  error?: unknown;
  /** Open alerts in the city's rooms (sum of GET /api/rooms openCritical/openWarning); undefined = not loaded. */
  alerts?: { critical: number; warning: number };
}

/** Alerts layer colours: the same values as --critical, --warning and --ok in tokens.css. */
const ALERT_COLORS = { critical: '#ff5a4e', warning: '#ffa62b', none: '#4ade80' };

/** What one marker shows for the chosen layer and day. Stale data keeps its numbers but is marked STALE. */
export function buildMarker(city: CityState, layer: Layer, dayKey: string, dayLabel: string): MarkerModel {
  const { location, latest } = city;
  const base = { id: location.id, name: location.name, lat: location.latitude, lng: location.longitude };

  if (city.isPending) {
    return {
      ...base,
      value: '…',
      ariaLabel: `${location.name}: loading weather`,
      color: null,
      stale: false,
      loading: true,
      failed: false,
    };
  }
  if (city.isError || !latest) {
    return {
      ...base,
      value: 'NO DATA',
      ariaLabel: `${location.name}: weather could not be loaded`,
      color: null,
      stale: true,
      loading: false,
      failed: true,
    };
  }

  const stale = latest.freshness.isStale;
  const staleWords = stale ? ' Data is stale.' : '';
  const staleTag = stale ? ' · STALE' : '';

  if (layer === 'alerts') {
    const a = city.alerts;
    if (!a) {
      return {
        ...base,
        value: '…',
        ariaLabel: `${location.name}: loading alerts`,
        color: null,
        stale: false,
        loading: true,
        failed: false,
      };
    }
    const value =
      a.critical + a.warning === 0
        ? 'NO ALERTS'
        : [a.critical > 0 ? `${a.critical} CRIT` : '', a.warning > 0 ? `${a.warning} WARN` : '']
            .filter(Boolean)
            .join(' · ');
    return {
      ...base,
      value,
      ariaLabel: `${location.name}: ${a.critical} critical and ${a.warning} warning open alerts.`,
      color:
        a.critical > 0 ? ALERT_COLORS.critical : a.warning > 0 ? ALERT_COLORS.warning : ALERT_COLORS.none,
      stale: false,
      loading: false,
      failed: false,
    };
  }

  if (layer === 'freshness') {
    const age = latest.freshness.ageMinutes;
    const value = age == null ? 'NEVER' : `${age} MIN`;
    return {
      ...base,
      value: stale ? `STALE · ${value}` : value,
      ariaLabel: `${location.name}: ${age == null ? 'never fetched' : `last fetched ${age} minutes ago`}.${staleWords}`,
      color: stale ? null : '#4ADE80',
      stale,
      loading: false,
      failed: false,
    };
  }

  const day = summarizeDay(latest, dayKey);
  if (!day) {
    return {
      ...base,
      value: `—${staleTag}`,
      ariaLabel: `${location.name}: no forecast for ${dayLabel}.${staleWords}`,
      color: null,
      stale,
      loading: false,
      failed: false,
    };
  }

  if (layer === 'humidity') {
    return {
      ...base,
      value: `${formatPercent(day.maxHumidity)} / ${formatPercent(day.minHumidity)}${staleTag}`,
      ariaLabel: `${location.name}: humidity ${formatPercent(day.maxHumidity)} high, ${formatPercent(day.minHumidity)} low on ${dayLabel}.${staleWords}`,
      color: stale ? null : humidityColor(day.maxHumidity),
      stale,
      loading: false,
      failed: false,
    };
  }

  // temperature
  return {
    ...base,
    value: `${formatTemp(day.maxTemp)} / ${formatTemp(day.minTemp)}${staleTag}`,
    ariaLabel: `${location.name}: high ${formatTemp(day.maxTemp)}, low ${formatTemp(day.minTemp)} on ${dayLabel}.${staleWords}`,
    color: stale ? null : temperatureColor(day.maxTemp),
    stale,
    loading: false,
    failed: false,
  };
}
