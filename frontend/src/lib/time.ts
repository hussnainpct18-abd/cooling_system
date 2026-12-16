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
