import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { useLocation, useNavigate } from 'react-router';
import { toast } from 'sonner';
import { setUnauthorizedHandler } from '../api/client';
import { login as loginRequest } from '../api/queries/auth';
import type { CurrentUser, UserRole } from '../api/types';
import { AuthContext, type AuthContextValue } from './AuthContext';
import { tokenExpiry } from './jwt';
import { clearSession, loadSession, saveSession, type Session } from './session';

/**
 * Holds who is logged in. Lives INSIDE the router (in the root route) so it can navigate to /login.
 * - login(): POST /api/auth/login, store the session, start the expiry timer.
 * - logout(): forget the token and every cached API answer (the next user must not see them).
 * - A 401 from any request (token expired/revoked) or the expiry timer firing → "Session expired".
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(() => loadSession());
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const location = useLocation();
  const locationRef = useRef(location);
  locationRef.current = location;

  const endSession = useCallback(
    (reason: 'manual' | 'expired') => {
      clearSession();
      setSession(null);
      queryClient.clear();
      if (reason === 'expired') {
        const { pathname, search } = locationRef.current;
        const returnTo = pathname.startsWith('/login')
          ? ''
          : `?returnTo=${encodeURIComponent(pathname + search)}`;
        toast.warning('Session expired', { description: 'Please sign in again.', id: 'session-expired' });
        navigate(`/login${returnTo}`, { replace: true });
      } else {
        navigate('/login', { replace: true });
      }
    },
    [navigate, queryClient],
  );

  // Any API call that gets a 401 while we sent a token ends the session.
  useEffect(() => {
    setUnauthorizedHandler(() => endSession('expired'));
    return () => setUnauthorizedHandler(null);
  }, [endSession]);

  // Log out exactly when the token expires (JWT `exp`, falling back to the server's expiresAtUtc).
  const expiresAt = useMemo(() => {
    if (!session) return null;
    return tokenExpiry(session.accessToken) ?? new Date(session.expiresAtUtc);
  }, [session]);

  useEffect(() => {
    if (!expiresAt) return;
    const ms = expiresAt.getTime() - Date.now();
    // setTimeout is limited to ~24.8 days; tokens last at most 24 h, so this is safe.
    const timer = window.setTimeout(() => endSession('expired'), Math.max(ms, 0));
    return () => window.clearTimeout(timer);
  }, [expiresAt, endSession]);

  const login = useCallback(async (username: string, password: string): Promise<CurrentUser> => {
    const response = await loginRequest({ username, password });
    const next: Session = {
      accessToken: response.accessToken,
      expiresAtUtc: response.expiresAtUtc,
      user: response.user,
    };
    saveSession(next);
    setSession(next);
    return response.user;
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({
      user: session?.user ?? null,
      expiresAt,
      isAuthenticated: session !== null,
      login,
      logout: (reason = 'manual') => endSession(reason),
      hasRole: (...roles: UserRole[]) => (session ? roles.includes(session.user.role) : false),
    }),
    [session, expiresAt, login, endSession],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
