/**
 * Time helpers. Rule for the whole app: the API sends and stores UTC ("...Z"); we only convert to a
 * city's own time zone when DISPLAYING, using Intl with an explicit `timeZone` (never the browser zone
 * by accident). No date library needed: Intl is built into every browser.
 */

/**
 * Intl prints "GMT+5" for Asia/Karachi in every English locale. Operators know it as "PKT", so we keep a
 * short map for the zones our locations use; any other zone falls back to what Intl gives.
 */
const ZONE_ABBREVIATIONS: Record<string, string> = {
  'Asia/Karachi': 'PKT',
  UTC: 'UTC',
  'Etc/UTC': 'UTC',
};

export function zoneAbbreviation(timeZone: string, at: Date = new Date()): string {
  const known = ZONE_ABBREVIATIONS[timeZone];
  if (known) return known;
  const part = new Intl.DateTimeFormat('en-GB', { timeZone, timeZoneName: 'short' })
    .formatToParts(at)
    .find((p) => p.type === 'timeZoneName');
  return part?.value ?? timeZone;
}

function toDate(value: string | Date): Date {
  return typeof value === 'string' ? new Date(value) : value;
}

/** "20:45" (24-hour) in the given zone. */
export function formatLocal(value: string | Date, timeZone: string): string {
  return new Intl.DateTimeFormat('en-GB', {
    timeZone,
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  }).format(toDate(value));
}

/** "20:45 PKT · 15:45 UTC": local time first (what the operator lives in), UTC second (what the API stores). */
export function formatBoth(value: string | Date, timeZone: string): string {
  const date = toDate(value);
  return `${formatLocal(date, timeZone)} ${zoneAbbreviation(timeZone, date)} · ${formatLocal(date, 'UTC')} UTC`;
}

/** "Wed 16 Dec, 20:45" in the given zone (for full timestamps in panels). */
export function formatDateTimeLocal(value: string | Date, timeZone: string): string {
  return new Intl.DateTimeFormat('en-GB', {
    timeZone,
    weekday: 'short',
    day: '2-digit',
    month: 'short',
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  }).format(toDate(value));
}

/**
 * THE app-wide timestamp format: "Thu 17 Dec, 14:00 PKT" (the city's local time and its zone).
 * Used for every full date + time a person reads in Part 3 screens.
 */
export function formatStamp(value: string | Date, timeZone: string): string {
  const date = toDate(value);
  return `${formatDateTimeLocal(date, timeZone)} ${zoneAbbreviation(timeZone, date)}`;
}

const relativeFormat = new Intl.RelativeTimeFormat('en', { numeric: 'auto' });

/** "8 minutes ago", "in 2 hours", "now". */
export function relative(value: string | Date, now: Date = new Date()): string {
  const diffSeconds = Math.round((toDate(value).getTime() - now.getTime()) / 1000);
  const abs = Math.abs(diffSeconds);
  if (abs < 45) return 'just now';
  if (abs < 3600) return relativeFormat.format(Math.round(diffSeconds / 60), 'minute');
  if (abs < 86400) return relativeFormat.format(Math.round(diffSeconds / 3600), 'hour');
  return relativeFormat.format(Math.round(diffSeconds / 86400), 'day');
}

/** The calendar day ("2026-12-16") that an instant falls on IN the given zone. en-CA formats as YYYY-MM-DD. */
export function localDayKey(value: string | Date, timeZone: string): string {
  return new Intl.DateTimeFormat('en-CA', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(toDate(value));
}

/** "WED 16" for a day key. The key is a plain calendar date, so it is formatted in UTC to avoid a shift. */
export function formatDayKey(dayKey: string): string {
  const date = new Date(`${dayKey}T12:00:00Z`);
  const weekday = new Intl.DateTimeFormat('en-GB', { timeZone: 'UTC', weekday: 'short' }).format(date);
  const day = new Intl.DateTimeFormat('en-GB', { timeZone: 'UTC', day: '2-digit' }).format(date);
  return `${weekday.toUpperCase()} ${day}`;
}

/** The zone's offset from UTC (in ms) at one instant, e.g. +5 h for Asia/Karachi. Read from Intl. */
function zoneOffsetMs(instant: Date, timeZone: string): number {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    hourCycle: 'h23',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  }).formatToParts(instant);
  const get = (type: string) => Number(parts.find((p) => p.type === type)?.value);
  const wallAsUtc = Date.UTC(
    get('year'),
    get('month') - 1,
    get('day'),
    get('hour'),
    get('minute'),
    get('second'),
  );
  return wallAsUtc - Math.floor(instant.getTime() / 1000) * 1000;
}

