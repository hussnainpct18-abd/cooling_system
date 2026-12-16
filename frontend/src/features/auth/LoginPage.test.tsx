import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../api/errors';
import { AuthContext, type AuthContextValue } from '../../auth/AuthContext';
import { LoginPage } from './LoginPage';

function renderLogin(login: AuthContextValue['login']) {
  const value: AuthContextValue = {
    user: null,
    expiresAt: null,
    isAuthenticated: false,
    login,
    logout: vi.fn(),
    hasRole: () => false,
  };
  render(
    <AuthContext.Provider value={value}>
      <MemoryRouter initialEntries={['/login?returnTo=%2Frooms']}>
        <Routes>
          <Route path="/login" element={<LoginPage showDemoAccounts={false} showBackdrop={false} />} />
          <Route path="/rooms" element={<p>Rooms page</p>} />
        </Routes>
      </MemoryRouter>
    </AuthContext.Provider>,
  );
}

describe('LoginPage', () => {
  it('shows validation messages and does not call the API for empty fields', async () => {
    const login = vi.fn();
    renderLogin(login);

    await userEvent.click(screen.getByRole('button', { name: /sign in/i }));

    expect(await screen.findByText('Enter your username.')).toBeInTheDocument();
    expect(screen.getByText('Enter your password.')).toBeInTheDocument();
    expect(screen.getByLabelText('Username')).toHaveAttribute('aria-invalid', 'true');
    expect(login).not.toHaveBeenCalled();
  });

  it("shows the server's message and reference when login fails", async () => {
    const login = vi.fn().mockRejectedValue(
      new ApiError({
        kind: 'http',
        status: 401,
        title: 'Unauthorized',
        detail: 'Invalid username or password.',
        correlationId: 'corr-1',
      }),
    );
    renderLogin(login);

    await userEvent.type(screen.getByLabelText('Username'), 'operator1');
    await userEvent.type(screen.getByLabelText('Password'), 'wrong-password');
    await userEvent.click(screen.getByRole('button', { name: /sign in/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Invalid username or password.');
    expect(screen.getByText('Reference: corr-1')).toBeInTheDocument();
    expect(login).toHaveBeenCalledWith('operator1', 'wrong-password');
  });

  it('disables the button while submitting, then goes to returnTo', async () => {
    let resolve!: () => void;
    const login = vi.fn(() => new Promise<never>((r) => (resolve = r as () => void)));
    renderLogin(login as unknown as AuthContextValue['login']);

    await userEvent.type(screen.getByLabelText('Username'), 'admin');
    await userEvent.type(screen.getByLabelText('Password'), 'secret-password');
    await userEvent.click(screen.getByRole('button', { name: /sign in/i }));

    const button = await screen.findByRole('button', { name: /signing in/i });
    expect(button).toBeDisabled();

    resolve();
    expect(await screen.findByText('Rooms page')).toBeInTheDocument();
  });

  it('toggles password visibility', async () => {
    renderLogin(vi.fn());
    const password = screen.getByLabelText('Password');
    expect(password).toHaveAttribute('type', 'password');
    await userEvent.click(screen.getByRole('button', { name: 'Show password' }));
    expect(password).toHaveAttribute('type', 'text');
    await waitFor(() => expect(screen.getByRole('button', { name: 'Hide password' })).toBeInTheDocument());
  });
});
