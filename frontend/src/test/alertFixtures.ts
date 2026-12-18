import type { AlertDetail, AlertItem } from '../api/types';

/**
 * Alert fixtures shaped exactly like the API's AlertListItem / AlertDetailResponse
 * (see src/api/generated/schema.ts). Used only by tests.
 */
export function alertItem(overrides: Partial<AlertItem> = {}): AlertItem {
  return {
    id: 10,
    roomId: 2,
    roomCode: 'KHI-02',
    roomName: 'Frozen',
    locationId: 1,
    locationName: 'Karachi',
    timeZone: 'Asia/Karachi',
    family: 'Heat',
    severity: 'Critical',
    state: 'Open',
    ruleCode: 'HEAT_OBSERVED_ABOVE_LIMIT',
    summary: 'Outside 41°C is above the heat limit 34°C.',
    raisedAtUtc: '2026-12-17T15:20:00Z',
    lastSeenAtUtc: '2026-12-17T15:20:00Z',
    updatedAtUtc: '2026-12-17T15:20:00Z',
    occurrenceCount: 1,
    consecutiveClearChecks: 0,
    isForecast: false,
    expectedAtUtc: null,
    resolvedAtUtc: null,
    version: 1,
    ...overrides,
  };
}

export function alertDetail(
  overrides: Partial<AlertDetail> = {},
  alert: Partial<AlertItem> = {},
): AlertDetail {
  return {
    alert: alertItem(alert),
    snapshot: {
      ruleCode: 'HEAT_OBSERVED_ABOVE_LIMIT',
      family: 'Heat',
      severity: 'Critical',
      measure: 'Temperature',
      unit: '°C',
      value: 41,
      limit: 34,
      criticalLimit: 34,
      comparison: 'Above',
      marginC: 2,
      formula: 'Limit 34°C = room max -18°C + cooling capacity 52°C. Warning from 32°C (margin 2°C).',
      explanation: 'Outside 41°C is above the heat limit 34°C.',
      readingType: 'Observation',
      readingValidAtUtc: '2026-12-17T15:20:00Z',
      room: {
        code: 'KHI-02',
        name: 'Frozen',
        minTempC: -25,
        maxTempC: -18,
        maxHumidityPct: 90,
        coolingCapacityC: 52,
      },
      evaluatedAtUtc: '2026-12-17T15:20:00Z',
    },
    firstReading: undefined,
    latestReading: undefined,
    events: [
      {
        id: 1,
        type: 'Raised',
        atUtc: '2026-12-17T15:20:00Z',
        actorName: null,
        toSeverity: 'Critical',
        note: 'Outside 41°C is above the heat limit 34°C.',
      },
    ],
    clearChecksToResolve: 3,
    raisedByEvaluationRunId: 5,
    resolvedByName: null,
    ...overrides,
  };
}
