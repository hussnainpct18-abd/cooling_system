import { describe, expect, it } from 'vitest';
import { applyClientTable, nextSort } from './clientTable';

const rows = [
  { code: 'KHI-02', cap: 52 },
  { code: 'KHI-01', cap: 30 },
  { code: 'LHE-01', cap: null },
];
const text = (r: (typeof rows)[number]) => r.code;
const value = (r: (typeof rows)[number], key: string) => (key === 'cap' ? r.cap : r.code);

describe('applyClientTable', () => {
  it('searches, sorts A to Z and pages', () => {
    const result = applyClientTable(rows, { q: 'khi', sort: 'code', page: '1', pageSize: '10' }, text, value);
    expect(result.rows?.map((r) => r.code)).toEqual(['KHI-01', 'KHI-02']);
    expect(result.total).toBe(2);
  });

  it('sorts descending with "-" and keeps empty values last', () => {
    const result = applyClientTable(rows, { q: '', sort: '-cap', page: '1', pageSize: '10' }, text, value);
    expect(result.rows?.map((r) => r.code)).toEqual(['KHI-02', 'KHI-01', 'LHE-01']);
  });

  it('clamps the page to the last page', () => {
    const result = applyClientTable(rows, { q: '', sort: '', page: '9', pageSize: '10' }, text, value);
    expect(result.page).toBe(1);
  });

  it('flips the direction on the second click', () => {
    expect(nextSort('code', 'code')).toBe('-code');
    expect(nextSort('-code', 'cap')).toBe('cap');
  });
});
