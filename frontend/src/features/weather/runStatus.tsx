import type { EvaluationRunStatus, FetchRunStatus } from '../../api/types';
import { Badge, type BadgeTone } from '../../components/ui/Badge';

/** Status badges for fetch runs and evaluation runs (text + colour, never colour alone). */
const TONE: Record<FetchRunStatus | EvaluationRunStatus, BadgeTone> = {
  Running: 'neutral',
  Succeeded: 'ok',
  PartialFailure: 'warning',
  Failed: 'critical',
  Skipped: 'stale',
};

const LABEL: Record<FetchRunStatus | EvaluationRunStatus, string> = {
  Running: 'Running',
  Succeeded: 'Succeeded',
  PartialFailure: 'Partial failure',
  Failed: 'Failed',
  Skipped: 'Skipped',
};

export function RunStatusBadge({ status }: { status: FetchRunStatus | EvaluationRunStatus }) {
  return <Badge tone={TONE[status]}>{LABEL[status]}</Badge>;
}
