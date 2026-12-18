import { Play } from 'lucide-react';
import { Link, useSearchParams } from 'react-router';
import { toast } from 'sonner';
import { isApiError, toastApiError } from '../../api/errors';
import { useEvaluationRuns, useRunEvaluation } from '../../api/queries/evaluations';
import { useLocations } from '../../api/queries/locations';
import type { EvaluationRun } from '../../api/types';
import { RequireRole } from '../../auth/RequireRole';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { EmptyState } from '../../components/ui/EmptyState';
import { AccentButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Pagination } from '../../components/ui/Pagination';
import { formatDateTimeLocal, formatDuration, zoneAbbreviation } from '../../lib/time';
import { useUrlState } from '../../lib/useUrlState';
import { requestAlertPoll } from '../alerts/useAlertPolling';
import { RunStatusBadge } from './runStatus';

const DEFAULTS = { page: '1', pageSize: '25' };

const TRIGGER_LABEL = { AfterFetch: 'After fetch', Manual: 'Manual', Simulation: 'Simulation' } as const;

/** /weather/evaluations: rule-engine run history, and "Run evaluation now" for Administrators. */
export function EvaluationsPage() {
  const [url, set] = useUrlState(DEFAULTS);
  const [search] = useSearchParams();
  const highlight = search.get('highlight');
  const locations = useLocations();
  const zone = locations.data?.[0]?.timeZone ?? 'UTC';
  const page = Math.max(1, Number(url.page) || 1);
  const pageSize = [25, 50, 100].includes(Number(url.pageSize)) ? Number(url.pageSize) : 25;
  const runs = useEvaluationRuns(page, pageSize);
  const runNow = useRunEvaluation();

  function start() {
    runNow.mutate(undefined, {
      onSuccess: (result) => {
        const r = result.run;
        toast.success(`Evaluation #${r.id} finished`, {
          description: `${r.roomsEvaluated} rooms · raised ${r.alertsRaised}, escalated ${r.alertsEscalated}, repeated ${r.alertsRepeated}, resolved ${r.alertsResolved}`,
        });
        requestAlertPoll();
      },
      onError: (error) => {
        if (isApiError(error) && error.status === 409) {
          toast.warning('An evaluation is already running', { description: 'Try again in a few seconds.' });
        } else if (!(isApiError(error) && (error.status === 401 || error.status === 403))) {
          toastApiError(error, 'Could not run the evaluation.');
        }
      },
    });
  }

  const columns: Column<EvaluationRun>[] = [
    { key: 'id', header: 'Run', cell: (r) => <span className="num font-semibold">#{r.id}</span> },
    { key: 'trigger', header: 'Trigger', cell: (r) => <Badge>{TRIGGER_LABEL[r.triggerType]}</Badge> },
    {
      key: 'fetch',
      header: 'Fetch run',
      cell: (r) =>
        r.fetchRunId ? (
          <Link className="num text-accent hover:underline" to={`/weather/runs/${r.fetchRunId}`}>
            #{r.fetchRunId}
          </Link>
        ) : (
          '—'
        ),
    },
    {
      key: 'started',
      header: `Started (${zoneAbbreviation(zone)})`,
      cell: (r) => <span className="num whitespace-nowrap">{formatDateTimeLocal(r.startedAtUtc, zone)}</span>,
    },
    {
      key: 'duration',
      header: 'Duration',
      cell: (r) => <span className="num">{formatDuration(r.startedAtUtc, r.finishedAtUtc)}</span>,
    },
    { key: 'rooms', header: 'Rooms', cell: (r) => <span className="num">{r.roomsEvaluated}</span> },
    {
      key: 'counts',
      header: 'Raised / escalated / repeated / resolved',
      cell: (r) => (
        <span className="num">
          {r.alertsRaised} / {r.alertsEscalated} / {r.alertsRepeated} / {r.alertsResolved}
        </span>
      ),
    },
    { key: 'status', header: 'Status', cell: (r) => <RunStatusBadge status={r.status} /> },
    {
      key: 'errors',
      header: 'Errors',
      cell: (r) => <span className="text-sm text-critical">{r.errorSummary ?? ''}</span>,
    },
  ];

  return (
    <div className="flex flex-col gap-3">
      <RequireRole roles={['Administrator']}>
        <div>
          <AccentButton
            icon={<Play size={16} aria-hidden="true" />}
            loading={runNow.isPending}
            onClick={start}
          >
            Run evaluation now
          </AccentButton>
        </div>
      </RequireRole>
      <GlassPanel className="flex flex-col gap-3 p-3">
        <DataTable
          caption="Rule evaluation runs"
          columns={columns}
          rows={runs.data?.items}
          getRowId={(r) => r.id}
          loading={runs.isPending}
          error={runs.error}
          onRetry={() => void runs.refetch()}
          selectedId={highlight}
          className="max-h-[70vh]"
          empty={<EmptyState title="No evaluations yet">One runs after every weather fetch.</EmptyState>}
        />
        {runs.data && runs.data.totalCount > 0 && (
          <Pagination
            page={runs.data.page}
            pageSize={runs.data.pageSize}
            total={runs.data.totalCount}
            onPageChange={(p) => set({ page: String(p) })}
            onPageSizeChange={(s) => set({ pageSize: String(s), page: '1' })}
          />
        )}
      </GlassPanel>
    </div>
  );
}
