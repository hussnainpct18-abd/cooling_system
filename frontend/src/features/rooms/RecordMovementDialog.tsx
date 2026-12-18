import { zodResolver } from '@hookform/resolvers/zod';
import { AlertTriangle, ArrowRight } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { isApiError } from '../../api/errors';
import { useProducts } from '../../api/queries/products';
import { useRecordMovement, useRoomConditions, useRoomStock } from '../../api/queries/rooms';
import type { Room, RoomConditions, StockDirection } from '../../api/types';
import { FormDialog } from '../../components/ui/Dialog';
import { Field } from '../../components/ui/Field';
import { PillTabs } from '../../components/ui/PillTabs';
import { Select } from '../../components/ui/Select';
import { Spinner } from '../../components/ui/Spinner';
import { applyServerErrors } from '../../lib/forms';
import { useOnOpen } from '../../lib/useOnOpen';
import { c, pct, qty } from './roomFormat';
import { movementSchema, REFERENCE_MAX, type MovementForm } from './roomSchemas';

const EMPTY: MovementForm = { direction: 'In', productId: 0, quantity: Number.NaN, reference: '' };

/**
 * Record a stock movement IN or OUT (any role, in a room the user may see).
 * - IN: any active product; before saving, a preview from GET /conditions?withProductId shows whether the
 *   product makes the room stricter or creates a conflict.
 * - OUT: only products in the room; the available quantity is shown and more is refused.
 * On success: toast, and the stock, history, room list and alert queries are refreshed (useRecordMovement).
 */
export function RecordMovementDialog({
  room,
  current,
  open,
  onClose,
  initialDirection = 'In',
}: {
  room: Room;
  current: RoomConditions | undefined;
  open: boolean;
  onClose: () => void;
  initialDirection?: StockDirection;
}) {
  const products = useProducts(false);
  const stock = useRoomStock(room.id);
  const mutation = useRecordMovement(room.id);
  const [formError, setFormError] = useState<string>();
  const [direction, setDirection] = useState<StockDirection>(initialDirection);
  const [productId, setProductId] = useState(0);

  const stockLine = stock.data?.items.find((s) => s.productId === productId);
  const available = direction === 'Out' ? (stockLine?.quantity ?? 0) : undefined;
  const unit = stockLine?.unit ?? products.data?.find((p) => p.id === productId)?.unit ?? '';
  const schema = useMemo(() => movementSchema(available, unit), [available, unit]);

  const {
    control,
    register,
    handleSubmit,
    reset,
    setError,
    setValue,
    formState: { errors, isDirty },
  } = useForm<MovementForm>({ resolver: zodResolver(schema), defaultValues: EMPTY });

  useOnOpen(open, () => {
    reset({ ...EMPTY, direction: initialDirection });
    setDirection(initialDirection);
    setProductId(0);
    setFormError(undefined);
  });

  const preview = useRoomConditions(
    room.id,
    productId || undefined,
    open && direction === 'In' && productId > 0,
  );

  const options =
    direction === 'In'
      ? (products.data ?? []).map((p) => ({ value: String(p.id), label: `${p.name} (${p.unit})` }))
      : (stock.data?.items ?? []).map((s) => ({
          value: String(s.productId),
          label: `${s.productName} (${qty(s.quantity)} ${s.unit} in stock)`,
        }));

  const submit = handleSubmit(async (form) => {
    setFormError(undefined);
    try {
      await mutation.mutateAsync({
        productId: form.productId,
        direction: form.direction,
        quantity: form.quantity,
        reference: form.reference || null,
      });
      onClose();
    } catch (error) {
      if (isApiError(error) && error.status === 422 && form.direction === 'Out') {
        // Someone else took stock out in the meantime: refresh the numbers and say so under the field.
        setError('quantity', { message: error.userMessage });
        void stock.refetch();
        return;
      }
      setFormError(applyServerErrors(error, setError, ['productId', 'quantity', 'reference', 'direction']));
    }
  });

  const hasPreview = direction === 'In' && productId > 0;
  const blockedIn = direction === 'In' && room.status !== 'Active';

  return (
    <FormDialog
      open={open}
      title={`Record movement · ${room.code}`}
      description="Stock is never edited directly. Each movement is saved for good; a mistake is corrected with a movement the other way."
      submitLabel={
        hasPreview && preview.data && preview.data.conflicts.length > 0 ? 'Record anyway' : 'Record'
      }
      busy={mutation.isPending}
      onCancel={onClose}
      onSubmit={(e) => void submit(e)}
      error={
        formError ?? (blockedIn ? `${room.code} is ${room.status}: it cannot receive stock.` : undefined)
      }
      dirty={isDirty}
    >
      <Controller
        control={control}
        name="direction"
        render={({ field }) => (
          <PillTabs<StockDirection>
            label="Direction"
            tabs={[
              { value: 'In', label: 'In (receive)' },
              { value: 'Out', label: 'Out (take out)' },
            ]}
            value={field.value}
            onChange={(value) => {
              field.onChange(value);
              setDirection(value);
              setProductId(0);
              setValue('productId', 0, { shouldDirty: true });
            }}
          />
        )}
      />

      <Controller
        control={control}
        name="productId"
        render={({ field }) => (
          <div>
            <Select
              label="Product"
              value={field.value ? String(field.value) : ''}
              placeholder={
                direction === 'Out' && options.length === 0 ? 'Nothing in stock' : 'Choose a product'
              }
              options={options}
              onChange={(value) => {
                field.onChange(Number(value));
                setProductId(Number(value));
              }}
            />
            {errors.productId && <p className="mt-1 text-sm text-critical">{errors.productId.message}</p>}
          </div>
        )}
      />

      <Field
        label={
          direction === 'Out' && stockLine
            ? `Quantity (${qty(stockLine.quantity)} ${unit} available)`
            : `Quantity${unit ? ` (${unit})` : ''}`
        }
        type="number"
        inputMode="decimal"
        step="any"
        min={0}
        error={errors.quantity?.message}
        {...register('quantity', { valueAsNumber: true })}
      />

      <Field
        label="Reference (optional)"
        placeholder="Delivery note, order number…"
        maxLength={REFERENCE_MAX}
        error={errors.reference?.message}
        {...register('reference')}
      />

      {hasPreview && <PreviewBox preview={preview.data} current={current} loading={preview.isFetching} />}
    </FormDialog>
  );
}

