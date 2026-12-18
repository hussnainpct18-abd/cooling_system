import { RotateCw } from 'lucide-react';
import { useEffect } from 'react';
import { useAlertList, useAlertSummary } from '../../api/queries/alerts';
import { useLocations } from '../../api/queries/locations';
import { FamilyIcon } from '../../components/ui/AlertBadges';
import { FAMILY_LABELS } from '../../components/ui/alertLabels';
import { GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Sheet } from '../../components/ui/Sheet';
import { cn } from '../../lib/cn';
import { useMediaQuery } from '../../lib/useMediaQuery';
import { useNow } from '../../lib/useNow';
import { useUrlState } from '../../lib/useUrlState';
import { AlertDetailPanel } from './AlertDetailPanel';
import { AlertFilters } from './AlertFilters';
import { AlertList } from './AlertList';
import { activeFilterCount, ALERT_URL_DEFAULTS, toApiParams, type AlertUrlState } from './filters';
import { requestAlertPoll, usePollState } from './useAlertPolling';

/**
 * Alerts center. EVERYTHING the user chooses (filters, sort, page, selected alert) is in the URL, so a view
 * can be shared, survives a refresh, and Back/Forward walk through it. Desktop: list (60%) + detail (40%).
 * Phone: the detail opens as a full-screen sheet.
 */
export function AlertsPage() {
  const [url, set] = useUrlState(ALERT_URL_DEFAULTS);
  const locations = useLocations();
  const zone =
    locations.data?.find((l) => String(l.id) === url.locationId)?.timeZone ??
    locations.data?.[0]?.timeZone ??
    'UTC';
  const params = toApiParams(url, zone);
  const list = useAlertList(params);
  const summary = useAlertSummary();
  const wide = useMediaQuery('(min-width: 1024px)');
  const selectedId = url.selected ? Number(url.selected) : null;

  // Browser tab: "(2) Alerts · ColdWatch" = open Critical alerts.
  const critical = summary.data?.criticalOpen ?? 0;
  useEffect(() => {
    const previous = document.title;
    document.title = critical > 0 ? `(${critical}) Alerts · ColdWatch` : 'Alerts · ColdWatch';
    return () => {
      document.title = previous;
    };
  }, [critical]);

  const select = (id: number | null) => set({ selected: id ? String(id) : '' });
  const applyChip = (patch: Partial<AlertUrlState>) => set({ ...patch, page: '1' });

  return (
    <div className="h-full overflow-y-auto px-3 pb-6 pt-3 md:px-5">
      <div className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center justify-between gap-2 print:hidden">
          <SummaryChips summary={summary.data} onApply={applyChip} />
          <UpdatedLabel
            loadedAt={list.dataUpdatedAt}
            refreshing={list.isFetching}
            onRefresh={() => {
              void list.refetch();
              void summary.refetch();
              requestAlertPoll();
            }}
          />
        </div>

        <div className="print:hidden">
          <AlertFilters url={url} set={set} timeZone={zone} />
        </div>

        <div
          className={cn(
            'grid gap-3',
            wide && selectedId !== null && 'grid-cols-[minmax(0,3fr)_minmax(0,2fr)]',
          )}
        >
          <GlassPanel className="min-w-0 p-3 print:hidden">
            <AlertList
              data={list.data}
              isPending={list.isPending}
              error={list.error}
              onRetry={() => void list.refetch()}
              sort={params.sort}
              onSortChange={(sort) => set({ sort, page: '1' })}
              selectedId={selectedId}
              onOpen={select}
              onPageChange={(page) => set({ page: String(page) })}
              onPageSizeChange={(pageSize) => set({ pageSize: String(pageSize), page: '1' })}
              hasFilters={activeFilterCount(url) > 0}
            />
          </GlassPanel>

          {wide && selectedId && (
            <GlassPanel
              strong
              className="min-w-0 self-start p-5 lg:sticky lg:top-0 lg:max-h-[calc(100vh-120px)] lg:overflow-y-auto"
            >
              <div className="mb-2 flex justify-end print:hidden">
                <GlassButton className="min-h-9" onClick={() => select(null)}>
                  Close
                </GlassButton>
              </div>
              <AlertDetailPanel alertId={selectedId} />
            </GlassPanel>
          )}
        </div>
      </div>

      {!wide && (
        <Sheet
          open={selectedId !== null}
          onClose={() => select(null)}
          title="Alert"
          className="!inset-0 !max-h-none !rounded-none md:!inset-4 md:!w-auto md:!rounded-panel"
        >
          {selectedId && <AlertDetailPanel alertId={selectedId} />}
        </Sheet>
      )}
    </div>
  );
}

/** From GET /api/alerts/summary. Clicking a chip applies that filter. */
function SummaryChips({
  summary,
  onApply,
}: {
  summary: ReturnType<typeof useAlertSummary>['data'];
  onApply: (patch: Partial<AlertUrlState>) => void;
}) {
  const chip =
    'glass num inline-flex min-h-11 items-center gap-2 rounded-full px-4 text-sm font-semibold hover:bg-white/10';
  if (!summary) return <div className="h-11" aria-hidden="true" />;
  return (
    <div className="flex flex-wrap gap-2" aria-label="Alert summary">
      <button
        type="button"
        className={chip}
        onClick={() => onApply({ state: ['Open'], severity: ['Critical'], family: [] })}
      >
        <span className="h-2.5 w-2.5 rounded-full bg-critical" aria-hidden="true" />
        {summary.criticalOpen} Critical open
      </button>
      <button
        type="button"
        className={chip}
        onClick={() => onApply({ state: ['Open'], severity: ['Warning'], family: [] })}
      >
        <span className="h-2.5 w-2.5 rounded-full bg-warning" aria-hidden="true" />
        {summary.warningOpen} Warning open
      </button>
      <button
        type="button"
        className={chip}
        onClick={() => onApply({ state: ['Acknowledged'], severity: [] })}
      >
        {summary.acknowledged} Acknowledged
      </button>
      {summary.byFamily.map((f) => (
        <button
          key={f.family}
          type="button"
          className={chip}
          onClick={() => onApply({ state: ['Open', 'Acknowledged'], family: [f.family] })}
        >
          <FamilyIcon family={f.family} size={14} />
          {f.count} {FAMILY_LABELS[f.family]}
        </button>
      ))}
    </div>
  );
}

/** "Updated 12 s ago": the newer of the last full load and the last poll. */
function UpdatedLabel({
  loadedAt,
  refreshing,
  onRefresh,
}: {
  loadedAt: number;
  refreshing: boolean;
  onRefresh: () => void;
}) {
  const { lastPolledAt } = usePollState();
  const now = useNow(5_000);
  const latest = Math.max(loadedAt, lastPolledAt ?? 0);
  const seconds = latest > 0 ? Math.max(0, Math.round((now.getTime() - latest) / 1000)) : null;
  return (
    <div className="flex items-center gap-2">
      <span className="num text-xs text-muted" aria-live="off">
        {seconds === null ? 'Live updates every 60 s' : `Updated ${seconds} s ago`}
      </span>
      <GlassButton
        className="min-h-9"
        icon={<RotateCw size={14} aria-hidden="true" />}
        loading={refreshing}
        onClick={onRefresh}
      >
        Refresh
      </GlassButton>
    </div>
  );
}
