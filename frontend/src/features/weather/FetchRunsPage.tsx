import { useNavigate } from 'react-router';
import { useFetchRunPage } from '../../api/queries/fetchRuns';
import type { FetchRunSummary } from '../../api/types';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { EmptyState } from '../../components/ui/EmptyState';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Pagination } from '../../components/ui/Pagination';
import { formatDateTimeLocal, formatDuration, zoneAbbreviation } from '../../lib/time';
import { useUrlState } from '../../lib/useUrlState';
import { useLocations } from '../../api/queries/locations';
import { RunStatusBadge } from './runStatus';

const DEFAULTS = { page: '1', pageSize: '25' };

const fetchRunColumns = (zone: string): Column<FetchRunSummary>[] => [
  { key: 'id', header: 'Run', cell: (r) => <span className="num font-semibold">#{r.runId}</span> },
  {
    key: 'trigger',
    header: 'Trigger',
    cell: (r) => <Badge tone={r.triggerType === 'Simulated' ? 'accent' : 'neutral'}>{r.triggerType}</Badge>,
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
  { key: 'status', header: 'Status', cell: (r) => <RunStatusBadge status={r.status} /> },
  {
    key: 'cities',
    header: 'Cities ok / failed',
    cell: (r) => (
      <span className="num">
        {r.locationsSucceeded} /{' '}
        <span className={r.locationsFailed > 0 ? 'text-critical' : undefined}>{r.locationsFailed}</span>
      </span>
    ),
  },
  {
    key: 'readings',
    header: 'Readings stored',
    cell: (r) => <span className="num">{r.readingsStored}</span>,
  },
];

/** /weather/runs: fetch-run history (refreshes every 10 s while a run is Running). */
export function FetchRunsPage() {
  const [url, set] = useUrlState(DEFAULTS);
  const navigate = useNavigate();
  const locations = useLocations();
  const zone = locations.data?.[0]?.timeZone ?? 'UTC';
  const page = Math.max(1, Number(url.page) || 1);
  const pageSize = [25, 50, 100].includes(Number(url.pageSize)) ? Number(url.pageSize) : 25;
  const runs = useFetchRunPage(page, pageSize);

  return (
    <GlassPanel className="flex flex-col gap-3 p-3">
      <DataTable
        caption="Weather fetch runs"
        columns={fetchRunColumns(zone)}
        rows={runs.data?.items}
        getRowId={(r) => r.runId}
        loading={runs.isPending}
        error={runs.error}
        onRetry={() => void runs.refetch()}
        onOpen={(r) => navigate(`/weather/runs/${r.runId}`)}
        className="max-h-[70vh]"
        empty={<EmptyState title="No fetch runs yet">The worker records one every hour.</EmptyState>}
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
  );
}
