import type { AlertListParams } from '../../api/queries/alerts';
import type { AlertSeverity, AlertSort, AlertState, ConditionFamily } from '../../api/types';
import { localDayRangeToUtc } from '../../lib/time';

/**
 * The Alerts page state as it lives in the URL (all strings). Module-level constant so useUrlState
 * gets the same object on every render. Default view: Open + Acknowledged, newest raised first.
 */
export const ALERT_URL_DEFAULTS = {
  state: ['Open', 'Acknowledged'],
  severity: [] as string[],
  family: [] as string[],
  locationId: '',
  roomId: '',
  from: '', // local day "YYYY-MM-DD" in the city's zone
  to: '',
  search: '',
  sort: 'RaisedDesc',
  page: '1',
  pageSize: '50',
  selected: '',
};

export type AlertUrlState = typeof ALERT_URL_DEFAULTS;

export const STATES: AlertState[] = ['Open', 'Acknowledged', 'Resolved'];
export const SEVERITIES: AlertSeverity[] = ['Critical', 'Warning'];
export const FAMILIES: ConditionFamily[] = ['Heat', 'Cold', 'Humidity', 'StaleData', 'RequirementConflict'];

function positiveInt(value: string, fallback: number): number {
  const n = Number.parseInt(value, 10);
  return Number.isFinite(n) && n > 0 ? n : fallback;
}

/** URL strings -> the exact API parameters. Local days become UTC using the city's zone. */
export function toApiParams(url: AlertUrlState, timeZone: string): AlertListParams {
  const { fromUtc, toUtc } = localDayRangeToUtc(url.from || undefined, url.to || undefined, timeZone);
  return {
    state: url.state.filter((s): s is AlertState => STATES.includes(s as AlertState)),
    severity: url.severity.filter((s): s is AlertSeverity => SEVERITIES.includes(s as AlertSeverity)),
    family: url.family.filter((f): f is ConditionFamily => FAMILIES.includes(f as ConditionFamily)),
    locationId: url.locationId ? positiveInt(url.locationId, 0) || undefined : undefined,
    roomId: url.roomId ? positiveInt(url.roomId, 0) || undefined : undefined,
    raisedFromUtc: fromUtc,
    raisedToUtc: toUtc,
    search: url.search.trim() || undefined,
    sort: (url.sort === 'SeverityDesc' ? 'SeverityDesc' : 'RaisedDesc') as AlertSort,
    page: positiveInt(url.page, 1),
    pageSize: [25, 50, 100].includes(Number(url.pageSize)) ? Number(url.pageSize) : 50,
  };
}

/** How many filters differ from the default view (for the FilterBar badge). */
export function activeFilterCount(url: AlertUrlState): number {
  const sameStates =
    url.state.length === ALERT_URL_DEFAULTS.state.length &&
    ALERT_URL_DEFAULTS.state.every((s) => url.state.includes(s));
  return (
    (sameStates ? 0 : 1) +
    (url.severity.length > 0 ? 1 : 0) +
    (url.family.length > 0 ? 1 : 0) +
    (url.locationId ? 1 : 0) +
    (url.roomId ? 1 : 0) +
    (url.from || url.to ? 1 : 0) +
    (url.search ? 1 : 0)
  );
}

/** Everything back to the default view (keeps the sort and page size the user picked). */
export const CLEARED_FILTERS: Partial<AlertUrlState> = {
  state: ALERT_URL_DEFAULTS.state,
  severity: [],
  family: [],
  locationId: '',
  roomId: '',
  from: '',
  to: '',
  search: '',
  page: '1',
};
