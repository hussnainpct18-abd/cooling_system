import { useSyncExternalStore } from 'react';

/**
 * User display preferences kept in localStorage (they are not secret and should survive a sign-out).
 * useSyncExternalStore keeps every component that reads them in step when one changes.
 */
export interface Preferences {
  reduceMotion: boolean;
  force2D: boolean;
}

const KEY = 'coldwatch.preferences';
const DEFAULTS: Preferences = { reduceMotion: false, force2D: false };
const listeners = new Set<() => void>();

let current: Preferences = read();

function read(): Preferences {
  try {
    const raw = localStorage.getItem(KEY);
    return raw ? { ...DEFAULTS, ...(JSON.parse(raw) as Partial<Preferences>) } : DEFAULTS;
  } catch {
    return DEFAULTS;
  }
}

export function setPreference<K extends keyof Preferences>(key: K, value: Preferences[K]): void {
  current = { ...current, [key]: value };
  try {
    localStorage.setItem(KEY, JSON.stringify(current));
  } catch {
    // Private mode / storage full: keep the in-memory value only.
  }
  listeners.forEach((l) => l());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

export function usePreferences(): Preferences {
  return useSyncExternalStore(subscribe, () => current);
}

const REDUCED_QUERY = '(prefers-reduced-motion: reduce)';

function subscribeMedia(listener: () => void) {
  const mq = window.matchMedia?.(REDUCED_QUERY);
  mq?.addEventListener('change', listener);
  return () => mq?.removeEventListener('change', listener);
}

/** True if the OS asks for reduced motion OR the user switched it on in the user menu. */
export function useReducedMotion(): boolean {
  const { reduceMotion } = usePreferences();
  const system = useSyncExternalStore(
    subscribeMedia,
    () => window.matchMedia?.(REDUCED_QUERY).matches ?? false,
  );
  return reduceMotion || system;
}
