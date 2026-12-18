import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { useLocations } from '../../api/queries/locations';
import { useSaveRoom } from '../../api/queries/rooms';
import type { Room } from '../../api/types';
import { FormDialog } from '../../components/ui/Dialog';
import { Field } from '../../components/ui/Field';
import { Select } from '../../components/ui/Select';
import { applyServerErrors, num } from '../../lib/forms';
import { useOnOpen } from '../../lib/useOnOpen';

/** A number box that may be empty (empty = NaN with valueAsNumber). */
const maybeNum = z.union([z.number(), z.nan()]);

const capacity = (label: string) =>
  num(label).refine((v) => v >= 0 && v <= 100, `${label}: between 0 and 100.`);

/** Same rules as RoomRequestValidator / CreateRoomRequestValidator (the API checks them again). */
const roomSchema = z
  .object({
    locationId: num('Location').refine((v) => v > 0, 'Choose a location.'),
    code: z
      .string()
      .trim()
      .min(1, 'Code is required.')
      .max(20, 'At most 20 characters.')
      .regex(/^[A-Za-z0-9-]+$/, "Use letters, digits and '-' only, e.g. 'KHI-03'."),
    name: z.string().trim().min(1, 'Name is required.').max(100, 'At most 100 characters.'),
    storageCapacity: maybeNum.nullable(),
    capacityUnit: z.string().trim().max(20, 'At most 20 characters.'),
    coolingCapacityC: capacity('Cooling capacity'),
    heatingCapacityC: capacity('Heating capacity'),
    dehumidifyCapacityPct: capacity('Dehumidify capacity'),
    // First requirement: only used when creating.
    minTempC: maybeNum,
    maxTempC: maybeNum,
    minHumidityPct: maybeNum,
    maxHumidityPct: maybeNum,
  })
  .refine((v) => v.storageCapacity === null || Number.isNaN(v.storageCapacity) || v.storageCapacity > 0, {
    path: ['storageCapacity'],
    message: 'Storage capacity must be more than 0 (or leave it empty).',
  })
  .refine((v) => v.storageCapacity === null || Number.isNaN(v.storageCapacity) || v.capacityUnit.length > 0, {
    path: ['capacityUnit'],
    message: "Give the unit of the capacity, e.g. 'pallets'.",
  });
type RoomForm = z.infer<typeof roomSchema>;

const createSchema = roomSchema
  .refine((v) => Number.isFinite(v.minTempC) && v.minTempC >= -60 && v.minTempC <= 60, {
    path: ['minTempC'],
    message: 'Min temperature: between -60 and 60 °C.',
  })
  .refine((v) => Number.isFinite(v.maxTempC) && v.maxTempC > v.minTempC && v.maxTempC <= 60, {
    path: ['maxTempC'],
    message: 'Max temperature must be above min temperature (at most 60 °C).',
  })
  .refine((v) => Number.isFinite(v.minHumidityPct) && v.minHumidityPct >= 0 && v.minHumidityPct <= 100, {
    path: ['minHumidityPct'],
    message: 'Min humidity: between 0 and 100 %.',
  })
  .refine(
    (v) =>
      Number.isFinite(v.maxHumidityPct) && v.maxHumidityPct > v.minHumidityPct && v.maxHumidityPct <= 100,
    {
      path: ['maxHumidityPct'],
      message: 'Max humidity must be above min humidity (at most 100 %).',
    },
  );

const FIELDS = [
  'locationId',
  'code',
  'name',
  'storageCapacity',
  'capacityUnit',
  'coolingCapacityC',
  'heatingCapacityC',
  'dehumidifyCapacityPct',
  'minTempC',
  'maxTempC',
  'minHumidityPct',
  'maxHumidityPct',
] as const;

/**
 * Administrator: create a room (with its first requirement) or edit one. Editing never touches the
 * requirement: a new requirement is added from the room page, so the history is kept.
 */
