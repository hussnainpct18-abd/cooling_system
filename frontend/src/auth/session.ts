import type { CurrentUser } from '../api/types';

/**
 * Where the access token lives.
 *
 * Kept in memory (fast, read on every request) AND mirrored to sessionStorage so a page refresh does not log
 * the user out. sessionStorage is per tab and is wiped when the tab closes, so the token does not linger like
 * it would in localStorage. Trade-off (see README): any script running on the page could read it, so the
 * real protection is not running untrusted scripts (no third-party scripts, React escapes output). An
 * httpOnly cookie would hide it from scripts but needs CSRF protection and a backend change.
 */
export interface Session {
  accessToken: string;
  expiresAtUtc: string;
  user: CurrentUser;
}

const KEY = 'coldwatch.session';
let memory: Session | null | undefined;

function isValidShape(value: unknown): value is Session {
  const v = value as Session | null;
  return (
    !!v &&
    typeof v.accessToken === 'string' &&
    typeof v.expiresAtUtc === 'string' &&
    typeof v.user === 'object' &&
    v.user !== null &&
    typeof v.user.role === 'string'
  );
}

export function loadSession(): Session | null {
  if (memory !== undefined) return memory;
  try {
    const raw = sessionStorage.getItem(KEY);
    const parsed: unknown = raw ? JSON.parse(raw) : null;
    memory = isValidShape(parsed) && !isExpired(parsed) ? parsed : null;
  } catch {
    memory = null;
  }
  if (!memory) sessionStorage.removeItem(KEY);
  return memory;
}

export function saveSession(session: Session): void {
  memory = session;
  sessionStorage.setItem(KEY, JSON.stringify(session));
}

export function clearSession(): void {
  memory = null;
  sessionStorage.removeItem(KEY);
}

/** The token for the Authorization header, or null if logged out / expired. */
export function getAccessToken(): string | null {
  const session = loadSession();
  return session && !isExpired(session) ? session.accessToken : null;
}

export function isExpired(session: Session, now: number = Date.now()): boolean {
  return new Date(session.expiresAtUtc).getTime() <= now;
}

/** Only for tests: forget the in-memory copy so the next load reads sessionStorage again. */
export function resetSessionCacheForTests(): void {
  memory = undefined;
}
