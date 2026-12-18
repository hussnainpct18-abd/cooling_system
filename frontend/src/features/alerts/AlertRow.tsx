import { Repeat } from 'lucide-react';
import type { AlertItem } from '../../api/types';
import { FamilyIcon } from '../../components/ui/AlertBadges';
import { Tooltip } from '../../components/ui/Tooltip';
import { formatWeekdayTime, zoneAbbreviation } from '../../lib/time';
import { alertHeadline } from './alertText';

/** The cells of one alert row (the DataTable draws the <tr>). */

export function ConditionCell({ alert }: { alert: AlertItem }) {
  return (
    <div className="flex min-w-[220px] gap-2">
      <span className="mt-0.5 text-muted">
        <FamilyIcon family={alert.family} />
      </span>
      <div className="min-w-0">
        <p className="font-semibold">{alertHeadline(alert)}</p>
        <p className="text-xs text-muted">{alert.summary}</p>
        {alert.isForecast && alert.expectedAtUtc && (
          <p className="num mt-0.5 text-xs text-warning">
            Expected {formatWeekdayTime(alert.expectedAtUtc, alert.timeZone)}{' '}
            {zoneAbbreviation(alert.timeZone)}
          </p>
        )}
      </div>
    </div>
  );
}

export function SeenCount({ count }: { count: number }) {
  return (
    <Tooltip
      content={`Seen ${count} ${count === 1 ? 'time' : 'times'}. Repeats are counted, not duplicated.`}
    >
      {(describedBy) => (
        <span
          tabIndex={0}
          aria-describedby={describedBy}
          className="num inline-flex items-center gap-1 rounded-full bg-white/10 px-2 py-0.5 text-xs font-semibold"
        >
          <Repeat size={12} aria-hidden="true" />×{count}
        </span>
      )}
    </Tooltip>
  );
}
