import { ArrowUpCircle, CircleCheck, Eye, Siren } from 'lucide-react';
import type { AlertDetail } from '../../api/types';
import { Timeline, type TimelineItem } from '../../components/ui/Timeline';
import { formatBoth } from '../../lib/time';
import { eventTitle, RESOLUTION_LABELS } from './alertText';

/** The alert's history from GET /api/alerts/{id} events (oldest first, as the API sends them). */
export function AlertTimeline({ detail }: { detail: AlertDetail }) {
  const zone = detail.alert.timeZone;
  const items: TimelineItem[] = detail.events.map((e) => {
    let title = eventTitle(e);
    if (e.type === 'Resolved' && detail.alert.resolutionReason) {
      title += ` · ${RESOLUTION_LABELS[detail.alert.resolutionReason]}`;
    }
    return {
      id: e.id,
      title,
      time: formatBoth(e.atUtc, zone),
      actor: e.actorName ?? 'System', // the API sends no name when the rule engine did it
      note: e.note,
      pending: e.id < 0,
      tone:
        e.type === 'Resolved'
          ? 'ok'
          : e.type === 'Escalated' || e.toSeverity === 'Critical'
            ? 'critical'
            : e.type === 'Raised'
              ? 'warning'
              : 'neutral',
      icon:
        e.type === 'Raised' ? (
          <Siren size={16} />
        ) : e.type === 'Escalated' ? (
          <ArrowUpCircle size={16} />
        ) : e.type === 'Acknowledged' ? (
          <Eye size={16} />
        ) : (
          <CircleCheck size={16} />
        ),
    };
  });
  return <Timeline items={items} label="Alert timeline" />;
}
