import { Outlet } from 'react-router';
import { AuthProvider } from './auth/AuthProvider';

/** Root route: AuthProvider lives inside the router so it can redirect to /login when a session ends. */
export function Root() {
  return (
    <AuthProvider>
      <Outlet />
    </AuthProvider>
  );
}
