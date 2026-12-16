import { useEffect, useState } from 'react';
import { formatBoth } from '../../lib/time';

/** "14:17 PKT · 09:17 UTC", updated every 15 s. The zone is the one the monitored sites use. */
export function Clock({ timeZone }: { timeZone: string }) {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const timer = window.setInterval(() => setNow(new Date()), 15_000);
    return () => window.clearInterval(timer);
  }, []);
  return (
    <time dateTime={now.toISOString()} className="num text-sm text-muted">
      {formatBoth(now, timeZone)}
    </time>
  );
}
