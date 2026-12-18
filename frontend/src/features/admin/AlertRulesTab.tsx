import { Info, Play } from 'lucide-react';
import { useEffect, useState } from 'react';
import { toast } from 'sonner';
import { isApiError, toastApiError } from '../../api/errors';
import { useAlertRules, useUpdateAlertRule } from '../../api/queries/admin';
import { useRunEvaluation } from '../../api/queries/evaluations';
import { useLocations } from '../../api/queries/locations';
import type { AlertRule, AlertSeverity } from '../../api/types';
import { FamilyIcon, SeverityBadge } from '../../components/ui/AlertBadges';
import { FAMILY_LABELS } from '../../components/ui/alertLabels';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { FormDialog } from '../../components/ui/Dialog';
import { Field } from '../../components/ui/Field';
import { GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Select } from '../../components/ui/Select';
import { formatStamp } from '../../lib/time';
import { requestAlertPoll } from '../alerts/useAlertPolling';

const SOURCE_LABEL = { Observation: 'Latest observation', Forecast: 'Forecast', None: '—' } as const;

/** /admin: the rule engine's settings. A change applies to FUTURE evaluations only. */
export function AlertRulesTab() {
  const rules = useAlertRules();
  const zone = useLocations().data?.[0]?.timeZone ?? 'UTC';
  const [editing, setEditing] = useState<AlertRule | null>(null);
  const runNow = useRunEvaluation();

  function evaluate() {
    runNow.mutate(undefined, {
      onSuccess: ({ run }) => {
        toast.success(`Evaluation #${run.id} finished`, {
          description: `${run.roomsEvaluated} rooms · raised ${run.alertsRaised}, escalated ${run.alertsEscalated}, repeated ${run.alertsRepeated}, resolved ${run.alertsResolved}`,
        });
        requestAlertPoll();
      },
      onError: (error) => {
        if (isApiError(error) && error.status === 409) toast.warning('An evaluation is already running');
        else if (!(isApiError(error) && error.status === 403))
          toastApiError(error, 'Could not run the evaluation.');
      },
    });
  }

  const columns: Column<AlertRule>[] = [
    {
      key: 'rule',
      header: 'Rule',
      cell: (r) => (
        <span className="flex gap-2">
          <span className="mt-0.5 text-muted">
            <FamilyIcon family={r.family} />
          </span>
          <span>
            <span className="font-semibold">{r.name}</span>
            <span className="block text-xs text-muted">{r.description}</span>
            <code className="text-xs text-muted">{r.code}</code>
          </span>
        </span>
      ),
    },
    { key: 'family', header: 'Family', cell: (r) => FAMILY_LABELS[r.family] },
    { key: 'source', header: 'Uses', cell: (r) => SOURCE_LABEL[r.source] },
    { key: 'severity', header: 'Severity', cell: (r) => <SeverityBadge severity={r.severity} /> },
    {
      key: 'settings',
      header: 'Settings',
      cell: (r) => (
        <span className="num text-xs">
          {r.hasMargin && <>margin {Number(r.margin)}°C</>}
          {r.hasLookahead && <>look-ahead {r.lookaheadHours} h</>}
          {!r.hasMargin && !r.hasLookahead && <span className="text-muted">—</span>}
        </span>
      ),
    },
    {
      key: 'active',
      header: 'On',
      cell: (r) => (r.isActive ? <Badge tone="ok">On</Badge> : <Badge tone="stale">Off</Badge>),
    },
    {
      key: 'updated',
      header: 'Last change',
      cell: (r) =>
        r.updatedAtUtc ? (
          <span className="num text-xs">
            {formatStamp(r.updatedAtUtc, zone)}
            {r.updatedByName && <span className="block text-muted">{r.updatedByName}</span>}
          </span>
        ) : (
          <span className="text-xs text-muted">Seeded value</span>
        ),
    },
  ];

  return (
    <div className="flex flex-col gap-3">
      <div
        role="note"
        className="flex flex-wrap items-center gap-3 rounded-panel border border-accent/50 bg-accent/10 p-4"
      >
        <Info size={18} className="shrink-0 text-accent" aria-hidden="true" />
        <p className="flex-1 text-sm">
          Changes apply to future evaluations only. Past alerts keep the values they were raised with.
        </p>
        <GlassButton
          icon={<Play size={16} aria-hidden="true" />}
          loading={runNow.isPending}
          onClick={evaluate}
        >
          Run evaluation now
        </GlassButton>
      </div>
      <GlassPanel className="p-3">
        <DataTable
          caption="Alert rules (select a row to edit)"
          columns={columns}
          rows={rules.data}
          getRowId={(r) => r.code}
          loading={rules.isPending}
          error={rules.error}
          onRetry={() => void rules.refetch()}
          onOpen={setEditing}
        />
        <p className="mt-2 text-xs text-muted">Select a rule (click, or Enter) to change it.</p>
      </GlassPanel>
      <RuleDialog rule={editing} onClose={() => setEditing(null)} />
    </div>
  );
}

