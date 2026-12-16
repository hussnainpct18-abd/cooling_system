import { Bell, Plus, Settings } from 'lucide-react';
import { useState } from 'react';
import { toast } from 'sonner';
import { ApiError } from '../../api/errors';
import { Badge } from '../../components/ui/Badge';
import { ConfirmDialog } from '../../components/ui/Dialog';
import { EmptyState } from '../../components/ui/EmptyState';
import { ErrorState } from '../../components/ui/ErrorState';
import { Field } from '../../components/ui/Field';
import { AccentButton, GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { GradientLegend } from '../../components/ui/Legend';
import { Menu } from '../../components/ui/Menu';
import { PillTabs } from '../../components/ui/PillTabs';
import { Sheet } from '../../components/ui/Sheet';
import { Skeleton } from '../../components/ui/Skeleton';
import { Spinner } from '../../components/ui/Spinner';
import { HUMIDITY_STOPS, TEMPERATURE_STOPS } from '../../lib/colorScale';

/**
 * /dev/ui: every UI component in each state, to check the look in one place. Only registered as a route
 * when import.meta.env.DEV, so it is not in production builds. Texts here are labels for the kit, not data.
 */
export function UiKitPage() {
  const [tab, setTab] = useState<'a' | 'b' | 'c'>('a');
  const [sheet, setSheet] = useState(false);
  const [dialog, setDialog] = useState(false);
  const sampleError = new ApiError({
    kind: 'http',
    status: 503,
    title: 'Service unavailable',
    detail: 'The database is not reachable.',
    correlationId: 'demo-correlation-id',
  });

  return (
    <div className="h-full overflow-y-auto p-4 md:p-6">
      <div className="mx-auto grid max-w-5xl gap-4 md:grid-cols-2">
        <GlassPanel className="flex flex-col gap-3 p-5">
          <h2 className="label-caps text-sm text-muted">Buttons</h2>
          <div className="flex flex-wrap gap-2">
            <AccentButton icon={<Plus size={16} />}>Accent</AccentButton>
            <GlassButton icon={<Settings size={16} />}>Glass</GlassButton>
            <GlassButton loading>Loading</GlassButton>
            <GlassButton disabled>Disabled</GlassButton>
            <GlassButton iconOnly aria-label="Notifications" icon={<Bell size={18} />} />
          </div>
        </GlassPanel>
        <GlassPanel className="flex flex-col gap-3 p-5">
          <h2 className="label-caps text-sm text-muted">Pill tabs · badges</h2>
          <PillTabs
            label="Demo tabs"
            value={tab}
            onChange={setTab}
            tabs={[
              { value: 'a', label: 'First' },
              { value: 'b', label: 'Second' },
              { value: 'c', label: 'Disabled', disabled: true },
            ]}
          />
          <div className="flex flex-wrap gap-2">
            <Badge>Neutral</Badge>
            <Badge tone="ok">OK</Badge>
            <Badge tone="warning">Warning</Badge>
            <Badge tone="critical">Critical</Badge>
            <Badge tone="stale">Stale</Badge>
            <Badge tone="accent">Accent</Badge>
          </div>
        </GlassPanel>
        <GlassPanel className="flex flex-col gap-4 p-5">
          <h2 className="label-caps text-sm text-muted">Legends</h2>
          <GradientLegend title="Temperature" stops={TEMPERATURE_STOPS} unit="°" />
          <GradientLegend title="Humidity" stops={HUMIDITY_STOPS} unit="%" />
        </GlassPanel>
        <GlassPanel className="flex flex-col gap-3 p-5">
          <h2 className="label-caps text-sm text-muted">Field</h2>
          <Field label="Normal" placeholder="Type here" />
          <Field label="With error" defaultValue="x" error="This field has an error." />
        </GlassPanel>
        <GlassPanel className="flex flex-col gap-3 p-5">
          <h2 className="label-caps text-sm text-muted">Loading</h2>
          <Skeleton className="h-6 w-2/3" />
          <Skeleton className="h-24" />
          <Spinner />
        </GlassPanel>
        <GlassPanel className="flex flex-col gap-3 p-5">
          <h2 className="label-caps text-sm text-muted">Overlays</h2>
          <div className="flex flex-wrap gap-2">
            <GlassButton onClick={() => setSheet(true)}>Open sheet</GlassButton>
            <GlassButton onClick={() => setDialog(true)}>Open dialog</GlassButton>
            <GlassButton
              onClick={() => toast.error('Error toast', { description: 'Reference: demo-correlation-id' })}
            >
              Toast
            </GlassButton>
            <Menu
              label="Demo menu"
              items={[
                { key: 'one', label: 'Option one', checked: true, onSelect: () => {} },
                { key: 'two', label: 'Option two', checked: false, onSelect: () => {} },
                {
                  key: 'three',
                  label: 'Disabled',
                  disabled: true,
                  hint: 'Needs backend',
                  onSelect: () => {},
                },
              ]}
              trigger={(props) => <GlassButton {...props}>Menu</GlassButton>}
            />
          </div>
        </GlassPanel>
        <GlassPanel strong>
          <EmptyState title="Empty state" icon={<Bell size={28} />}>
            Shown when a list has nothing in it.
          </EmptyState>
        </GlassPanel>
        <GlassPanel strong>
          <ErrorState error={sampleError} onRetry={() => {}} />
        </GlassPanel>
      </div>
      <Sheet open={sheet} onClose={() => setSheet(false)} title="Sheet" subtitle="Escape closes">
        <p className="text-sm text-muted">Focus is trapped inside while open.</p>
      </Sheet>
      <ConfirmDialog
        open={dialog}
        title="Confirm?"
        confirmLabel="Confirm"
        onCancel={() => setDialog(false)}
        onConfirm={() => setDialog(false)}
      >
        A confirmation dialog.
      </ConfirmDialog>
    </div>
  );
}
