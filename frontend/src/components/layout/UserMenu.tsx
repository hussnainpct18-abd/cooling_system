import { ChevronDown, LogOut, Map, Sparkles } from 'lucide-react';
import { useAuth } from '../../auth/useAuth';
import { ROLE_LABELS } from '../../auth/roles';
import { setPreference, usePreferences } from '../../lib/preferences';
import { Menu } from '../ui/Menu';

/** Name + role, display toggles (saved in localStorage) and Sign out. */
export function UserMenu() {
  const { user, logout } = useAuth();
  const prefs = usePreferences();
  if (!user) return null;
  const initials = user.displayName
    .split(' ')
    .map((part) => part[0])
    .join('')
    .slice(0, 2)
    .toUpperCase();

  return (
    <Menu
      label="User menu"
      header={
        <div>
          <p className="font-semibold">{user.displayName}</p>
          <p className="text-sm text-muted">
            {ROLE_LABELS[user.role]} · {user.username}
          </p>
        </div>
      }
      items={[
        {
          key: 'motion',
          label: 'Reduce motion',
          icon: <Sparkles size={16} />,
          checked: prefs.reduceMotion,
          onSelect: () => setPreference('reduceMotion', !prefs.reduceMotion),
        },
        {
          key: '2d',
          label: '2D map instead of globe',
          icon: <Map size={16} />,
          checked: prefs.force2D,
          onSelect: () => setPreference('force2D', !prefs.force2D),
        },
        { key: 'logout', label: 'Sign out', icon: <LogOut size={16} />, onSelect: () => logout('manual') },
      ]}
      trigger={(props) => (
        <button
          type="button"
          {...props}
          className="glass flex min-h-11 items-center gap-2 rounded-full py-1 pl-1 pr-3"
        >
          {/* Accessible name "User menu for <name>": it contains the visible name (WCAG 2.5.3). */}
          <span
            aria-hidden="true"
            className="flex h-9 w-9 items-center justify-center rounded-full bg-selected text-sm font-bold text-on-selected"
          >
            {initials}
          </span>
          <span className="sr-only">User menu for</span>
          <span className="sr-only text-sm font-semibold md:not-sr-only">{user.displayName}</span>
          <ChevronDown size={16} aria-hidden="true" />
        </button>
      )}
    />
  );
}
