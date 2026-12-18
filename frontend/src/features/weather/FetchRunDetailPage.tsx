import { ArrowLeft } from 'lucide-react';
import { Link, useParams } from 'react-router';
import { useEvaluationRuns } from '../../api/queries/evaluations';
import { useFetchRun } from '../../api/queries/fetchRuns';
import { useLocations } from '../../api/queries/locations';
import type { FetchAttempt } from '../../api/types';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { ErrorState } from '../../components/ui/ErrorState';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { KeyValueGrid } from '../../components/ui/KeyValueGrid';
import { Skeleton } from '../../components/ui/Skeleton';
import { formatBoth, formatDuration } from '../../lib/time';
import { NotFoundPage } from '../placeholders/NotFoundPage';
import { RunStatusBadge } from './runStatus';

/** /weather/runs/:id: one run, one row per city, and the evaluation run it started (if any). */
export function FetchRunDetailPage() {
  const { id } = useParams();
  const runId = Number(id);
  const valid = Number.isInteger(runId) && runId > 0;
  const run = useFetchRun(valid ? runId : 0);
  const evaluation = useEvaluationRuns(1, 5, valid ? runId : undefined);
  const locations = useLocations();
  if (!valid) return <NotFoundPage />;

  const zone = locations.data?.[0]?.timeZone ?? 'UTC';
  const name = (locationId: number) =>
    locations.data?.find((l) => l.id === locationId)?.name ?? `#${locationId}`;
  const linkedEval = evaluation.data?.items[0];

  const columns: Column<FetchAttempt>[] = [
    { key: 'city', header: 'City', cell: (a) => name(a.locationId) },
    {
      key: 'ok',
      header: 'Result',
      cell: (a) => (a.succeeded ? <Badge tone="ok">Success</Badge> : <Badge tone="critical">Failed</Badge>),
    },
    { key: 'http', header: 'HTTP status', cell: (a) => <span className="num">{a.httpStatus ?? '—'}</span> },
    { key: 'ms', header: 'Duration', cell: (a) => <span className="num">{a.durationMs} ms</span> },
    { key: 'readings', header: 'Readings', cell: (a) => <span className="num">{a.readingsStored}</span> },
    {
      key: 'error',
      header: 'Error',
      cell: (a) => <span className="text-sm text-critical">{a.errorMessage ?? ''}</span>,
    },
  ];

  return (
    <div className="flex flex-col gap-3">
      <Link
        to="/weather/runs"
        className="inline-flex min-h-11 items-center gap-2 self-start text-sm text-muted hover:text-text"
      >
        <ArrowLeft size={16} aria-hidden="true" /> All fetch runs
      </Link>
      <GlassPanel strong className="p-5">
        {run.isPending ? (
          <Skeleton className="h-32" />
        ) : run.isError ? (
          <ErrorState error={run.error} onRetry={() => void run.refetch()} />
        ) : (
          <>
            <div className="mb-3 flex flex-wrap items-center gap-2">
              <h2 className="label-caps text-lg">Fetch run #{run.data.run.runId}</h2>
              <RunStatusBadge status={run.data.run.status} />
              <Badge>{run.data.run.triggerType}</Badge>
            </div>
            <KeyValueGrid
              items={[
                { label: 'Started', value: formatBoth(run.data.run.startedAtUtc, zone) },
                {
                  label: 'Finished',
                  value: run.data.run.finishedAtUtc
                    ? formatBoth(run.data.run.finishedAtUtc, zone)
                    : 'still running',
                },
                {
                  label: 'Duration',
                  value: formatDuration(run.data.run.startedAtUtc, run.data.run.finishedAtUtc),
                },
                {
                  label: 'Cities',
                  value: `${run.data.run.locationsSucceeded} ok, ${run.data.run.locationsFailed} failed of ${run.data.run.locationsTotal}`,
                },
                { label: 'Readings stored', value: run.data.run.readingsStored },
                ...(run.data.run.errorSummary ? [{ label: 'Errors', value: run.data.run.errorSummary }] : []),
                {
                  label: 'Evaluation',
                  value: linkedEval ? (
                    <Link
                      className="text-accent hover:underline"
                      to={`/weather/evaluations?highlight=${linkedEval.id}`}
                    >
                      #{linkedEval.id}: raised {linkedEval.alertsRaised}, escalated{' '}
                      {linkedEval.alertsEscalated}, repeated {linkedEval.alertsRepeated}, resolved{' '}
                      {linkedEval.alertsResolved}
                    </Link>
                  ) : evaluation.isPending ? (
                    '…'
                  ) : (
                    'none recorded for this run'
                  ),
                },
              ]}
            />
          </>
        )}
      </GlassPanel>
      {run.data && (
        <GlassPanel className="p-3">
          <h3 className="label-caps mb-2 px-2 text-sm text-muted">Per-city attempts</h3>
          <DataTable
            caption={`Attempts of fetch run ${runId}`}
            columns={columns}
            rows={run.data.attempts}
            getRowId={(a) => a.id}
          />
        </GlassPanel>
      )}
    </div>
  );
}
