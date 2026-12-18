import { CheckCheck, Link2, Printer, ShieldCheck } from 'lucide-react';
import { useState } from 'react';
import { toast } from 'sonner';
import { useAlertDetail } from '../../api/queries/alertDetail';
import type { AlertDetail } from '../../api/types';
import { RequireRole } from '../../auth/RequireRole';
import { FamilyIcon, SeverityBadge, StateBadge } from '../../components/ui/AlertBadges';
import { ErrorState } from '../../components/ui/ErrorState';
import { AccentButton, GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { KeyValueGrid } from '../../components/ui/KeyValueGrid';
import { Skeleton } from '../../components/ui/Skeleton';
import { formatBoth, formatDateTimeLocal, relative, zoneAbbreviation } from '../../lib/time';
import { AcknowledgeDialog } from './AcknowledgeDialog';
import { AlertTimeline } from './AlertTimeline';
import { alertTitle, RESOLUTION_LABELS } from './alertText';
import { ReadingCard } from './ReadingCard';
import { ResolveDialog } from './ResolveDialog';
import { WhyItFired } from './WhyItFired';

/**
 * The full audit view of one alert (GET /api/alerts/{id}). Used in three places: the right half of the
 * Alerts page, the phone sheet, and the full page /alerts/:id. It is also what "Print / Save as PDF" prints.
 */
export function AlertDetailPanel({ alertId }: { alertId: number }) {
  const query = useAlertDetail(alertId);

  if (query.isPending) {
    return (
      <div className="flex flex-col gap-3" aria-busy="true">
        <Skeleton className="h-20" />
        <Skeleton className="h-64" />
        <Skeleton className="h-40" />
      </div>
    );
  }
  if (query.isError) {
    return <ErrorState error={query.error} onRetry={() => void query.refetch()} />;
  }
  return <AlertDetailBody detail={query.data} />;
}

export function AlertDetailBody({ detail }: { detail: AlertDetail }) {
  const a = detail.alert;
  const zone = a.timeZone;
  const [dialog, setDialog] = useState<'ack' | 'resolve' | null>(null);
  const resolved = a.state === 'Resolved';

  async function copyLink() {
    const url = `${window.location.origin}/alerts/${a.id}`;
    try {
      await navigator.clipboard.writeText(url);
      toast.success('Link copied', { description: url });
    } catch {
      toast.message('Copy this link', { description: url });
    }
  }

  return (
    <article className="print-area flex flex-col gap-4" aria-labelledby={`alert-${a.id}-title`}>
      <header className="flex flex-col gap-2">
        <div className="flex flex-wrap items-center gap-2">
          <SeverityBadge severity={a.severity} />
          <StateBadge state={a.state} />
          <span className="num text-xs text-muted">Alert #{a.id}</span>
        </div>
        <h2 id={`alert-${a.id}-title`} className="flex items-start gap-2 text-xl font-semibold">
          <span className="mt-1 text-muted">
            <FamilyIcon family={a.family} size={20} />
          </span>
          {alertTitle(a)}
        </h2>
        <p className="num text-sm text-muted">
          {a.locationName} · Raised {formatDateTimeLocal(a.raisedAtUtc, zone)} {zoneAbbreviation(zone)} (
          {formatDateTimeLocal(a.raisedAtUtc, 'UTC')} UTC) · {relative(a.raisedAtUtc)}
        </p>
        {a.isForecast && a.expectedAtUtc && (
          <p className="num text-sm text-warning">
            Forecast alert · expected at {formatBoth(a.expectedAtUtc, zone)}
          </p>
        )}
        {resolved && a.resolutionReason === 'ForecastDidNotOccur' && (
          <p className="text-sm font-semibold text-ok">The forecast did not come true.</p>
        )}
      </header>

      <div className="flex flex-wrap gap-2 print:hidden">
        {!resolved && (
          <AccentButton icon={<CheckCheck size={16} aria-hidden="true" />} onClick={() => setDialog('ack')}>
            Acknowledge
          </AccentButton>
        )}
        {!resolved && (
          <RequireRole roles={['RegionalManager', 'Administrator']}>
            <GlassButton
              icon={<ShieldCheck size={16} aria-hidden="true" />}
              onClick={() => setDialog('resolve')}
            >
              Resolve
            </GlassButton>
          </RequireRole>
        )}
        <GlassButton icon={<Link2 size={16} aria-hidden="true" />} onClick={() => void copyLink()}>
          Copy link
        </GlassButton>
        <GlassButton icon={<Printer size={16} aria-hidden="true" />} onClick={() => window.print()}>
          Print / Save as PDF
        </GlassButton>
      </div>

      <WhyItFired snapshot={detail.snapshot} timeZone={zone} />

      <GlassPanel className="p-5">
        <h3 className="label-caps mb-3 text-sm text-muted">Status</h3>
        <KeyValueGrid
          items={[
            {
              label: 'Seen',
              value: `${a.occurrenceCount} ${a.occurrenceCount === 1 ? 'time' : 'times'} (repeats are counted, not duplicated)`,
            },
            {
              label: 'Last seen',
              value: `${formatBoth(a.lastSeenAtUtc, zone)} · ${relative(a.lastSeenAtUtc)}`,
            },
            ...(!resolved
              ? [
                  {
                    label: 'Clear checks',
                    value: `${a.consecutiveClearChecks} of ${detail.clearChecksToResolve} clear checks, auto-resolves after ${detail.clearChecksToResolve}`,
                  },
                ]
              : []),
            ...(resolved && a.resolvedAtUtc
              ? [
                  { label: 'Resolved', value: formatBoth(a.resolvedAtUtc, zone) },
                  { label: 'Resolved by', value: detail.resolvedByName ?? 'System' },
                  ...(a.resolutionReason
                    ? [{ label: 'Reason', value: RESOLUTION_LABELS[a.resolutionReason] }]
                    : []),
                ]
              : []),
            { label: 'Raised by evaluation', value: `#${detail.raisedByEvaluationRunId}` },
          ]}
        />
      </GlassPanel>

      <div className="grid gap-3 md:grid-cols-2">
        <ReadingCard title="First reading" reading={detail.firstReading} timeZone={zone} />
        <ReadingCard title="Latest reading" reading={detail.latestReading} timeZone={zone} />
      </div>

      <GlassPanel className="p-5">
        <h3 className="label-caps mb-4 text-sm text-muted">Timeline</h3>
        <AlertTimeline detail={detail} />
      </GlassPanel>

      <AcknowledgeDialog alertId={a.id} open={dialog === 'ack'} onClose={() => setDialog(null)} />
      <ResolveDialog alertId={a.id} open={dialog === 'resolve'} onClose={() => setDialog(null)} />
    </article>
  );
}
