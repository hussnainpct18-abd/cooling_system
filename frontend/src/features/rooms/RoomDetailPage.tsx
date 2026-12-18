import { ArrowLeft, History, Pencil, Plus, Power } from 'lucide-react';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { isApiError } from '../../api/errors';
import { useProducts } from '../../api/queries/products';
import { useRoom, useRoomConditions } from '../../api/queries/rooms';
import { RequireRole } from '../../auth/RequireRole';
import { ErrorState } from '../../components/ui/ErrorState';
import { AccentButton, GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { Skeleton } from '../../components/ui/Skeleton';
import { useUrlState } from '../../lib/useUrlState';
import { ForbiddenPage } from '../placeholders/ForbiddenPage';
import { NotFoundPage } from '../placeholders/NotFoundPage';
import { ChangeStatusDialog } from './ChangeStatusDialog';
import { ConditionsPanels } from './ConditionsPanels';
import { MovementHistory } from './MovementHistory';
import { MOVEMENT_URL_DEFAULTS } from './movementParams';
import { RecordMovementDialog } from './RecordMovementDialog';
import { RequirementSheet } from './RequirementSheet';
import { RoomFormDialog } from './RoomFormDialog';
import { RoomStatusBadge } from './roomUi';
import { StockPanel } from './StockPanel';

const DEFAULTS = { ...MOVEMENT_URL_DEFAULTS, asOf: '', history: '' };

/**
 * /rooms/:id: one room. Header with the admin actions, the three condition panels, current stock (or as
 * of a past time), movement history and the record-movement form. The "as of" time, movement filters
 * and the open requirement sheet are in the URL.
 */
export function RoomDetailPage() {
  const id = Number(useParams().id);
  const [url, set] = useUrlState(DEFAULTS);
  const room = useRoom(id);
  const conditions = useRoomConditions(id, undefined, room.isSuccess);
  const products = useProducts(false);
  const [dialog, setDialog] = useState<'edit' | 'status' | 'in' | 'out' | null>(null);

  if (!Number.isInteger(id) || id <= 0) return <NotFoundPage />;
  if (room.error && isApiError(room.error) && room.error.status === 404) return <NotFoundPage />;
  if (room.error && isApiError(room.error) && room.error.status === 403)
    return <ForbiddenPage message={room.error.userMessage} />;
  if (room.error && !room.data)
    return (
      <div className="p-4">
        <ErrorState error={room.error} onRetry={() => void room.refetch()} />
      </div>
    );
  if (!room.data)
    return (
      <div className="flex flex-col gap-3 p-5" aria-busy="true">
        <Skeleton className="h-8 w-64" />
        <Skeleton className="h-40 w-full" />
      </div>
    );

  const r = room.data;
  const canReceive = r.isActive && r.status === 'Active';

  return (
    <div className="h-full overflow-y-auto px-3 pb-6 pt-3 md:px-5">
      <Link
        to="/rooms"
        className="inline-flex min-h-11 items-center gap-1 text-sm text-muted hover:text-text"
      >
        <ArrowLeft size={16} aria-hidden="true" /> All rooms
      </Link>

      <GlassPanel strong className="mb-3 flex flex-wrap items-center justify-between gap-3 p-4">
        <div>
          <h2 className="label-caps flex flex-wrap items-center gap-2 text-xl">
            {r.code} · {r.name} <RoomStatusBadge status={r.status} isActive={r.isActive} />
          </h2>
          <p className="text-sm text-muted">
            {r.locationName}
            {r.storageCapacity ? ` · capacity ${Number(r.storageCapacity)} ${r.capacityUnit ?? ''}` : ''}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <GlassButton icon={<History size={16} aria-hidden="true" />} onClick={() => set({ history: '1' })}>
            Requirement history
          </GlassButton>
          <RequireRole roles={['Administrator']}>
            <GlassButton icon={<Pencil size={16} aria-hidden="true" />} onClick={() => setDialog('edit')}>
              Edit room
            </GlassButton>
            <GlassButton
              icon={<Power size={16} aria-hidden="true" />}
              onClick={() => setDialog('status')}
              disabled={!r.isActive}
            >
              Change status
            </GlassButton>
          </RequireRole>
        </div>
      </GlassPanel>

      <ConditionsPanels
        room={r}
        conditions={conditions.data}
        isPending={conditions.isPending}
        error={conditions.error}
        onRetry={() => void conditions.refetch()}
      />

      <div className="mt-3 flex flex-wrap gap-2">
        <AccentButton
          icon={<Plus size={16} aria-hidden="true" />}
          onClick={() => setDialog('in')}
          disabled={!canReceive}
          title={
            canReceive
              ? undefined
              : `${r.code} is ${r.isActive ? r.status : 'deactivated'}: it cannot receive stock.`
          }
        >
          Record movement
        </AccentButton>
        {!canReceive && r.isActive && (
          <GlassButton onClick={() => setDialog('out')}>Take stock out</GlassButton>
        )}
      </div>

      <div className="mt-3 flex flex-col gap-3">
        <StockPanel room={r} asOf={url.asOf} onAsOfChange={(asOf) => set({ asOf }, { replace: true })} />
        <MovementHistory room={r} products={products.data} url={url} set={set} />
      </div>

      <RecordMovementDialog
        room={r}
        current={conditions.data}
        open={dialog === 'in' || dialog === 'out'}
        initialDirection={dialog === 'out' ? 'Out' : 'In'}
        onClose={() => setDialog(null)}
      />
      <RequirementSheet room={r} open={url.history === '1'} onClose={() => set({ history: '' })} />
      <RoomFormDialog room={r} open={dialog === 'edit'} onClose={() => setDialog(null)} />
      <ChangeStatusDialog room={r} open={dialog === 'status'} onClose={() => setDialog(null)} />
    </div>
  );
}
