import { describe, expect, it } from 'vitest';
import type { LatestWeatherResponse, LocationResponse, WeatherReading } from '../../api/types';
import { buildMarker, coveredDays, forecastWindow, summarizeDay } from './cityData';

// Test fixtures in the exact API shape (see src/api/generated/schema.ts). Not shown anywhere in the app.
function reading(
  id: number,
  validAtUtc: string,
  temperatureC: number,
  humidityPct: number,
  type: 'Observation' | 'Forecast' = 'Forecast',
): WeatherReading {
  return {
    id,
    locationId: 1,
    fetchRunId: 1,
    readingType: type,
    validAtUtc,
    fetchedAtUtc: '2026-12-16T15:00:00Z',
    temperatureC,
    humidityPct,
    source: 'open-meteo',
  };
}

const location: LocationResponse = {
  id: 1,
  name: 'Karachi',
  countryCode: 'PK',
  latitude: 24.86,
  longitude: 67.0,
  timeZone: 'Asia/Karachi',
  isActive: true,
  createdAtUtc: '2026-12-14T08:00:00Z',
};

function latest(isStale = false): LatestWeatherResponse {
  return {
    locationId: 1,
    locationName: 'Karachi',
    timeZone: 'Asia/Karachi',
    freshness: {
      lastSuccessfulFetchUtc: '2026-12-16T15:00:00Z',
      ageMinutes: 8,
      isStale,
      staleAfterMinutes: 360,
    },
    observation: reading(1, '2026-12-16T15:45:00Z', 21.4, 79, 'Observation'),
    forecast: [
      reading(2, '2026-12-16T10:00:00Z', 30.2, 40), // 15:00 PKT on the 16th
      reading(3, '2026-12-16T18:00:00Z', 18.6, 85), // 23:00 PKT on the 16th
      reading(4, '2026-12-16T20:00:00Z', 17.0, 88), // 01:00 PKT on the 17th
    ],
  };
}

describe('Overview data', () => {
  it('summarises a city by its LOCAL day', () => {
    expect(summarizeDay(latest(), '2026-12-16')).toEqual({
      minTemp: 18.6,
      maxTemp: 30.2,
      minHumidity: 40,
      maxHumidity: 85,
      readings: 3,
    });
    expect(summarizeDay(latest(), '2026-12-17')?.maxTemp).toBe(17.0);
    expect(summarizeDay(latest(), '2026-12-20')).toBeNull();
  });

  it('lists the local days the data covers', () => {
    expect(coveredDays([latest()])).toEqual(['2026-12-16', '2026-12-17']);
  });

  it('keeps the next 48 h of forecast for the chart', () => {
    const points = forecastWindow(latest(), new Date('2026-12-16T17:30:00Z'));
    expect(points.map((p) => p.id)).toEqual([3, 4]);
  });

  it('builds a temperature marker with text, not just colour', () => {
    const marker = buildMarker(
      { location, latest: latest(), isPending: false, isError: false },
      'temperature',
      '2026-12-16',
      'today',
    );
    expect(marker.value).toBe('30° / 19°');
    expect(marker.ariaLabel).toBe('Karachi: high 30°, low 19° on today.');
    expect(marker.color).not.toBeNull();
    expect(marker.stale).toBe(false);
  });

  it('marks stale data with the word STALE and no colour', () => {
    const marker = buildMarker(
      { location, latest: latest(true), isPending: false, isError: false },
      'temperature',
      '2026-12-16',
      'today',
    );
    expect(marker.value).toBe('30° / 19° · STALE');
    expect(marker.color).toBeNull();
    expect(marker.stale).toBe(true);
  });

  it('shows NO DATA when the weather request failed', () => {
    const marker = buildMarker(
      { location, isPending: false, isError: true },
      'temperature',
      '2026-12-16',
      'today',
    );
    expect(marker.value).toBe('NO DATA');
    expect(marker.failed).toBe(true);
  });

  it('shows the age on the freshness layer', () => {
    const marker = buildMarker(
      { location, latest: latest(), isPending: false, isError: false },
      'freshness',
      '2026-12-16',
      'today',
    );
    expect(marker.value).toBe('8 MIN');
  });
});
