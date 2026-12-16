import { describe, expect, it } from 'vitest';
import { formatBoth, formatDayKey, formatLocal, localDayKey, relative, zoneAbbreviation } from './time';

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
