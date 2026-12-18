/**
 * Search, sort and paging for SMALL lists the API returns whole (locations, rooms, products, users).
 * The state lives in the URL (useUrlState), e.g. ?q=khi&sort=-code&page=2. This only orders and slices
 * what the server sent; it never computes business values.
 */
export interface ClientTableState {
  q: string;
  /** Column key, "-" in front = descending. */
  sort: string;
  page: string;
  pageSize: string;
}

export type SortValue = string | number | boolean | null | undefined;

export function applyClientTable<T>(
  rows: T[] | undefined,
  state: ClientTableState,
  searchText: (row: T) => string,
  sortValue: (row: T, key: string) => SortValue,
): { rows: T[] | undefined; total: number; page: number; pageSize: number } {
  const pageSize = [10, 25, 50, 100].includes(Number(state.pageSize)) ? Number(state.pageSize) : 25;
  if (!rows) return { rows: undefined, total: 0, page: 1, pageSize };

  const needle = state.q.trim().toLowerCase();
  const filtered = needle ? rows.filter((r) => searchText(r).toLowerCase().includes(needle)) : rows;

  const descending = state.sort.startsWith('-');
  const key = descending ? state.sort.slice(1) : state.sort;
  const sorted = key
    ? [...filtered].sort((a, b) => compare(sortValue(a, key), sortValue(b, key), descending))
    : filtered;

  const lastPage = Math.max(1, Math.ceil(sorted.length / pageSize));
  const page = Math.min(Math.max(1, Number(state.page) || 1), lastPage);
  return { rows: sorted.slice((page - 1) * pageSize, page * pageSize), total: sorted.length, page, pageSize };
}

function compare(a: SortValue, b: SortValue, descending: boolean): number {
  if (a === b) return 0;
  if (a === null || a === undefined) return 1; // empty values last, in both directions
  if (b === null || b === undefined) return -1;
  const order =
    typeof a === 'string' && typeof b === 'string'
      ? a.localeCompare(b, 'en', { numeric: true })
      : a < b
        ? -1
        : 1;
  return descending ? -order : order;
}

/** Clicking the sorted column flips it; another column starts A to Z. */
export function nextSort(current: string, key: string): string {
  if (current === key) return `-${key}`;
  return key;
}

/** For DataTable: which column is sorted, and which way. */
export function sortProps(sort: string): { sort: string; sortDirection: 'ascending' | 'descending' } {
  return sort.startsWith('-')
    ? { sort: sort.slice(1), sortDirection: 'descending' }
    : { sort, sortDirection: 'ascending' };
}
