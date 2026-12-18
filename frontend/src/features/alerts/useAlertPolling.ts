import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useRef, useSyncExternalStore } from 'react';
import { useNavigate } from 'react-router';
import { toast } from 'sonner';
import { fetchAlerts, type AlertListParams } from '../../api/queries/alerts';
import { queryKeys } from '../../api/queryKeys';
import type { AlertItem, AlertListResponse, AlertSummary } from '../../api/types';
import { alertHeadline } from './alertText';
import { mergeAlerts } from './mergeAlerts';

export const POLL_INTERVAL_MS = 60_000;

// ---- a tiny shared store: last poll time + ids to highlight (read by the Alerts page) ----
interface PollState {
  lastPolledAt: number | null;
  highlighted: ReadonlySet<number>;
}
let state: PollState = { lastPolledAt: null, highlighted: new Set() };
const listeners = new Set<() => void>();
function setState(next: Partial<PollState>) {
  state = { ...state, ...next };
  listeners.forEach((l) => l());
}
export function usePollState(): PollState {
  return useSyncExternalStore(
    (l) => {
      listeners.add(l);
      return () => listeners.delete(l);
    },
    () => state,
  );
}

// Other screens (the simulator, the Refresh button) can ask for a poll right now.
const pollRequests = new EventTarget();
export function requestAlertPoll(): void {
  pollRequests.dispatchEvent(new Event('poll'));
}

/**
 * Alert delivery on the client (mounted once, in the AppShell, while signed in):
 * every 60 s, and only while the tab is visible, ask GET /api/alerts?changedSinceUtc=<cursor>.
 * - The cursor starts at serverTimeUtc of the summary, then follows each answer's serverTimeUtc.
 * - Changed alerts are MERGED into every cached list (each with its own filters), not reloaded.
 * - A NEW or ESCALATED Critical alert shows a toast with a "View" button.
 * - The summary (dock badge, KPI chips, tab title) and the detail of changed alerts are refreshed.
 */
export function useAlertPolling(enabled: boolean): void {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const cursor = useRef<string | null>(null);
  const known = useRef(new Map<number, AlertItem['severity']>());
  const running = useRef(false);

  const poll = useCallback(async () => {
    if (running.current || document.visibilityState !== 'visible') return;
    if (!cursor.current) {
      const summary = queryClient.getQueryData<AlertSummary>(queryKeys.alertSummary);
      if (!summary) return; // wait until the summary gives us the server's clock
      cursor.current = summary.serverTimeUtc;
    }
    running.current = true;
    try {
      const delta = await fetchAlerts({ changedSinceUtc: cursor.current, pageSize: 200, page: 1 });
      const since = cursor.current;
      cursor.current = delta.serverTimeUtc;
      setState({ lastPolledAt: Date.now() });
      if (delta.items.length === 0) return;

      const notified = notifyCriticals(delta.items, since, known.current, (id) => navigate(`/alerts/${id}`));

      const added = new Set<number>(notified);
      for (const [key, page] of queryClient.getQueriesData<AlertListResponse>({
        queryKey: queryKeys.alertLists,
      })) {
        if (!page) continue;
        const params = key[2] as AlertListParams;
        const merged = mergeAlerts(page, delta.items, params, delta.serverTimeUtc);
        merged.added.forEach((id) => added.add(id));
        queryClient.setQueryData(key, merged.page);
      }
      delta.items.forEach(
        (a) => void queryClient.invalidateQueries({ queryKey: queryKeys.alertDetail(a.id) }),
      );
      void queryClient.invalidateQueries({ queryKey: queryKeys.alertSummary });
      highlight([...added]);
    } catch {
      // Ignore: the next tick tries again; ErrorStates come from the normal queries.
    } finally {
      running.current = false;
    }
  }, [queryClient, navigate]);

  useEffect(() => {
    if (!enabled) return;
    const timer = window.setInterval(() => void poll(), POLL_INTERVAL_MS);
    const onVisible = () => document.visibilityState === 'visible' && void poll();
    const onRequest = () => void poll();
    document.addEventListener('visibilitychange', onVisible);
    pollRequests.addEventListener('poll', onRequest);
    return () => {
      window.clearInterval(timer);
      document.removeEventListener('visibilitychange', onVisible);
      pollRequests.removeEventListener('poll', onRequest);
    };
  }, [enabled, poll]);

  // Remember severities of every alert we have seen in a list, to spot escalations.
  useEffect(() => {
    return queryClient.getQueryCache().subscribe((event) => {
      const key = event.query.queryKey;
      if (key[0] !== 'alerts' || key[1] !== 'list') return;
      const page = event.query.state.data as AlertListResponse | undefined;
      page?.items.forEach((a) => known.current.set(a.id, a.severity));
    });
  }, [queryClient]);
}

/**
 * Toast for each Critical alert that was raised after `since`, or that was a Warning last time we saw it.
 * Returns the ids it announced (they also get the row highlight). A Critical that is only "seen again"
 * is not announced: the operator already knows about it.
 */
export function notifyCriticals(
  changed: AlertItem[],
  since: string,
  known: Map<number, AlertItem['severity']>,
  onView: (id: number) => void,
): number[] {
  const announced: number[] = [];
  for (const a of changed) {
    const before = known.get(a.id);
    known.set(a.id, a.severity);
    if (a.severity !== 'Critical' || a.state === 'Resolved') continue;
    const isNew = Date.parse(a.raisedAtUtc) > Date.parse(since);
    const escalated = before === 'Warning';
    if (!isNew && !escalated) continue;
    toast.error(`Critical: ${a.roomCode} ${a.roomName} ${alertHeadline(a).toLowerCase()}`, {
      description: `${a.locationName} · ${escalated ? 'escalated from Warning' : 'new alert'}`,
      action: { label: 'View', onClick: () => onView(a.id) },
      duration: 10_000,
    });
    announced.push(a.id);
  }
  return announced;
}

function highlight(ids: number[]) {
  if (ids.length === 0) return;
  setState({ highlighted: new Set([...state.highlighted, ...ids]) });
  window.setTimeout(() => {
    const next = new Set(state.highlighted);
    ids.forEach((id) => next.delete(id));
    setState({ highlighted: next });
  }, 4_000);
}
