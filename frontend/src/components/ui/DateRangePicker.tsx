import { useEffect, useId, useState } from 'react';
import { cn } from '../../lib/cn';

/**
 * Two date inputs ("from" and "to", both days included). Only reports a change when from <= to;
 * otherwise it shows an error and keeps the last valid range. Days are "YYYY-MM-DD" in the zone
 * named by `zoneLabel` (the caller converts them to UTC for the API).
 */
export function DateRangePicker({
  legend,
  from,
  to,
  onChange,
  zoneLabel,
  className,
}: {
  legend: string;
  from: string;
  to: string;
  onChange: (range: { from: string; to: string }) => void;
  zoneLabel?: string;
  className?: string;
}) {
  const id = useId();
  const [draft, setDraft] = useState({ from, to });
  useEffect(() => setDraft({ from, to }), [from, to]);
  const invalid = draft.from !== '' && draft.to !== '' && draft.from > draft.to;

  function update(next: { from: string; to: string }) {
    setDraft(next);
    if (!(next.from !== '' && next.to !== '' && next.from > next.to)) onChange(next);
  }

  const input =
    'min-h-11 rounded-control border bg-black/30 px-3 text-sm text-text focus:border-accent focus:outline-none [color-scheme:dark]';

  return (
    <fieldset className={cn('flex flex-col gap-1.5', className)}>
      <legend className="label-caps mb-1.5 text-xs text-muted">
        {legend}
        {zoneLabel && <span className="ml-1 normal-case tracking-normal">({zoneLabel})</span>}
      </legend>
      <div className="flex items-center gap-2">
        <label className="sr-only" htmlFor={`${id}-from`}>
          From
        </label>
        <input
          id={`${id}-from`}
          type="date"
          value={draft.from}
          max={draft.to || undefined}
          onChange={(e) => update({ ...draft, from: e.target.value })}
          aria-invalid={invalid || undefined}
          aria-describedby={invalid ? `${id}-error` : undefined}
          className={cn(input, invalid ? 'border-critical' : 'border-glass-border')}
        />
        <span className="text-muted" aria-hidden="true">
          –
        </span>
        <label className="sr-only" htmlFor={`${id}-to`}>
          To
        </label>
        <input
          id={`${id}-to`}
          type="date"
          value={draft.to}
          min={draft.from || undefined}
          onChange={(e) => update({ ...draft, to: e.target.value })}
          aria-invalid={invalid || undefined}
          className={cn(input, invalid ? 'border-critical' : 'border-glass-border')}
        />
      </div>
      {invalid && (
        <p id={`${id}-error`} role="alert" className="text-sm text-critical">
          The start date must be on or before the end date.
        </p>
      )}
    </fieldset>
  );
}
