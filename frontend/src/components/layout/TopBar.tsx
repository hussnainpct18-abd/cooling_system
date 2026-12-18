import { useLocations } from '../../api/queries/locations';
import { Clock } from './Clock';
import { HealthDot } from './HealthDot';
import { UserMenu } from './UserMenu';

/** Page title (uppercase), local + UTC clock, API health and the user menu. */
export function TopBar({ title }: { title: string }) {
  const { data: locations } = useLocations();
  // Clock shows the zone of the monitored sites; falls back to the browser's zone before they load.
  const zone = locations?.[0]?.timeZone ?? Intl.DateTimeFormat().resolvedOptions().timeZone;

  return (
    <header className="pointer-events-none relative z-20 flex print:hidden items-center justify-between gap-3 px-3 pt-3 md:px-5 md:pt-4">
      <div className="pointer-events-auto flex min-w-0 items-baseline gap-3">
        <h1 className="label-caps truncate text-xl md:text-2xl">{title}</h1>
        <span className="hidden lg:inline">
          <Clock timeZone={zone} />
        </span>
      </div>
      <div className="pointer-events-auto flex items-center gap-2">
        <HealthDot />
        <UserMenu />
      </div>
    </header>
  );
}
