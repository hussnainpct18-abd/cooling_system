import { zodResolver } from '@hookform/resolvers/zod';
import { FlaskConical, TriangleAlert } from 'lucide-react';
import { useEffect } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { Link } from 'react-router';
import { z } from 'zod';
import { isApiError, toastApiError } from '../../api/errors';
import { useDemoStatus, useSimulateWeather } from '../../api/queries/demo';
import { useLocations } from '../../api/queries/locations';
import type { LocationResponse, SimulateResponse } from '../../api/types';
import { FamilyIcon, SeverityBadge } from '../../components/ui/AlertBadges';
import { FAMILY_LABELS } from '../../components/ui/alertLabels';
import { Badge } from '../../components/ui/Badge';
import { Field } from '../../components/ui/Field';
import { AccentButton, GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Select } from '../../components/ui/Select';
import { Skeleton } from '../../components/ui/Skeleton';
import { toLocalInputValue, zonedTimeToUtc, zoneAbbreviation } from '../../lib/time';
import { requestAlertPoll } from '../alerts/useAlertPolling';
import { NotBuiltPage } from '../placeholders/NotBuiltPage';
import { RunStatusBadge } from './runStatus';

/** Same ranges as the API's SimulateWeatherRequestValidator. */
const schema = z.object({
  locationId: z.string().min(1, 'Choose a city.'),
  readingType: z.enum(['Observation', 'Forecast']),
  validAtLocal: z.string().min(1, 'Choose a time.'),
  temperatureC: z
    .number({ message: 'Enter a number.' })
    .min(-60, 'At least -60 °C.')
    .max(60, 'At most 60 °C.'),
  humidityPct: z.number({ message: 'Enter a number.' }).min(0, 'At least 0 %.').max(100, 'At most 100 %.'),
});
type SimForm = z.infer<typeof schema>;

/** The presets of the demo script. Cities are looked up BY NAME in GET /api/locations (no ids hard-coded). */
const PRESETS: Array<{ label: string; city?: string; temperatureC: number; humidityPct: number }> = [
  { label: 'Karachi heatwave 41°C', city: 'Karachi', temperatureC: 41, humidityPct: 40 },
  { label: 'Lahore humidity 95%', city: 'Lahore', temperatureC: 18, humidityPct: 95 },
  { label: 'Islamabad cold snap -14°C', city: 'Islamabad', temperatureC: -14, humidityPct: 60 },
  { label: 'Back to normal', temperatureC: 22, humidityPct: 50 },
];

/** /weather/simulate (Administrator, and only when the API's demo tool is on). */
export function SimulatePage() {
  const demo = useDemoStatus(true);
  const locations = useLocations();

  if (demo.isPending || locations.isPending) return <Skeleton className="h-96" />;
  if (!demo.data?.enabled) {
    return (
      <NotBuiltPage title="Simulate" status="Demo tool disabled">
        <p>
          The API answers 404 for /api/demo: Demo:Enabled is false. It is on only in
          appsettings.Development.json.
        </p>
      </NotBuiltPage>
    );
  }
  return <SimulateForm locations={(locations.data ?? []).filter((l) => l.isActive)} />;
}

