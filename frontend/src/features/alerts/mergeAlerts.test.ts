import { describe, expect, it } from 'vitest';
import type { AlertListParams } from '../../api/queries/alerts';
import type { AlertListResponse } from '../../api/types';
import { alertItem } from '../../test/alertFixtures';
import { mergeAlerts } from './mergeAlerts';

const openView: AlertListParams = {
  state: ['Open', 'Acknowledged'],
  severity: [],
  family: [],
  sort: 'RaisedDesc',
  page: 1,
  pageSize: 50,
};

function page(items = [alertItem({ id: 1, raisedAtUtc: '2026-12-17T10:00:00Z' })]): AlertListResponse {
  return {
    items,
    page: 1,
    pageSize: 50,
    totalCount: items.length,
    totalPages: 1,
    serverTimeUtc: '2026-12-17T10:00:00Z',
  };
}

describe('mergeAlerts', () => {
  it('adds a new matching alert at the top and reports it as added', () => {
    const fresh = alertItem({ id: 2, raisedAtUtc: '2026-12-17T11:00:00Z' });
    const { page: merged, added } = mergeAlerts(page(), [fresh], openView, '2026-12-17T11:00:05Z');
    expect(merged.items.map((a) => a.id)).toEqual([2, 1]);
    expect(merged.totalCount).toBe(2);
    expect(merged.serverTimeUtc).toBe('2026-12-17T11:00:05Z');
    expect(added).toEqual([2]);
  });

  it('replaces a changed alert in place (a repeat raises Seen, no duplicate row)', () => {
    const repeated = alertItem({ id: 1, raisedAtUtc: '2026-12-17T10:00:00Z', occurrenceCount: 7 });
    const { page: merged, added } = mergeAlerts(page(), [repeated], openView, '2026-12-17T11:00:00Z');
    expect(merged.items).toHaveLength(1);
    expect(merged.items[0]?.occurrenceCount).toBe(7);
    expect(added).toEqual([]);
  });

  it('removes an alert that no longer matches the filters (resolved in an open view)', () => {
    const resolved = alertItem({ id: 1, state: 'Resolved' });
    const { page: merged } = mergeAlerts(page(), [resolved], openView, '2026-12-17T11:00:00Z');
    expect(merged.items).toHaveLength(0);
    expect(merged.totalCount).toBe(0);
  });

  it('ignores changes that do not match (another city)', () => {
    const elsewhere = alertItem({ id: 3, locationId: 2 });
    const { page: merged } = mergeAlerts(page(), [elsewhere], { ...openView, locationId: 1 }, 'x');
    expect(merged.items.map((a) => a.id)).toEqual([1]);
  });

  it('keeps the API order for SeverityDesc (Critical first)', () => {
    const current = page([alertItem({ id: 1, severity: 'Warning', raisedAtUtc: '2026-12-17T12:00:00Z' })]);
    const critical = alertItem({ id: 2, severity: 'Critical', raisedAtUtc: '2026-12-17T09:00:00Z' });
    const { page: merged } = mergeAlerts(current, [critical], { ...openView, sort: 'SeverityDesc' }, 'x');
    expect(merged.items.map((a) => a.id)).toEqual([2, 1]);
  });

  it('does not insert newcomers on page 2, but counts them', () => {
    const current = { ...page(), page: 2 };
    const fresh = alertItem({ id: 9, raisedAtUtc: '2026-12-17T12:00:00Z' });
    const { page: merged, added } = mergeAlerts(current, [fresh], { ...openView, page: 2 }, 'x');
    expect(merged.items.map((a) => a.id)).toEqual([1]);
    expect(merged.totalCount).toBe(2);
    expect(added).toEqual([]);
  });
});
