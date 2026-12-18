import { describe, expect, it } from 'vitest';
import {
  formatBoth,
  formatStamp,
  formatDayKey,
  formatLocal,
  localDayKey,
  localDayRangeToUtc,
  relative,
  zonedTimeToUtc,
  zoneAbbreviation,
} from './time';

// 2026-12-16T15:45:00Z is 20:45 in Karachi (UTC+5, no daylight saving).
const INSTANT = '2026-12-16T15:45:00Z';

describe('time helpers', () => {
  it('formats in the given zone, not the browser zone', () => {
    expect(formatLocal(INSTANT, 'Asia/Karachi')).toBe('20:45');
    expect(formatLocal(INSTANT, 'UTC')).toBe('15:45');
  });

  it('formatBoth shows local first, then UTC', () => {
    expect(formatBoth(INSTANT, 'Asia/Karachi')).toBe('20:45 PKT · 15:45 UTC');
  });

  it('uses Intl for zones without a known abbreviation', () => {
    // Whatever the ICU data calls it ("GST" or "GMT+4"), it comes from Intl, not our map.
    expect(zoneAbbreviation('Asia/Dubai', new Date(INSTANT))).toMatch(/^(GST|GMT\+4)$/);
  });

  it('puts an instant on the local calendar day', () => {
    // 20:00 UTC on the 16th is already 01:00 on the 17th in Karachi.
    expect(localDayKey('2026-12-16T20:00:00Z', 'Asia/Karachi')).toBe('2026-12-17');
    expect(localDayKey('2026-12-16T20:00:00Z', 'UTC')).toBe('2026-12-16');
  });

  it('labels a day key without shifting it', () => {
    expect(formatDayKey('2026-12-16')).toBe('WED 16');
  });

  it('describes relative times', () => {
    const now = new Date('2026-12-16T16:00:00Z');
    expect(relative('2026-12-16T15:59:50Z', now)).toBe('just now');
    expect(relative('2026-12-16T15:52:00Z', now)).toBe('8 minutes ago');
    expect(relative('2026-12-16T13:00:00Z', now)).toBe('3 hours ago');
    expect(relative('2026-12-16T18:00:00Z', now)).toBe('in 2 hours');
    expect(relative('2026-12-14T16:00:00Z', now)).toBe('2 days ago');
  });
});

describe('local dates to UTC (alert "Raised" filter)', () => {
  it('turns a Karachi day into the matching UTC range (end exclusive)', () => {
    // Karachi is UTC+5 with no daylight saving: 17 Dec 00:00 PKT = 16 Dec 19:00 UTC.
    expect(localDayRangeToUtc('2026-12-17', '2026-12-17', 'Asia/Karachi')).toEqual({
      fromUtc: '2026-12-16T19:00:00.000Z',
      toUtc: '2026-12-17T19:00:00.000Z',
    });
  });

  it('leaves out an empty side', () => {
    expect(localDayRangeToUtc('', '2026-12-31', 'Asia/Karachi')).toEqual({
      fromUtc: undefined,
      toUtc: '2026-12-31T19:00:00.000Z', // the end of 31 Dec PKT = 1 Jan 00:00 PKT
    });
  });

  it('converts a local wall-clock time in another zone', () => {
    expect(zonedTimeToUtc('2026-12-17T14:00', 'UTC').toISOString()).toBe('2026-12-17T14:00:00.000Z');
  });
});

describe('formatStamp', () => {
  it('prints the one app-wide format with the zone', () => {
    expect(formatStamp('2026-12-17T09:00:00Z', 'Asia/Karachi')).toBe('Thu 17 Dec, 14:00 PKT');
  });
});
