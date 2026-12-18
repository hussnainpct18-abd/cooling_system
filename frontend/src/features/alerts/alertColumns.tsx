import type { AlertItem } from '../../api/types';
import { SeverityBadge, StateBadge } from '../../components/ui/AlertBadges';
import type { Column } from '../../components/ui/DataTable';
import { formatDateTimeLocal, relative } from '../../lib/time';
import { ConditionCell, SeenCount } from './AlertRow';

/** The columns of the alerts table. Severity and Raised are the two sorts the API offers. */
export const alertColumns: Column<AlertItem>[] = [
  {
    key: 'severity',
    header: 'Severity',
    sortValue: 'SeverityDesc',
    cell: (a) => <SeverityBadge severity={a.severity} />,
  },
  { key: 'condition', header: 'Condition', cell: (a) => <ConditionCell alert={a} /> },
  {
    key: 'room',
    header: 'Room',
    cell: (a) => (
      <span className="whitespace-nowrap">
        <span className="num font-semibold">{a.roomCode}</span>{' '}
        <span className="text-muted">{a.roomName}</span>
      </span>
    ),
  },
  { key: 'city', header: 'City', cell: (a) => a.locationName },
  {
    key: 'raised',
    header: 'Raised',
    sortValue: 'RaisedDesc',
    cell: (a) => (
      <time dateTime={a.raisedAtUtc} className="num whitespace-nowrap">
        {formatDateTimeLocal(a.raisedAtUtc, a.timeZone)}
        <span className="block text-xs text-muted">{relative(a.raisedAtUtc)}</span>
      </time>
    ),
  },
  { key: 'seen', header: 'Seen', cell: (a) => <SeenCount count={a.occurrenceCount} /> },
  { key: 'state', header: 'State', cell: (a) => <StateBadge state={a.state} /> },
];
