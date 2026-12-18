import { Bell, CloudSun, Database, Globe2, Shield, ThermometerSnowflake } from 'lucide-react';
import type { UserRole } from '../../api/types';
import type { DockItem } from '../ui/Dock';

/**
 * The dock entries a role may see. Admin appears only for Administrators. This is convenience only:
 * the API refuses admin actions for other roles anyway (403). The Alerts badge = open Critical alerts.
 */
export function navItemsFor(role: UserRole | undefined, criticalOpen = 0): DockItem[] {
  const items: DockItem[] = [
    { to: '/', label: 'Overview', icon: <Globe2 size={20} />, end: true },
    {
      to: '/alerts',
      label: 'Alerts',
      icon: <Bell size={20} />,
      badge: { count: criticalOpen, label: `${criticalOpen} open critical` },
    },
    { to: '/rooms', label: 'Rooms', icon: <ThermometerSnowflake size={20} /> },
    { to: '/weather', label: 'Weather', icon: <CloudSun size={20} /> },
    { to: '/master-data', label: 'Master data', icon: <Database size={20} /> },
  ];
  if (role === 'Administrator') items.push({ to: '/admin', label: 'Admin', icon: <Shield size={20} /> });
  return items;
}
