import {
  CircleCheck,
  CircleDot,
  CloudOff,
  Droplets,
  Eye,
  OctagonAlert,
  Snowflake,
  Thermometer,
  TriangleAlert,
} from 'lucide-react';
import type { AlertSeverity, AlertState, ConditionFamily } from '../../api/types';
import { Badge } from './Badge';

/** Badges always show text + icon: colour is never the only signal (WCAG 1.4.1). */

export function FamilyIcon({ family, size = 16 }: { family: ConditionFamily; size?: number }) {
  const props = { size, 'aria-hidden': true } as const;
  switch (family) {
    case 'Heat':
      return <Thermometer {...props} />;
    case 'Cold':
      return <Snowflake {...props} />;
    case 'Humidity':
      return <Droplets {...props} />;
    case 'StaleData':
      return <CloudOff {...props} />;
    default:
      return <TriangleAlert {...props} />;
  }
}

export function SeverityBadge({ severity }: { severity: AlertSeverity }) {
  return severity === 'Critical' ? (
    <Badge tone="critical" icon={<OctagonAlert size={12} aria-hidden="true" />}>
      Critical
    </Badge>
  ) : (
    <Badge tone="warning" icon={<TriangleAlert size={12} aria-hidden="true" />}>
      Warning
    </Badge>
  );
}

export function StateBadge({ state }: { state: AlertState }) {
  if (state === 'Open')
    return (
      <Badge tone="accent" icon={<CircleDot size={12} aria-hidden="true" />}>
        Open
      </Badge>
    );
  if (state === 'Acknowledged')
    return (
      <Badge tone="neutral" icon={<Eye size={12} aria-hidden="true" />}>
        Acknowledged
      </Badge>
    );
  return (
    <Badge tone="ok" icon={<CircleCheck size={12} aria-hidden="true" />}>
      Resolved
    </Badge>
  );
}