function SimulateForm({ locations }: { locations: LocationResponse[] }) {
  const simulate = useSimulateWeather();
  const {
    register,
    handleSubmit,
    control,
    setValue,
    watch,
    setError,
    formState: { errors },
  } = useForm<SimForm>({
    resolver: zodResolver(schema),
    defaultValues: {
      locationId: locations[0] ? String(locations[0].id) : '',
      readingType: 'Observation',
      validAtLocal: '',
      temperatureC: 41,
      humidityPct: 40,
    },
  });

  const locationId = watch('locationId');
  const location = locations.find((l) => String(l.id) === locationId);
  const zone = location?.timeZone ?? 'UTC';

  // Default "valid at" = now in the chosen city.
  useEffect(() => {
    setValue('validAtLocal', toLocalInputValue(new Date(), zone));
  }, [zone, setValue]);

  function applyPreset(preset: (typeof PRESETS)[number]) {
    const city = preset.city ? locations.find((l) => l.name === preset.city) : location;
    if (city) setValue('locationId', String(city.id));
    setValue('readingType', 'Observation');
    setValue('validAtLocal', toLocalInputValue(new Date(), city?.timeZone ?? zone));
    setValue('temperatureC', preset.temperatureC);
    setValue('humidityPct', preset.humidityPct);
  }

  const submit = handleSubmit((form) => {
    simulate.mutate(
      {
        locationId: Number(form.locationId),
        readingType: form.readingType,
        validAtUtc: zonedTimeToUtc(form.validAtLocal, zone).toISOString(),
        temperatureC: form.temperatureC,
        humidityPct: form.humidityPct,
      },
      {
        onSuccess: () => requestAlertPoll(), // toast + list update right away, not at the next 60 s tick
        onError: (error) => {
          if (isApiError(error) && error.status === 400) {
            for (const [field, messages] of Object.entries(error.fieldErrors)) {
              const key = field === 'validAtUtc' ? 'validAtLocal' : field;
              if (key in schema.shape) setError(key as keyof SimForm, { message: messages[0] });
            }
          } else if (!(isApiError(error) && (error.status === 401 || error.status === 403))) {
            toastApiError(error, 'Could not simulate the reading.');
          }
        },
      },
    );
  });

  return (
    <div className="grid gap-3 lg:grid-cols-2">
      <GlassPanel strong className="flex flex-col gap-4 p-5">
        <div
          role="note"
          className="flex gap-2 rounded-control border border-dashed border-accent bg-accent/10 p-3 text-sm"
        >
          <FlaskConical size={18} className="mt-0.5 shrink-0 text-accent" aria-hidden="true" />
          <p>
            <strong>Demo tool.</strong> Inserts simulated weather marked as source &apos;simulation&apos;.
          </p>
        </div>

        <div className="flex flex-wrap gap-2">
          {PRESETS.map((p) => (
            <GlassButton key={p.label} className="min-h-9" onClick={() => applyPreset(p)}>
              {p.label}
            </GlassButton>
          ))}
        </div>

        <form onSubmit={(e) => void submit(e)} noValidate className="flex flex-col gap-4">
          <Controller
            control={control}
            name="locationId"
            render={({ field }) => (
              <Select
                label="City"
                value={field.value}
                onChange={field.onChange}
                options={locations.map((l) => ({ value: String(l.id), label: l.name }))}
              />
            )}
          />
          <Controller
            control={control}
            name="readingType"
            render={({ field }) => (
              <Select
                label="Reading type"
                value={field.value}
                onChange={field.onChange}
                options={[
                  { value: 'Observation', label: 'Observation (now)' },
                  { value: 'Forecast', label: 'Forecast (future hour)' },
                ]}
              />
            )}
          />
          <Field
            label={`Valid at (${zoneAbbreviation(zone)}, city time)`}
            type="datetime-local"
            className="[&_input]:[color-scheme:dark]"
            error={errors.validAtLocal?.message}
            {...register('validAtLocal')}
          />
          <div className="grid grid-cols-2 gap-3">
            <Field
              label="Temperature °C"
              type="number"
              step="0.1"
              error={errors.temperatureC?.message}
              {...register('temperatureC', { valueAsNumber: true })}
            />
            <Field
              label="Humidity %"
              type="number"
              step="1"
              error={errors.humidityPct?.message}
              {...register('humidityPct', { valueAsNumber: true })}
            />
          </div>
          <AccentButton type="submit" loading={simulate.isPending} className="self-start">
            Send simulated reading
          </AccentButton>
        </form>
      </GlassPanel>

      <GlassPanel className="p-5" aria-live="polite">
        <h2 className="label-caps mb-3 text-sm text-muted">Result</h2>
        {simulate.data ? (
          <SimulationResult result={simulate.data} />
        ) : (
          <p className="text-sm text-muted">
            Send a reading to see which alerts it raised, escalated, repeated or resolved. Tip: send the
            heatwave twice (only &quot;Seen&quot; goes up), then &quot;Back to normal&quot; three times
            (auto-resolve).
          </p>
        )}
      </GlassPanel>
    </div>
  );
}

function SimulationResult({ result }: { result: SimulateResponse }) {
  const e = result.evaluation;
  return (
    <div className="flex flex-col gap-3">
      <p className="num text-sm">
        Reading #{result.readingId} in{' '}
        <Link className="text-accent hover:underline" to={`/weather/runs/${result.fetchRunId}`}>
          fetch run #{result.fetchRunId}
        </Link>{' '}
        · evaluation #{e.id} <RunStatusBadge status={e.status} />
      </p>
      {e.status === 'Skipped' && (
        <p className="flex gap-2 text-sm text-warning">
          <TriangleAlert size={16} aria-hidden="true" /> Another evaluation was running; this reading is
          evaluated in the next one.
        </p>
      )}
      <div className="num grid grid-cols-4 gap-2 text-center">
        {[
          ['Raised', e.alertsRaised],
          ['Escalated', e.alertsEscalated],
          ['Repeated', e.alertsRepeated],
          ['Resolved', e.alertsResolved],
        ].map(([label, count]) => (
          <div key={label} className="rounded-control bg-black/30 p-2">
            <p className="text-2xl font-semibold">{count}</p>
            <p className="label-caps text-xs text-muted">{label}</p>
          </div>
        ))}
      </div>
      {result.changes.length > 0 && (
        <ul className="flex flex-col gap-2">
          {result.changes.map((c) => (
            <li key={`${c.alertId}-${c.change}`}>
              <Link
                to={`/alerts/${c.alertId}`}
                className="flex flex-wrap items-center gap-2 rounded-control border border-glass-border p-2 text-sm hover:bg-white/5"
              >
                <Badge tone={c.change === 'Resolved' ? 'ok' : c.change === 'Repeated' ? 'neutral' : 'accent'}>
                  {c.change}
                </Badge>
                <SeverityBadge severity={c.severity} />
                <FamilyIcon family={c.family} size={14} />
                <span className="num font-semibold">{c.roomCode}</span>
                <span className="text-muted">
                  {FAMILY_LABELS[c.family]} · alert #{c.alertId}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