export function RoomFormDialog({ room, open, onClose }: { room?: Room; open: boolean; onClose: () => void }) {
  const editing = room !== undefined;
  const locations = useLocations();
  const mutation = useSaveRoom(room?.id);
  const [formError, setFormError] = useState<string>();
  const {
    register,
    handleSubmit,
    reset,
    setError,
    watch,
    setValue,
    formState: { errors, isDirty },
  } = useForm<RoomForm>({ resolver: zodResolver(editing ? roomSchema : createSchema) });

  useOnOpen(open, () => {
    setFormError(undefined);
    reset({
      locationId: room?.locationId ?? 0,
      code: room?.code ?? '',
      name: room?.name ?? '',
      storageCapacity: room?.storageCapacity ?? Number.NaN,
      capacityUnit: room?.capacityUnit ?? '',
      coolingCapacityC: room?.coolingCapacityC ?? Number.NaN,
      heatingCapacityC: room?.heatingCapacityC ?? 0,
      dehumidifyCapacityPct: room?.dehumidifyCapacityPct ?? 0,
      minTempC: Number.NaN,
      maxTempC: Number.NaN,
      minHumidityPct: 0,
      maxHumidityPct: Number.NaN,
    });
  });

  const submit = handleSubmit(async (form) => {
    setFormError(undefined);
    const storage = Number.isFinite(form.storageCapacity) ? form.storageCapacity : null;
    const base = {
      locationId: form.locationId,
      code: form.code,
      name: form.name,
      storageCapacity: storage,
      capacityUnit: storage === null ? null : form.capacityUnit,
      coolingCapacityC: form.coolingCapacityC,
      heatingCapacityC: form.heatingCapacityC,
      dehumidifyCapacityPct: form.dehumidifyCapacityPct,
    };
    try {
      await mutation.mutateAsync(
        editing
          ? base
          : {
              ...base,
              minTempC: form.minTempC,
              maxTempC: form.maxTempC,
              minHumidityPct: form.minHumidityPct,
              maxHumidityPct: form.maxHumidityPct,
            },
      );
      onClose();
    } catch (error) {
      setFormError(applyServerErrors(error, setError, FIELDS));
    }
  });

  const n = { type: 'number', step: 'any', inputMode: 'decimal' as const };
  const max = watch('maxTempC');
  const cooling = watch('coolingCapacityC');
  // Preview only, for the form; the saved room's real limit comes from the API (GET /rooms/{id}/conditions).
  const heatPreview =
    Number.isFinite(max) && Number.isFinite(cooling) ? Number(max) + Number(cooling) : undefined;

  return (
    <FormDialog
      open={open}
      title={editing ? `Edit room · ${room.code}` : 'New room'}
      description={
        editing
          ? 'Capacities change the outside limits from the next evaluation. The requirement is changed from the room page (as a new row).'
          : 'A room is created with its first requirement. Later changes to the requirement are added as new rows.'
      }
      submitLabel={editing ? 'Save room' : 'Create room'}
      busy={mutation.isPending}
      onCancel={onClose}
      onSubmit={(e) => void submit(e)}
      error={formError}
      dirty={isDirty}
      wide
    >
      <div className="grid gap-3 sm:grid-cols-2">
        <div>
          <Select
            label="Location"
            value={watch('locationId') ? String(watch('locationId')) : ''}
            placeholder="Choose a city"
            options={(locations.data ?? []).map((l) => ({ value: String(l.id), label: l.name }))}
            onChange={(v) => setValue('locationId', Number(v), { shouldDirty: true, shouldValidate: true })}
          />
          {errors.locationId && <p className="mt-1 text-sm text-critical">{errors.locationId.message}</p>}
        </div>
        <Field label="Code" placeholder="KHI-03" error={errors.code?.message} {...register('code')} />
        <Field label="Name" className="sm:col-span-2" error={errors.name?.message} {...register('name')} />
        <Field
          label="Storage capacity (optional)"
          {...n}
          error={errors.storageCapacity?.message}
          {...register('storageCapacity', { valueAsNumber: true })}
        />
        <Field
          label="Capacity unit"
          placeholder="pallets"
          error={errors.capacityUnit?.message}
          {...register('capacityUnit')}
        />
      </div>

      <fieldset className="grid gap-3 sm:grid-cols-3">
        <legend className="label-caps mb-2 text-xs text-muted">Equipment</legend>
        <div>
          <Field
            label="Cooling capacity (°C)"
            {...n}
            error={errors.coolingCapacityC?.message}
            {...register('coolingCapacityC', { valueAsNumber: true })}
          />
          <p className="mt-1 text-xs text-muted">
            How much hotter than the room&apos;s max the outside air may be.
          </p>
        </div>
        <div>
          <Field
            label="Heating capacity (°C)"
            {...n}
            error={errors.heatingCapacityC?.message}
            {...register('heatingCapacityC', { valueAsNumber: true })}
          />
          <p className="mt-1 text-xs text-muted">
            How much colder than the room&apos;s min the outside air may be.
          </p>
        </div>
        <div>
          <Field
            label="Dehumidify capacity (%)"
            {...n}
            error={errors.dehumidifyCapacityPct?.message}
            {...register('dehumidifyCapacityPct', { valueAsNumber: true })}
          />
          <p className="mt-1 text-xs text-muted">
            How much wetter than the room&apos;s max humidity the outside air may be.
          </p>
        </div>
      </fieldset>

      {!editing && (
        <fieldset className="grid gap-3 sm:grid-cols-2">
          <legend className="label-caps mb-2 text-xs text-muted">First requirement</legend>
          <Field
            label="Min temperature (°C)"
            {...n}
            error={errors.minTempC?.message}
            {...register('minTempC', { valueAsNumber: true })}
          />
          <Field
            label="Max temperature (°C)"
            {...n}
            error={errors.maxTempC?.message}
            {...register('maxTempC', { valueAsNumber: true })}
          />
          <Field
            label="Min humidity (%)"
            {...n}
            error={errors.minHumidityPct?.message}
            {...register('minHumidityPct', { valueAsNumber: true })}
          />
          <Field
            label="Max humidity (%)"
            {...n}
            error={errors.maxHumidityPct?.message}
            {...register('maxHumidityPct', { valueAsNumber: true })}
          />
          <p className="num text-sm sm:col-span-2" aria-live="polite">
            {heatPreview !== undefined
              ? `Heat limit preview: ${heatPreview}°C outside = max ${Number(max)}°C + cooling ${Number(cooling)}°C (before any product makes it stricter).`
              : 'Enter max temperature and cooling capacity to see the heat limit.'}
          </p>
        </fieldset>
      )}
    </FormDialog>
  );
}