/**
 * A wall-clock time in a city ("2026-12-17T14:00" in Asia/Karachi) -> the UTC instant
 * (2026-12-17T09:00:00.000Z). Used for date filters and the simulator, so a filter means the city's
 * day, not the browser's. Two passes handle a daylight-saving change between the guess and the answer.
 */
export function zonedTimeToUtc(localDateTime: string, timeZone: string): Date {
  const [datePart = '', timePart = '00:00'] = localDateTime.split('T');
  const [y, m, d] = datePart.split('-').map(Number);
  const [hh, mm] = timePart.split(':').map(Number);
  const guess = Date.UTC(y ?? 1970, (m ?? 1) - 1, d ?? 1, hh ?? 0, mm ?? 0);
  const first = guess - zoneOffsetMs(new Date(guess), timeZone);
  return new Date(guess - zoneOffsetMs(new Date(first), timeZone));
}

/** The day after a "YYYY-MM-DD" key (calendar arithmetic, no time zone involved). */
export function nextDayKey(dayKey: string): string {
  const date = new Date(`${dayKey}T12:00:00Z`);
  date.setUTCDate(date.getUTCDate() + 1);
  return date.toISOString().slice(0, 10);
}

/**
 * Local date range ("from" and "to" days, both included) -> UTC instants for the API:
 * from = local midnight of `from`; to = local midnight of the day AFTER `to` (exclusive end).
 * Asia/Karachi 2026-12-17..2026-12-17 -> 2026-12-16T19:00Z .. 2026-12-17T19:00Z.
 */
export function localDayRangeToUtc(
  from: string | undefined,
  to: string | undefined,
  timeZone: string,
): { fromUtc?: string; toUtc?: string } {
  return {
    fromUtc: from ? zonedTimeToUtc(`${from}T00:00`, timeZone).toISOString() : undefined,
    toUtc: to ? zonedTimeToUtc(`${nextDayKey(to)}T00:00`, timeZone).toISOString() : undefined,
  };
}

/** "2026-12-17T14:00" in the zone (the value format of <input type="datetime-local">). */
export function toLocalInputValue(value: string | Date, timeZone: string): string {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone,
    hourCycle: 'h23',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  }).formatToParts(toDate(value));
  const get = (type: string) => parts.find((p) => p.type === type)?.value ?? '00';
  return `${get('year')}-${get('month')}-${get('day')}T${get('hour')}:${get('minute')}`;
}

/** "Thu 14:00" in the zone: short form for "Expected Thu 14:00". */
export function formatWeekdayTime(value: string | Date, timeZone: string): string {
  return new Intl.DateTimeFormat('en-GB', {
    timeZone,
    weekday: 'short',
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  }).format(toDate(value));
}

/** "4 min 12 s", "850 ms": a duration between two instants (or null if not finished). */
export function formatDuration(startUtc: string, endUtc: string | null | undefined): string {
  if (!endUtc) return '—';
  const ms = new Date(endUtc).getTime() - new Date(startUtc).getTime();
  if (ms < 1000) return `${Math.max(0, ms)} ms`;
  const seconds = Math.round(ms / 1000);
  if (seconds < 60) return `${seconds} s`;
  return `${Math.floor(seconds / 60)} min ${seconds % 60} s`;
}
