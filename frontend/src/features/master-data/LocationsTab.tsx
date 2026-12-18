import { zodResolver } from '@hookform/resolvers/zod';
import { useMemo, useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { isApiError } from '../../api/errors';
import {
  useAllLocations,
  useDeactivateLocation,
  useLocations,
  useSaveLocation,
} from '../../api/queries/locations';
import type { LocationResponse } from '../../api/types';
import { useAuth } from '../../auth/useAuth';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { ConfirmDialog, FormDialog } from '../../components/ui/Dialog';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Pagination } from '../../components/ui/Pagination';
import { Select } from '../../components/ui/Select';
import { applyClientTable, nextSort, sortProps } from '../../lib/clientTable';
import { applyServerErrors, num } from '../../lib/forms';
import { useOnOpen } from '../../lib/useOnOpen';
import { useUrlState } from '../../lib/useUrlState';
import { PointPreview } from './PointPreview';
import { RowButton, TableToolbar } from './TableToolbar';
import { TABLE_DEFAULTS } from './tableDefaults';

/** /master-data: locations (cities). Administrators also see deactivated ones and can reactivate them. */
export function LocationsTab() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('Administrator');
  const active = useLocations();
  const all = useAllLocations(isAdmin);
  const list = isAdmin ? all : active;
  const [url, set] = useUrlState(TABLE_DEFAULTS);
  const [editing, setEditing] = useState<LocationResponse | 'new' | null>(null);
  const [deactivating, setDeactivating] = useState<LocationResponse | null>(null);
  const deactivate = useDeactivateLocation();
  const [deactivateError, setDeactivateError] = useState<string>();

  const table = applyClientTable(
    list.data,
    url,
    (l) => `${l.name} ${l.countryCode} ${l.timeZone}`,
    (l, key) => (key === 'country' ? l.countryCode : key === 'zone' ? l.timeZone : l.name),
  );

  const columns: Column<LocationResponse>[] = [
    {
      key: 'name',
      header: 'Name',
      sortValue: 'name',
      cell: (l) => <span className="font-semibold">{l.name}</span>,
    },
    { key: 'country', header: 'Country', sortValue: 'country', cell: (l) => l.countryCode },
    {
      key: 'point',
      header: 'Lat, lon',
      cell: (l) => (
        <span className="num text-xs">
          {Number(l.latitude).toFixed(4)}, {Number(l.longitude).toFixed(4)}
        </span>
      ),
    },
    { key: 'zone', header: 'Time zone', sortValue: 'zone', cell: (l) => l.timeZone },
    {
      key: 'status',
      header: 'Status',
      cell: (l) => (l.isActive ? <Badge tone="ok">Active</Badge> : <Badge tone="stale">Deactivated</Badge>),
    },
    ...(isAdmin
      ? [
          {
            key: 'actions',
            header: 'Actions',
            cell: (l: LocationResponse) => (
              <div className="flex flex-wrap">
                <RowButton label={`Edit ${l.name}`} onClick={() => setEditing(l)}>
                  Edit
                </RowButton>
                {l.isActive ? (
                  <RowButton label={`Deactivate ${l.name}`} danger onClick={() => setDeactivating(l)}>
                    Deactivate
                  </RowButton>
                ) : (
                  <RowButton label={`Reactivate ${l.name}`} onClick={() => setEditing(l)}>
                    Reactivate
                  </RowButton>
                )}
              </div>
            ),
          },
        ]
      : []),
  ];

  return (
    <GlassPanel className="p-3">
      <TableToolbar
        searchLabel="Search locations"
        q={url.q}
        onSearch={(q) => set({ q, page: '1' }, { replace: true })}
        newLabel="New location"
        onNew={() => setEditing('new')}
      />
      <DataTable
        caption="Locations"
        columns={columns}
        rows={table.rows}
        getRowId={(l) => l.id}
        loading={list.isPending}
        error={list.error}
        onRetry={() => void list.refetch()}
        {...sortProps(url.sort)}
        onSortChange={(key) => set({ sort: nextSort(url.sort, key), page: '1' })}
        empty={<EmptyState title={url.q ? 'No location matches' : 'No locations yet'} />}
      />
      {table.total > 25 && (
        <Pagination
          className="mt-3"
          page={table.page}
          pageSize={table.pageSize}
          total={table.total}
          onPageChange={(page) => set({ page: String(page) })}
          onPageSizeChange={(size) => set({ pageSize: String(size), page: '1' })}
        />
      )}

      <LocationFormDialog
        location={editing === 'new' ? undefined : (editing ?? undefined)}
        open={editing !== null}
        onClose={() => setEditing(null)}
      />
      <ConfirmDialog
        open={deactivating !== null}
        title={`Deactivate ${deactivating?.name ?? ''}?`}
        confirmLabel="Deactivate"
        busy={deactivate.isPending}
        onCancel={() => {
          setDeactivating(null);
          setDeactivateError(undefined);
        }}
        onConfirm={() =>
          deactivating &&
          deactivate.mutate(deactivating, {
            onSuccess: () => setDeactivating(null),
            onError: (e) => setDeactivateError(isApiError(e) ? e.userMessage : 'Could not deactivate.'),
          })
        }
      >
        <p>
          The location is hidden from lists and no longer fetched. Its history (weather, alerts) is kept and
          it can be reactivated later. A location that still has active rooms cannot be deactivated.
        </p>
        {deactivateError && (
          <p role="alert" className="mt-2 text-critical">
            {deactivateError}
          </p>
        )}
      </ConfirmDialog>
    </GlassPanel>
  );
}

