import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link } from 'react-router';
import { z } from 'zod';
import { isApiError } from '../../api/errors';
import { useDeactivateProduct, useProducts, useSaveProduct } from '../../api/queries/products';
import type { Product } from '../../api/types';
import { useAuth } from '../../auth/useAuth';
import { Badge } from '../../components/ui/Badge';
import { DataTable, type Column } from '../../components/ui/DataTable';
import { ConfirmDialog, FormDialog } from '../../components/ui/Dialog';
import { EmptyState } from '../../components/ui/EmptyState';
import { Field } from '../../components/ui/Field';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Pagination } from '../../components/ui/Pagination';
import { applyClientTable, nextSort, sortProps } from '../../lib/clientTable';
import { applyServerErrors, num } from '../../lib/forms';
import { useOnOpen } from '../../lib/useOnOpen';
import { useUrlState } from '../../lib/useUrlState';
import { qty, rangeC, rangeP } from '../rooms/roomFormat';
import { RowButton, TableToolbar } from './TableToolbar';
import { TABLE_DEFAULTS } from './tableDefaults';

/** /master-data/products: products, the range each needs, and the rooms that hold it now. */
export function ProductsTab() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('Administrator');
  const list = useProducts(isAdmin);
  const [url, set] = useUrlState(TABLE_DEFAULTS);
  const [editing, setEditing] = useState<Product | 'new' | null>(null);
  const [deactivating, setDeactivating] = useState<Product | null>(null);
  const [deactivateError, setDeactivateError] = useState<string>();
  const deactivate = useDeactivateProduct();

  const table = applyClientTable(
    list.data,
    url,
    (p) => `${p.name} ${p.unit}`,
    (p, key) => (key === 'min' ? p.minTempC : key === 'held' ? p.heldIn.length : p.name),
  );

  const columns: Column<Product>[] = [
    {
      key: 'name',
      header: 'Product',
      sortValue: 'name',
      cell: (p) => <span className="font-semibold">{p.name}</span>,
    },
    { key: 'unit', header: 'Unit', cell: (p) => p.unit },
    {
      key: 'min',
      header: 'Temperature',
      sortValue: 'min',
      cell: (p) => <span className="num">{rangeC(p.minTempC, p.maxTempC)}</span>,
    },
    {
      key: 'humidity',
      header: 'Humidity',
      cell: (p) => <span className="num">{rangeP(p.minHumidityPct, p.maxHumidityPct)}</span>,
    },
    {
      key: 'held',
      header: 'Held in',
      sortValue: 'held',
      cell: (p) =>
        p.heldIn.length === 0 ? (
          <span className="text-muted">Not in stock</span>
        ) : (
          <ul className="flex flex-col gap-0.5 text-xs">
            {p.heldIn.map((h) => (
              <li key={h.roomId}>
                <Link
                  to={`/rooms/${h.roomId}`}
                  className="hover:text-accent"
                  onClick={(e) => e.stopPropagation()}
                >
                  {h.roomCode}
                </Link>{' '}
                <span className="num text-muted">
                  {qty(h.quantity)} {p.unit}
                </span>
              </li>
            ))}
          </ul>
        ),
    },
    {
      key: 'status',
      header: 'Status',
      cell: (p) => (p.isActive ? <Badge tone="ok">Active</Badge> : <Badge tone="stale">Deactivated</Badge>),
    },
    ...(isAdmin
      ? [
          {
            key: 'actions',
            header: 'Actions',
            cell: (p: Product) => (
              <div className="flex flex-wrap">
                <RowButton label={`Edit ${p.name}`} onClick={() => setEditing(p)}>
                  {p.isActive ? 'Edit' : 'Reactivate'}
                </RowButton>
                {p.isActive && (
                  <RowButton label={`Deactivate ${p.name}`} danger onClick={() => setDeactivating(p)}>
                    Deactivate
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
        searchLabel="Search products"
        q={url.q}
        onSearch={(q) => set({ q, page: '1' }, { replace: true })}
        newLabel="New product"
        onNew={() => setEditing('new')}
      />
      <DataTable
        caption="Products"
        columns={columns}
        rows={table.rows}
        getRowId={(p) => p.id}
        loading={list.isPending}
        error={list.error}
        onRetry={() => void list.refetch()}
        {...sortProps(url.sort)}
        onSortChange={(key) => set({ sort: nextSort(url.sort, key), page: '1' })}
        empty={<EmptyState title={url.q ? 'No product matches' : 'No products yet'} />}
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

      <ProductFormDialog
        product={editing === 'new' ? undefined : (editing ?? undefined)}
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
          It can no longer be received into a room. Its movement history is kept. A product that is still in
          stock somewhere cannot be deactivated: take it out first.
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

/** Same rules as ProductRequestValidator (the API checks them again). */
const productSchema = z
  .object({
    name: z.string().trim().min(1, 'Name is required.').max(100, 'At most 100 characters.'),
    unit: z.string().trim().min(1, 'Unit is required, e.g. kg.').max(20, 'At most 20 characters.'),
    minTempC: num('Min temperature').refine((v) => v >= -60 && v <= 60, 'Between -60 and 60 °C.'),
    maxTempC: num('Max temperature').refine((v) => v >= -60 && v <= 60, 'Between -60 and 60 °C.'),
    minHumidityPct: num('Min humidity').refine((v) => v >= 0 && v <= 100, 'Between 0 and 100 %.'),
    maxHumidityPct: num('Max humidity').refine((v) => v >= 0 && v <= 100, 'Between 0 and 100 %.'),
  })
  .refine((v) => v.maxTempC > v.minTempC, {
    path: ['maxTempC'],
    message: 'Max temperature must be above min temperature.',
  })
  .refine((v) => v.maxHumidityPct > v.minHumidityPct, {
    path: ['maxHumidityPct'],
    message: 'Max humidity must be above min humidity.',
  });
type ProductForm = z.infer<typeof productSchema>;

function ProductFormDialog({
  product,
  open,
  onClose,
}: {
  product?: Product;
  open: boolean;
  onClose: () => void;
}) {
  const editing = product !== undefined;
  const reactivating = editing && !product.isActive;
  const mutation = useSaveProduct(product?.id);
  const [formError, setFormError] = useState<string>();
  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isDirty },
  } = useForm<ProductForm>({ resolver: zodResolver(productSchema) });

  useOnOpen(open, () => {
    setFormError(undefined);
    reset({
      name: product?.name ?? '',
      unit: product?.unit ?? '',
      minTempC: product?.minTempC ?? Number.NaN,
      maxTempC: product?.maxTempC ?? Number.NaN,
      minHumidityPct: product?.minHumidityPct ?? 0,
      maxHumidityPct: product?.maxHumidityPct ?? 100,
    });
  });

  const submit = handleSubmit(async (form) => {
    setFormError(undefined);
    try {
      await mutation.mutateAsync(editing ? { ...form, isActive: true } : form);
      onClose();
    } catch (error) {
      setFormError(
        applyServerErrors(error, setError, [
          'name',
          'unit',
          'minTempC',
          'maxTempC',
          'minHumidityPct',
          'maxHumidityPct',
        ]),
      );
    }
  });

  const n = { type: 'number', step: 'any', inputMode: 'decimal' as const };
  return (
    <FormDialog
      open={open}
      title={reactivating ? `Reactivate ${product.name}` : editing ? `Edit ${product.name}` : 'New product'}
      description="Rooms holding this product use the strictest of their own requirement and the ranges of their products."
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
        <Field label="Unit" placeholder="kg, litre, box" error={errors.unit?.message} {...register('unit')} />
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
      </div>
    </FormDialog>
  );
}
