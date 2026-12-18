import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { useAddRequirement } from '../../api/queries/rooms';
import type { Requirement, Room } from '../../api/types';
import { FormDialog } from '../../components/ui/Dialog';
import { Field } from '../../components/ui/Field';
import { applyServerErrors } from '../../lib/forms';
import { useOnOpen } from '../../lib/useOnOpen';
import { toLocalInputValue, zonedTimeToUtc, zoneAbbreviation } from '../../lib/time';
import { requirementSchema, type RequirementForm } from './roomSchemas';

/**
 * Administrator: add a NEW requirement row. Nothing is overwritten: the current row stays in the history,
 * and the new one applies from its start time (now, or later for a planned change).
 */
export function AddRequirementDialog({
  room,
  current,
  open,
  onClose,
}: {
  room: Room;
  current: Requirement | undefined;
  open: boolean;
  onClose: () => void;
}) {
  const mutation = useAddRequirement(room.id);
  const [formError, setFormError] = useState<string>();
  const zone = zoneAbbreviation(room.timeZone);
  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isDirty },
  } = useForm<RequirementForm>({ resolver: zodResolver(requirementSchema) });

  useOnOpen(open, () => {
    setFormError(undefined);
    reset({
      effectiveFrom: '',
      minTempC: current?.minTempC ?? Number.NaN,
      maxTempC: current?.maxTempC ?? Number.NaN,
      minHumidityPct: current?.minHumidityPct ?? 0,
      maxHumidityPct: current?.maxHumidityPct ?? Number.NaN,
    });
  });

  const submit = handleSubmit(async (form) => {
    setFormError(undefined);
    try {
      await mutation.mutateAsync({
        effectiveFromUtc: form.effectiveFrom
          ? zonedTimeToUtc(form.effectiveFrom, room.timeZone).toISOString()
          : null,
        minTempC: form.minTempC,
        maxTempC: form.maxTempC,
        minHumidityPct: form.minHumidityPct,
        maxHumidityPct: form.maxHumidityPct,
      });
      onClose();
    } catch (error) {
      const message = applyServerErrors(error, setError, [
        'minTempC',
        'maxTempC',
        'minHumidityPct',
        'maxHumidityPct',
      ]);
      setFormError(message);
    }
  });

  const numberProps = { type: 'number', step: 'any', inputMode: 'decimal' as const };

  return (
    <FormDialog
      open={open}
      title={`New requirement · ${room.code}`}
      description="This adds a new requirement from the chosen time. The current one is not overwritten: it stays in the history, and alerts raised under it keep their values."
      submitLabel="Add requirement"
      busy={mutation.isPending}
      onCancel={onClose}
      onSubmit={(e) => void submit(e)}
      error={formError}
      dirty={isDirty}
      wide
    >
      <Field
        label={`Applies from (${zone}, empty = now)`}
        type="datetime-local"
        min={toLocalInputValue(new Date(), room.timeZone)}
        error={errors.effectiveFrom?.message}
        {...register('effectiveFrom')}
      />
      <div className="grid gap-3 sm:grid-cols-2">
        <Field
          label="Min temperature (°C)"
          {...numberProps}
          error={errors.minTempC?.message}
          {...register('minTempC', { valueAsNumber: true })}
        />
        <Field
          label="Max temperature (°C)"
          {...numberProps}
          error={errors.maxTempC?.message}
          {...register('maxTempC', { valueAsNumber: true })}
        />
        <Field
          label="Min humidity (%)"
          {...numberProps}
          error={errors.minHumidityPct?.message}
          {...register('minHumidityPct', { valueAsNumber: true })}
        />
        <Field
          label="Max humidity (%)"
          {...numberProps}
          error={errors.maxHumidityPct?.message}
          {...register('maxHumidityPct', { valueAsNumber: true })}
        />
      </div>
    </FormDialog>
  );
}