/** Every IANA zone the browser knows (Intl), e.g. "Asia/Karachi". */
function timeZones(): string[] {
  try {
    return Intl.supportedValuesOf('timeZone');
  } catch {
    return ['Asia/Karachi', 'UTC'];
  }
}

const locationSchema = z.object({
  name: z.string().trim().min(1, 'Name is required.').max(100, 'At most 100 characters.'),
  countryCode: z
    .string()
    .trim()
    .regex(/^[A-Za-z]{2}$/, "Country code must be exactly 2 letters, e.g. 'PK'."),
  latitude: num('Latitude').refine((v) => v >= -90 && v <= 90, 'Latitude: between -90 and 90.'),
  longitude: num('Longitude').refine((v) => v >= -180 && v <= 180, 'Longitude: between -180 and 180.'),
  timeZone: z.string().min(1, 'Choose a time zone.'),
});
type LocationForm = z.infer<typeof locationSchema>;

function LocationFormDialog({
  location,
  open,
  onClose,
}: {
  location?: LocationResponse;
  open: boolean;
  onClose: () => void;
}) {
  const editing = location !== undefined;
  const reactivating = editing && !location.isActive;
  const mutation = useSaveLocation(location?.id);
  const zones = useMemo(timeZones, []);
  const [formError, setFormError] = useState<string>();
  const {
    register,
    handleSubmit,
    reset,
    setError,
    watch,
    setValue,
    formState: { errors, isDirty },
  } = useForm<LocationForm>({ resolver: zodResolver(locationSchema) });

  useOnOpen(open, () => {
    setFormError(undefined);
    reset({
      name: location?.name ?? '',
      countryCode: location?.countryCode ?? 'PK',
      latitude: location ? Number(location.latitude) : Number.NaN,
      longitude: location ? Number(location.longitude) : Number.NaN,
      timeZone: location?.timeZone ?? 'Asia/Karachi',
    });
  });

  const submit = handleSubmit(async (form) => {
    setFormError(undefined);
    try {
      const body = { ...form, countryCode: form.countryCode.toUpperCase() };
      await mutation.mutateAsync(editing ? { ...body, isActive: true } : body);
      onClose();
    } catch (error) {
      setFormError(
        applyServerErrors(error, setError, ['name', 'countryCode', 'latitude', 'longitude', 'timeZone']),
      );
    }
  });

  const n = { type: 'number', step: 'any', inputMode: 'decimal' as const };
  return (
    <FormDialog
      open={open}
      title={
        reactivating ? `Reactivate ${location.name}` : editing ? `Edit ${location.name}` : 'New location'
      }
      description={
        reactivating
          ? 'Check the details, then save to make the location active again.'
          : 'Weather is fetched for this point. Times are shown in its time zone.'
      }
      submitLabel={reactivating ? 'Reactivate' : editing ? 'Save' : 'Create'}
      busy={mutation.isPending}
      onCancel={onClose}
      onSubmit={(e) => void submit(e)}
      error={formError}
      dirty={isDirty}
      wide
    >
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Name" error={errors.name?.message} {...register('name')} />
        <Field
          label="Country code"
          maxLength={2}
          error={errors.countryCode?.message}
          {...register('countryCode')}
        />
        <Field
          label="Latitude"
          {...n}
          error={errors.latitude?.message}
          {...register('latitude', { valueAsNumber: true })}
        />
        <Field
          label="Longitude"
          {...n}
          error={errors.longitude?.message}
          {...register('longitude', { valueAsNumber: true })}
        />
        <div className="sm:col-span-2">
          <Select
            label="Time zone"
            value={watch('timeZone') ?? ''}
            options={zones.map((z) => ({ value: z, label: z }))}
            onChange={(v) => setValue('timeZone', v, { shouldDirty: true, shouldValidate: true })}
          />
          {errors.timeZone && <p className="mt-1 text-sm text-critical">{errors.timeZone.message}</p>}
        </div>
      </div>
      <PointPreview latitude={watch('latitude')} longitude={watch('longitude')} />
    </FormDialog>
  );
}