function RuleDialog({ rule, onClose }: { rule: AlertRule | null; onClose: () => void }) {
  const mutation = useUpdateAlertRule(rule?.code ?? '');
  const [severity, setSeverity] = useState<AlertSeverity>('Warning');
  const [margin, setMargin] = useState('');
  const [lookahead, setLookahead] = useState('');
  const [isActive, setIsActive] = useState(true);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string>();

  useEffect(() => {
    if (!rule) return;
    setSeverity(rule.severity);
    setMargin(rule.margin === null || rule.margin === undefined ? '' : String(Number(rule.margin)));
    setLookahead(rule.lookaheadHours ? String(rule.lookaheadHours) : '');
    setIsActive(rule.isActive);
    setErrors({});
    setFormError(undefined);
  }, [rule]);

  if (!rule) return null;
  const dirty =
    severity !== rule.severity ||
    isActive !== rule.isActive ||
    (rule.hasMargin && margin !== String(Number(rule.margin))) ||
    (rule.hasLookahead && lookahead !== String(rule.lookaheadHours));

  function validate(): Record<string, string> {
    const e: Record<string, string> = {};
    const m = Number(margin);
    const h = Number(lookahead);
    if (rule!.hasMargin && (margin === '' || !Number.isFinite(m) || m < 0 || m > 30))
      e.margin = 'Margin: 0 to 30 °C.';
    if (rule!.hasLookahead && (lookahead === '' || !Number.isInteger(h) || h < 1 || h > 168))
      e.lookaheadHours = 'Look-ahead: a whole number of hours, 1 to 168.';
    return e;
  }

  return (
    <FormDialog
      open
      title={rule.name}
      description={rule.description}
      submitLabel="Save rule"
      busy={mutation.isPending}
      dirty={dirty}
      onCancel={onClose}
      error={formError}
      onSubmit={(event) => {
        event.preventDefault();
        const found = validate();
        setErrors(found);
        if (Object.keys(found).length > 0) return;
        mutation.mutate(
          {
            severity,
            isActive,
            margin: rule.hasMargin ? Number(margin) : null,
            lookaheadHours: rule.hasLookahead ? Number(lookahead) : null,
          },
          {
            onSuccess: onClose,
            onError: (e) => {
              if (isApiError(e) && Object.keys(e.fieldErrors).length > 0) {
                setErrors(Object.fromEntries(Object.entries(e.fieldErrors).map(([k, v]) => [k, v[0] ?? ''])));
              } else setFormError(isApiError(e) ? e.userMessage : 'Could not save the rule.');
            },
          },
        );
      }}
    >
      <Select
        label="Severity"
        value={severity}
        options={[
          { value: 'Warning', label: 'Warning' },
          { value: 'Critical', label: 'Critical' },
        ]}
        onChange={(v) => setSeverity(v as AlertSeverity)}
      />
      {rule.hasMargin && (
        <Field
          label="Margin (°C before the limit)"
          type="number"
          step="any"
          value={margin}
          onChange={(e) => setMargin(e.target.value)}
          error={errors.margin}
        />
      )}
      {rule.hasLookahead && (
        <Field
          label="Look-ahead (hours of forecast)"
          type="number"
          step={1}
          value={lookahead}
          onChange={(e) => setLookahead(e.target.value)}
          error={errors.lookaheadHours}
        />
      )}
      <label className="flex min-h-11 items-center gap-3 text-sm">
        <input
          type="checkbox"
          checked={isActive}
          onChange={(e) => setIsActive(e.target.checked)}
          className="h-5 w-5 accent-[#F7C948]"
        />
        Rule is on. When off, it raises nothing, and an open alert of its family clears as usual.
      </label>
    </FormDialog>
  );
}
