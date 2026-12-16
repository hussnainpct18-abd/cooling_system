import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { describe, expect, it, vi } from 'vitest';
import type { CurrentUser, UserRole } from '../api/types';
import { navItemsFor } from '../components/layout/navItems';
import { Dock } from '../components/ui/Dock';
import { AuthContext, type AuthContextValue } from './AuthContext';
import { RequireRole } from './RequireRole';

function asUser(role: UserRole): AuthContextValue {
  const user: CurrentUser = { id: 3, username: 'operator1', displayName: 'Demo Room Operator 1', role };
  return {
    user,
    expiresAt: new Date(Date.now() + 3600_000),
    isAuthenticated: true,
    login: vi.fn(),
    logout: vi.fn(),
    hasRole: (...roles) => roles.includes(role),
  };
}

function renderAs(role: UserRole) {
  render(
    <AuthContext.Provider value={asUser(role)}>
      <MemoryRouter>
        <Dock items={navItemsFor(role)} />
        <RequireRole roles={['Administrator']}>
          <button type="button">Fetch weather now</button>
        </RequireRole>
      </MemoryRouter>
    </AuthContext.Provider>,
  );
}

describe('role-based UI', () => {
  it('hides Admin and admin-only actions from a RoomOperator', () => {
    renderAs('RoomOperator');
    expect(screen.getByRole('link', { name: /overview/i })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /admin/i })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Fetch weather now' })).not.toBeInTheDocument();
  });

  it('hides them from a RegionalManager too', () => {
    renderAs('RegionalManager');
    expect(screen.queryByRole('link', { name: /admin/i })).not.toBeInTheDocument();
  });

  it('shows them to an Administrator', () => {
    renderAs('Administrator');
    expect(screen.getByRole('link', { name: /admin/i })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Fetch weather now' })).toBeInTheDocument();
  });

  it('marks the current page in the dock', () => {
    renderAs('RoomOperator');
    expect(screen.getByRole('link', { name: /overview/i })).toHaveAttribute('aria-current', 'page');
  });
});
