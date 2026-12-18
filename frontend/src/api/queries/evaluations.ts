import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type { EvaluationResult, EvaluationRunPage } from '../types';

/** GET /api/alerts/evaluations: rule-engine runs, newest first. With fetchRunId: the run a fetch started. */
export function useEvaluationRuns(page: number, pageSize: number, fetchRunId?: number) {
  return useQuery({
    queryKey: queryKeys.evaluations(page, pageSize, fetchRunId),
    queryFn: ({ signal }) => {
      const extra = fetchRunId ? `&fetchRunId=${fetchRunId}` : '';
      return apiFetch<EvaluationRunPage>(
        `/api/alerts/evaluations?page=${page}&pageSize=${pageSize}${extra}`,
        { signal },
      );
    },
    placeholderData: keepPreviousData,
  });
}

/**
 * POST /api/alerts/evaluations (Administrator only). Runs during the request and answers 202 with the run,
 * or 409 when another evaluation holds the lock. Afterwards alerts and runs are re-read.
 */
export function useRunEvaluation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => apiFetch<EvaluationResult>('/api/alerts/evaluations', { method: 'POST' }),
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.alertsAll });
    },
  });
}
