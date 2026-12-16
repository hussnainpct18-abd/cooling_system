import { apiFetch } from '../client';
import type { CurrentUser, LoginRequest, LoginResponse } from '../types';

/** POST /api/auth/login. auth:false, so a 401 here is "wrong username or password", not "session expired". */
export function login(request: LoginRequest): Promise<LoginResponse> {
  return apiFetch<LoginResponse>('/api/auth/login', { method: 'POST', body: request, auth: false });
}

/** GET /api/auth/me: who the server thinks the token belongs to. */
export function fetchCurrentUser(signal?: AbortSignal): Promise<CurrentUser> {
  return apiFetch<CurrentUser>('/api/auth/me', { signal });
}
