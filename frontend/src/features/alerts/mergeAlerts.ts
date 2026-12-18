import type { AlertListParams } from '../../api/queries/alerts';
import type { AlertItem, AlertListResponse } from '../../api/types';

/**
 * Merging a polling answer (alerts changed since the last poll) into a cached page.
 * Pure functions, unit-tested in mergeAlerts.test.ts.
 *
 * The server already filtered the FULL list. The delta, however, is asked for WITHOUT filters, so the
 * client must decide, for each changed alert, whether it belongs in this page: matchesFilters() mirrors
 * the API's WHERE clause (same fields, same rules).
 */
export function matchesFilters(alert: AlertItem, p: AlertListParams): boolean {
  if (p.state.length > 0 && !p.state.includes(alert.state)) return false;
  if (p.severity.length > 0 && !p.severity.includes(alert.severity)) return false;
  if (p.family.length > 0 && !p.family.includes(alert.family)) return false;
  if (p.locationId !== undefined && alert.locationId !== p.locationId) return false;
  if (p.roomId !== undefined && alert.roomId !== p.roomId) return false;
  const raised = Date.parse(alert.raisedAtUtc);
  if (p.raisedFromUtc && raised < Date.parse(p.raisedFromUtc)) return false;
  if (p.raisedToUtc && raised >= Date.parse(p.raisedToUtc)) return false;
  if (p.search) {
    const needle = p.search.toLowerCase();
    const hay = `${alert.roomCode} ${alert.roomName} ${alert.summary}`.toLowerCase();
    if (!hay.includes(needle)) return false;
  }
  return true;
}

/** Same order as the API: RaisedDesc = newest first; SeverityDesc = Critical first, then newest. */
export function compareAlerts(sort: AlertListParams['sort']) {
  return (a: AlertItem, b: AlertItem): number => {
    if (sort === 'SeverityDesc' && a.severity !== b.severity) return a.severity === 'Critical' ? -1 : 1;
    const diff = Date.parse(b.raisedAtUtc) - Date.parse(a.raisedAtUtc);
    if (diff !== 0) return diff;
    return b.id - a.id;
  };
}

export interface MergeResult {
  page: AlertListResponse;
  /** Ids that are new on this page (for the short row highlight). */
  added: number[];
}

/**
 * 1. Changed alerts already on the page are replaced by their new version.
 * 2. Those that no longer match the filters (e.g. resolved in an "open" view) are removed.
 * 3. New matching alerts are added (page 1 only: on later pages they belong to an earlier page).
 * 4. The page is re-sorted with the API's order and cut to pageSize; totalCount is adjusted.
 */
export function mergeAlerts(
  current: AlertListResponse,
  changed: AlertItem[],
  params: AlertListParams,
  serverTimeUtc: string,
): MergeResult {
  const byId = new Map(changed.map((a) => [a.id, a]));
  const onPage = new Set(current.items.map((a) => a.id));

  const updated = current.items
    .map((a) => byId.get(a.id) ?? a)
    .filter((a) => !byId.has(a.id) || matchesFilters(a, params));
  const removed = current.items.length - updated.length;

  const newcomers =
    params.page === 1 ? changed.filter((a) => !onPage.has(a.id) && matchesFilters(a, params)) : [];
  const newOtherPages =
    params.page === 1 ? 0 : changed.filter((a) => !onPage.has(a.id) && matchesFilters(a, params)).length;

  const items = [...newcomers, ...updated].sort(compareAlerts(params.sort)).slice(0, params.pageSize);
  const totalCount = Math.max(0, current.totalCount - removed + newcomers.length + newOtherPages);

  return {
    page: {
      ...current,
      items,
      totalCount,
      totalPages: Math.ceil(totalCount / current.pageSize),
      serverTimeUtc,
    },
    added: newcomers.map((a) => a.id),
  };
}
