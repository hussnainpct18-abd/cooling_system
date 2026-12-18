import { CloudDownload } from 'lucide-react';
import { useState } from 'react';
import { toast } from 'sonner';
import { isApiError, toastApiError } from '../../api/errors';
import { useFetchRuns, useTriggerFetchRun } from '../../api/queries/weather';
import type { FetchRunStatus } from '../../api/types';
import { RequireRole } from '../../auth/RequireRole';
import { Badge, type BadgeTone } from '../../components/ui/Badge';
import { ConfirmDialog } from '../../components/ui/Dialog';
import { GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Skeleton } from '../../components/ui/Skeleton';
import { relative } from '../../lib/time';

// Kept here (not in features/weather/runStatus) so the Overview does not pull in the weather chunk.
const STATUS_TONE: Record<FetchRunStatus, BadgeTone> = {
  Running: 'neutral',
  Succeeded: 'ok',
  PartialFailure: 'warning',
  Failed: 'critical',
  Skipped: 'stale',
};

const STATUS_LABEL: Record<FetchRunStatus, string> = {
  Running: 'Running',
  Succeeded: 'Succeeded',
  PartialFailure: 'Partial failure',
  Failed: 'Failed',
  Skipped: 'Skipped',
};

/** Last weather fetch run (GET /api/weather/fetch-runs?pageSize=1) and, for Administrators, "Fetch weather now". */
export function FetchRunStrip() {
  const runs = useFetchRuns(1);
  const trigger = useTriggerFetchRun();
  const [confirming, setConfirming] = useState(false);
  const last = runs.data?.items[0];

  function runNow() {
    trigger.mutate(undefined, {
      onSuccess: (run) => {
        setConfirming(false);
        toast.success(`Weather fetched: ${run.locationsSucceeded} of ${run.locationsTotal} locations`, {
          description: `${run.readingsStored} readings stored · run #${run.runId}`,
        });
      },
      onError: (error) => {
        setConfirming(false);
        if (isApiError(error) && error.status === 409) {
          toast.warning('A run is already in progress', {
            description: 'The worker or another admin is fetching now. Try again in a minute.',
          });
        } else if (!(isApiError(error) && (error.status === 403 || error.status === 401))) {
          toastApiError(error, 'Could not start a fetch run.'); // 401/403 are already reported by the API client
        }
      },
    });
  }

  return (
    <GlassPanel className="flex flex-wrap items-center gap-x-3 gap-y-2 px-4 py-2.5">
      <span className="label-caps text-xs text-muted">Last fetch</span>
      {runs.isPending ? (
        <Skeleton className="h-5 w-40" />
      ) : runs.isError ? (
        <span className="text-sm text-muted">Unavailable</span>
      ) : !last ? (
        <span className="text-sm text-muted">No runs yet</span>
      ) : (
        <>
          <Badge tone={STATUS_TONE[last.status]}>{STATUS_LABEL[last.status]}</Badge>
          <span className="num text-sm" title={new Date(last.startedAtUtc).toISOString()}>
            {relative(last.startedAtUtc)} · {last.locationsSucceeded}/{last.locationsTotal} cities ·{' '}
            {last.triggerType.toLowerCase()}
          </span>
        </>
      )}
      <RequireRole roles={['Administrator']}>
        <GlassButton
          icon={<CloudDownload size={16} aria-hidden="true" />}
          onClick={() => setConfirming(true)}
          loading={trigger.isPending}
        >
          Fetch weather now
        </GlassButton>
        <ConfirmDialog
          open={confirming}
          title="Fetch weather now?"
          confirmLabel="Fetch now"
          busy={trigger.isPending}
          onCancel={() => setConfirming(false)}
          onConfirm={runNow}
        >
          This calls the weather provider for every active location right away (the worker also does this on
          its own schedule). It takes a few seconds.
        </ConfirmDialog>
      </RequireRole>
    </GlassPanel>
  );
}