/** What the room would look like with this product in it, compared with now. Both sides come from the API. */
function PreviewBox({
  preview,
  current,
  loading,
}: {
  preview: RoomConditions | undefined;
  current: RoomConditions | undefined;
  loading: boolean;
}) {
  if (!preview || !current) {
    return (
      <p className="flex items-center gap-2 text-sm text-muted">
        {loading && <Spinner />} Checking the effect on the room…
      </p>
    );
  }

  if (preview.conflicts.length > 0) {
    return (
      <div role="alert" className="rounded-control border border-critical/60 bg-critical/15 p-3 text-sm">
        <p className="flex items-center gap-2 font-semibold text-critical">
          <AlertTriangle size={16} aria-hidden="true" /> This creates a conflict
        </p>
        <ul className="mt-1 list-disc pl-5">
          {preview.conflicts.map((x) => (
            <li key={x.measure}>{x.message}</li>
          ))}
        </ul>
        <p className="mt-1 text-xs text-muted">
          The rule engine will raise a Critical "requirement conflict" alert.
        </p>
      </div>
    );
  }

  const changes = [
    { label: 'Min temperature', from: current.minTemp.value, to: preview.minTemp.value, f: c },
    { label: 'Max temperature', from: current.maxTemp.value, to: preview.maxTemp.value, f: c },
    { label: 'Min humidity', from: current.minHumidity.value, to: preview.minHumidity.value, f: pct },
    { label: 'Max humidity', from: current.maxHumidity.value, to: preview.maxHumidity.value, f: pct },
    { label: 'Heat limit', from: current.heatLimitC, to: preview.heatLimitC, f: c },
    { label: 'Cold limit', from: current.coldLimitC, to: preview.coldLimitC, f: c },
  ].filter((x) => x.from !== x.to);

  if (changes.length === 0) {
    return (
      <p className="text-sm text-muted">No change: the room&apos;s range already covers this product.</p>
    );
  }
  return (
    <div className="rounded-control border border-warning/50 bg-warning/10 p-3 text-sm">
      <p className="font-semibold">This makes the room stricter</p>
      <ul className="num mt-1 flex flex-col gap-0.5">
        {changes.map((x) => (
          <li key={x.label} className="flex items-center gap-1.5">
            {x.label}: {x.f(x.from)} <ArrowRight size={12} aria-hidden="true" /> {x.f(x.to)}
          </li>
        ))}
      </ul>
    </div>
  );
}
