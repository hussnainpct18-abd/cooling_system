import type { ReactNode } from 'react';
import type { UserRole } from '../api/types';
import { useAuth } from './useAuth';

/**
 * Renders children only for the given roles; otherwise `fallback` (nothing by default).
 * This only hides UI. The API checks the role again on every request ([Authorize(Roles = ...)]).
 */
export function RequireRole({
  roles,
  children,
  fallback = null,
}: {
  roles: UserRole[];
  children: ReactNode;
  fallback?: ReactNode;
}) {
  const { hasRole } = useAuth();
  return <>{hasRole(...roles) ? children : fallback}</>;
}
