/** Number formatting used across the UI (always paired with the `num` class for tabular digits). */

export function formatTemp(celsius: number | null | undefined, decimals = 0): string {
  if (celsius == null || Number.isNaN(celsius)) return '—';
  return `${celsius.toFixed(decimals)}°`;
}

export function formatTempC(celsius: number | null | undefined, decimals = 1): string {
  if (celsius == null || Number.isNaN(celsius)) return '—';
  return `${celsius.toFixed(decimals)} °C`;
}

export function formatPercent(value: number | null | undefined): string {
  if (value == null || Number.isNaN(value)) return '—';
  return `${Math.round(value)}%`;
}

export function pluralize(count: number, singular: string, plural = `${singular}s`): string {
  return `${count} ${count === 1 ? singular : plural}`;
}
