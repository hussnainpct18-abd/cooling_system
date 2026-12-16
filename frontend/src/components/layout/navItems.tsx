import { Bell, Globe2, Shield, ThermometerSnowflake, CloudSun } from 'lucide-react';
import type { UserRole } from '../../api/types';
import type { DockItem } from '../ui/Dock';

/**
 * The dock entries a role may see. Admin appears only for Administrators. This is convenience only:
 * the API refuses admin actions for other roles anyway (403).
 */
export function navItemsFor(role: UserRole | undefined): DockItem[] {
  const items: DockItem[] = [
    { to: '/', label: 'Overview', icon: <Globe2 size={20} />, end: true },
    { to: '/alerts', label: 'Alerts', icon: <Bell size={20} /> },
    { to: '/rooms', label: 'Rooms', icon: <ThermometerSnowflake size={20} /> },
    { to: '/weather', label: 'Weather', icon: <CloudSun size={20} /> },
  ];
  if (role === 'Administrator') items.push({ to: '/admin', label: 'Admin', icon: <Shield size={20} /> });
  return items;
}
