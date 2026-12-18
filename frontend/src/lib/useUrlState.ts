import { useCallback, useMemo } from 'react';
import { useSearchParams } from 'react-router';

/** A value kept in the URL: a single string, or a list (written as repeated keys: ?state=Open&state=Acknowledged). */
export type UrlValue = string | string[];
export type UrlState = Record<string, UrlValue>;

/**
 * Keeps filters, sort, page and the selected id in the URL query string, so a filtered view can be shared
 * as a link and survives a refresh and Back/Forward (the browser history IS the state).
 *
 * - Keys missing from the URL use the given defaults, and values equal to their default are left out of the
 *   URL, so links stay short.
 * - A list that the user emptied on purpose is written as "?state=" (one empty value) so it is not mistaken
 *   for "use the default".
 * - `set` pushes a new history entry; pass { replace: true } for changes that should not create one
 *   (e.g. typing in a search box).
 */
export function useUrlState<T extends UrlState>(defaults: T) {
  const [searchParams, setSearchParams] = useSearchParams();

  const values = useMemo(() => readValues(searchParams, defaults), [searchParams, defaults]);

  const set = useCallback(
    (patch: Partial<T>, options: { replace?: boolean } = {}) => {
      setSearchParams(
        (current) => {
          const next = new URLSearchParams(current);
          for (const [key, value] of Object.entries(patch)) {
            next.delete(key);
            if (value === undefined) continue;
            const fallback = defaults[key];
            if (sameValue(value, fallback)) continue; // default: keep the URL short
            if (Array.isArray(value)) {
              if (value.length === 0) next.append(key, '');
              else value.forEach((v) => next.append(key, v));
            } else if (value !== '') {
              next.set(key, value);
            } else if (fallback !== undefined && fallback !== '') {
              next.set(key, ''); // explicitly emptied while the default is not empty
            }
          }
          return next;
        },
        { replace: options.replace ?? false },
      );
    },
    [defaults, setSearchParams],
  );

  return [values, set] as const;
}

export function readValues<T extends UrlState>(searchParams: URLSearchParams, defaults: T): T {
  const result: UrlState = {};
  for (const [key, fallback] of Object.entries(defaults)) {
    if (!searchParams.has(key)) {
      result[key] = fallback;
    } else if (Array.isArray(fallback)) {
      result[key] = searchParams.getAll(key).filter((v) => v !== '');
    } else {
      result[key] = searchParams.get(key) ?? '';
    }
  }
  return result as T;
}

function sameValue(a: UrlValue, b: UrlValue | undefined): boolean {
  if (b === undefined) return a === '' || (Array.isArray(a) && a.length === 0);
  if (Array.isArray(a) && Array.isArray(b)) return a.length === b.length && a.every((v, i) => v === b[i]);
  return a === b;
}
