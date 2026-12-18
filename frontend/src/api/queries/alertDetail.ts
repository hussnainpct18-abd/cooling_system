import { useMutation, useQuery, useQueryClient, type QueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { useAuth } from '../../auth/useAuth';
import { apiFetch } from '../client';
import { isApiError, toastApiError } from '../errors';
import { queryKeys } from '../queryKeys';
import type { AlertDetail, AlertEvent, AlertListResponse, AlertState } from '../types';

/** GET /api/alerts/{id}: the full audit view (snapshot, readings, timeline). */
export function useAlertDetail(id: number | null) {
  return useQuery({
    queryKey: queryKeys.alertDetail(id ?? 0),
    queryFn: ({ signal }) => apiFetch<AlertDetail>(`/api/alerts/${id}`, { signal }),
    enabled: id !== null && id > 0,
  });
}

export const CONFLICT_MESSAGE = 'This alert changed while you were looking. We loaded the latest version.';

type Action = 'acknowledge' | 'resolve';

interface ActionInput {
  note: string;
}

interface Snapshot {
  detail: AlertDetail | undefined;
  lists: Array<[readonly unknown[], AlertListResponse | undefined]>;
}

/** Puts the new state + a provisional timeline entry into the caches straight away (optimistic UI). */
function applyOptimistic(
  queryClient: QueryClient,
  id: number,
  action: Action,
  note: string,
  actorName: string,
): void {
  const newState: AlertState = action === 'acknowledge' ? 'Acknowledged' : 'Resolved';
  const now = new Date().toISOString();
  const pendingEvent: AlertEvent = {
    id: -Date.now(), // negative = not saved yet (the server's answer replaces it)
    type: action === 'acknowledge' ? 'Acknowledged' : 'Resolved',
    atUtc: now,
    userId: null,
    actorName,
    note: note || null,
  };

  queryClient.setQueryData<AlertDetail>(queryKeys.alertDetail(id), (old) =>
    old
      ? {
          ...old,
          alert: {
            ...old.alert,
            state: newState,
            ...(action === 'resolve' ? { resolvedAtUtc: now, resolutionReason: 'Manual' as const } : {}),
          },
          events: [...old.events, pendingEvent],
          resolvedByName: action === 'resolve' ? actorName : old.resolvedByName,
        }
      : old,
  );
  queryClient.setQueriesData<AlertListResponse>({ queryKey: queryKeys.alertLists }, (old) =>
    old ? { ...old, items: old.items.map((a) => (a.id === id ? { ...a, state: newState } : a)) } : old,
  );
}

/**
 * POST /api/alerts/{id}/acknowledge or /resolve with an OPTIMISTIC update:
 * 1. onMutate: remember the caches, then show the new badge + timeline entry at once;
 * 2. onError: put the remembered caches back (rollback). On 409 also reload the alert and explain why;
 * 3. onSuccess: use the server's answer (the real event ids, version, actor);
 * 4. onSettled: refresh lists, summary (dock badge, KPI chips) so every screen agrees.
 * A 400 is left to the dialog (it shows the field errors); 401/403 are reported by the API client.
 */
function useAlertAction(id: number, action: Action) {
  const queryClient = useQueryClient();
  const { user } = useAuth();

  return useMutation({
    mutationFn: ({ note }: ActionInput) => {
      const version = queryClient.getQueryData<AlertDetail>(queryKeys.alertDetail(id))?.alert.version;
      return apiFetch<AlertDetail>(`/api/alerts/${id}/${action}`, {
        method: 'POST',
        body: { note: note.trim() || null, expectedVersion: version ?? null },
      });
    },
    onMutate: async ({ note }): Promise<Snapshot> => {
      // Stop any refetch in flight, or its (old) answer could overwrite the optimistic state.
      await queryClient.cancelQueries({ queryKey: queryKeys.alertsAll });
      const snapshot: Snapshot = {
        detail: queryClient.getQueryData<AlertDetail>(queryKeys.alertDetail(id)),
        lists: queryClient.getQueriesData<AlertListResponse>({ queryKey: queryKeys.alertLists }),
      };
      applyOptimistic(queryClient, id, action, note.trim(), user?.displayName ?? 'You');
      return snapshot;
    },
    onError: (error, _input, snapshot) => {
      if (snapshot) {
        queryClient.setQueryData(queryKeys.alertDetail(id), snapshot.detail);
        snapshot.lists.forEach(([key, data]) => queryClient.setQueryData(key, data));
      }
      if (isApiError(error) && error.status === 409) {
        void queryClient.invalidateQueries({ queryKey: queryKeys.alertDetail(id) });
        toast.warning(CONFLICT_MESSAGE, {
          description: error.correlationId ? `Reference: ${error.correlationId}` : undefined,
        });
      } else if (!(isApiError(error) && [400, 401, 403].includes(error.status))) {
        toastApiError(error, `Could not ${action} the alert.`);
      }
    },
    onSuccess: (detail) => {
      queryClient.setQueryData(queryKeys.alertDetail(id), detail);
      toast.success(action === 'acknowledge' ? 'Alert acknowledged' : 'Alert resolved');
    },
    onSettled: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.alertLists });
      void queryClient.invalidateQueries({ queryKey: queryKeys.alertSummary });
    },
  });
}

export const useAcknowledgeAlert = (id: number) => useAlertAction(id, 'acknowledge');
export const useResolveAlert = (id: number) => useAlertAction(id, 'resolve');
