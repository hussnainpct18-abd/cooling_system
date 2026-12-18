import type { ReactNode } from 'react';
import { NavLink } from 'react-router';
import { cn } from '../../lib/cn';

export interface DockItem {
  to: string;
  label: string;
  icon: ReactNode;
  end?: boolean;
  /** Small count bubble (e.g. open Critical alerts); its meaning is spelled out for screen readers. */
  badge?: { count: number; label: string };
}

/**
 * Main navigation. Desktop: floating glass column on the left. Phone (<768px): bar along the bottom.
 * The active item is a white pill with dark text; NavLink sets aria-current="page" for screen readers.
 */
export function Dock({ items }: { items: DockItem[] }) {
  return (
    <nav
      aria-label="Main"
      className={cn(
        'glass z-20 flex rounded-panel p-1.5',
        'fixed inset-x-2 bottom-2 justify-around',
        'md:static md:inset-auto md:flex-col md:justify-start md:gap-1',
      )}
    >
      {items.map((item) => (
        <NavLink
          key={item.to}
          to={item.to}
          end={item.end}
          className={({ isActive }) =>
            cn(
              'flex min-h-11 min-w-11 flex-col items-center justify-center gap-0.5 rounded-[18px] px-2 py-1.5 text-xs font-semibold uppercase tracking-wide transition-colors duration-150',
              'md:w-[76px] md:py-2.5',
              isActive ? 'bg-selected text-on-selected' : 'text-muted hover:bg-white/10 hover:text-text',
            )
          }
        >
          <span aria-hidden="true" className="relative">
            {item.icon}
            {item.badge && item.badge.count > 0 && (
              <span className="num absolute -right-2.5 -top-1.5 min-w-[18px] rounded-full bg-critical px-1 text-center text-[10px] font-bold leading-[18px] text-white">
                {item.badge.count > 99 ? '99+' : item.badge.count}
              </span>
            )}
          </span>
          <span>{item.label}</span>
          {item.badge && item.badge.count > 0 && <span className="sr-only">({item.badge.label})</span>}
        </NavLink>
      ))}
    </nav>
  );
}
