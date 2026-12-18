import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import type { ReactNode } from 'react';
import { MemoryRouter } from 'react-router';
import { Toaster } from 'sonner';
import { vi } from 'vitest';
import type { CurrentUser, UserRole } from '../api/types';
import { AuthContext, type AuthContextValue } from '../auth/AuthContext';

/** A signed-in user with the given role (the JWT itself is not needed: MSW does not check it). */
export function authAs(role: UserRole): AuthContextValue {
  const names: Record<UserRole, string> = {
    RoomOperator: 'Demo Room Operator 1',
    RegionalManager: 'Demo Regional Manager',
    Administrator: 'Demo Administrator',
  };
  const user: CurrentUser = { id: 2, username: role.toLowerCase(), displayName: names[role], role };
  return {
    user,
    expiresAt: new Date(Date.now() + 3600_000),
    isAuthenticated: true,
    login: vi.fn(),
    logout: vi.fn(),
    hasRole: (...roles) => roles.includes(role),
  };
}

/** A fresh QueryClient per test (no retries, so an error shows at once). */
export function testQueryClient(): QueryClient {
  return new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
}

/** Renders with the same providers as main.tsx: query cache, auth, router and the toast area. */
export function renderWithApp(
  ui: ReactNode,
  {
    role = 'RoomOperator',
    path = '/',
    client = testQueryClient(),
  }: { role?: UserRole; path?: string; client?: QueryClient } = {},
) {
  const result = render(
    <QueryClientProvider client={client}>
      <AuthContext.Provider value={authAs(role)}>
        <MemoryRouter initialEntries={[path]}>{ui}</MemoryRouter>
        <Toaster />
      </AuthContext.Provider>
    </QueryClientProvider>,
  );
  return { ...result, client };
}
