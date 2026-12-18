import type { AlertEvent, AlertItem, ResolutionReason } from '../../api/types';
import { FAMILY_LABELS } from '../../components/ui/alertLabels';

/** Short human titles. Built from the family and the rule code the API sent (nothing invented). */
export function alertHeadline(alert: Pick<AlertItem, 'family' | 'ruleCode'>): string {
  const near = alert.ruleCode.includes('NEAR');
  const forecast = alert.ruleCode.includes('FORECAST');
  switch (alert.family) {
    case 'Heat':
      return near ? 'Heat near limit' : forecast ? 'Heat forecast above limit' : 'Heat above limit';
    case 'Cold':
      return forecast ? 'Cold forecast below limit' : 'Cold below limit';
    case 'Humidity':
      return forecast ? 'Humidity forecast above limit' : 'Humidity above limit';
    case 'StaleData':
      return 'Weather data stale';
    default:
      return FAMILY_LABELS[alert.family];
  }
}

/** "Heat above limit · KHI-02 Frozen" */
export function alertTitle(alert: AlertItem): string {
  return `${alertHeadline(alert)} · ${alert.roomCode} ${alert.roomName}`;
}

export const RESOLUTION_LABELS: Record<ResolutionReason, string> = {
  Manual: 'Resolved by a person',
  ConditionCleared: 'Condition cleared',
  ForecastDidNotOccur: 'Forecast did not come true',
  RoomNotOperational: 'Room taken out of service',
};

export function eventTitle(event: AlertEvent): string {
  switch (event.type) {
    case 'Raised':
      return `Raised as ${event.toSeverity ?? 'alert'}`;
    case 'Escalated':
      return `Escalated ${event.fromSeverity ?? '?'} → ${event.toSeverity ?? '?'}`;
    case 'Acknowledged':
      return 'Acknowledged';
    case 'Resolved':
      return 'Resolved';
  }
}
