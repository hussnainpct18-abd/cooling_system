import { createContext } from 'react';
import type { CurrentUser, UserRole } from '../api/types';

export interface AuthContextValue {
  user: CurrentUser | null;
  expiresAt: Date | null;
  isAuthenticated: boolean;
  login: (username: string, password: string) => Promise<CurrentUser>;
  logout: (reason?: 'manual' | 'expired') => void;
  hasRole: (...roles: UserRole[]) => boolean;
}

export const AuthContext = createContext<AuthContextValue | null>(null);
