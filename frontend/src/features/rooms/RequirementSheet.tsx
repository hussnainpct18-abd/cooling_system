import { CalendarClock, CheckCircle2, History, Plus } from 'lucide-react';
import { useState } from 'react';
import { useRoomRequirements } from '../../api/queries/rooms';
import type { Requirement, RequirementPeriod, Room } from '../../api/types';
import { RequireRole } from '../../auth/RequireRole';
import { Badge, type BadgeTone } from '../../components/ui/Badge';
import { EmptyState } from '../../components/ui/EmptyState';
import { ErrorState } from '../../components/ui/ErrorState';
import { AccentButton } from '../../components/ui/GlassButton';
import { Sheet } from '../../components/ui/Sheet';
import { Skeleton } from '../../components/ui/Skeleton';
import { Timeline } from '../../components/ui/Timeline';
import { formatStamp } from '../../lib/time';
import { AddRequirementDialog } from './AddRequirementDialog';
import { rangeC, rangeP } from './roomFormat';

const PERIOD: Record<
  RequirementPeriod,
  { tone: BadgeTone; label: string; timeline: 'ok' | 'warning' | 'neutral' }
> = {
  Upcoming: { tone: 'accent', label: 'Upcoming', timeline: 'warning' },
  Current: { tone: 'ok', label: 'Current', timeline: 'ok' },
  Past: { tone: 'neutral', label: 'Past', timeline: 'neutral' },
};

/**
 * The room's requirement history (newest first). A change is always a NEW row with its own start time,
 * so this list shows exactly which requirement applied at any moment.
 */
export function RequirementSheet({
  room,
  open,
  onClose,
}: {
  room: Room;
  open: boolean;
  onClose: () => void;
}) {
  const history = useRoomRequirements(room.id, open);
  const [adding, setAdding] = useState(false);
  const current = history.data?.find((r) => r.period === 'Current');

  return (
    <>
      <Sheet
        open={open && !adding}
        onClose={onClose}
        title="Requirement history"
        subtitle={`${room.code} · ${room.name}`}
      >
        <RequireRole roles={['Administrator']}>
          <AccentButton
            icon={<Plus size={16} aria-hidden="true" />}
            className="mb-4 w-full"
            onClick={() => setAdding(true)}
          >
            Add new requirement
          </AccentButton>
        </RequireRole>
        {history.error && !history.data ? (
          <ErrorState error={history.error} onRetry={() => void history.refetch()} />
        ) : !history.data ? (
          <div className="flex flex-col gap-3" aria-busy="true">
            <Skeleton className="h-12 w-full" />
            <Skeleton className="h-12 w-full" />
          </div>
        ) : history.data.length === 0 ? (
          <EmptyState title="No requirement yet" />
        ) : (
          <Timeline
            label={`Requirement history of ${room.code}`}
            items={history.data.map((r) => toItem(r, room.timeZone))}
          />
        )}
      </Sheet>
      <AddRequirementDialog room={room} current={current} open={adding} onClose={() => setAdding(false)} />
    </>
  );
}

function toItem(r: Requirement, timeZone: string) {
  const period = PERIOD[r.period];
  return {
    id: r.id,
    tone: period.timeline,
    icon:
      r.period === 'Upcoming' ? (
        <CalendarClock size={16} />
      ) : r.period === 'Current' ? (
        <CheckCircle2 size={16} />
      ) : (
        <History size={16} />
      ),
    title: `${rangeC(r.minTempC, r.maxTempC)} · ${rangeP(r.minHumidityPct, r.maxHumidityPct)}`,
    time: (
      <>
        <Badge tone={period.tone} className="mr-2">
          {period.label}
        </Badge>
        from {formatStamp(r.effectiveFromUtc, timeZone)}
      </>
    ),
    actor: r.createdByName ?? 'set up by migration',
  };
}
