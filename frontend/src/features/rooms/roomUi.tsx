import type { RoomStatus } from '../../api/types';
import { Badge, type BadgeTone } from '../../components/ui/Badge';

const STATUS_TONE: Record<RoomStatus, BadgeTone> = {
  Active: 'ok',
  Maintenance: 'warning',
  Offline: 'stale',
};

export function RoomStatusBadge({ status, isActive = true }: { status: RoomStatus; isActive?: boolean }) {
  if (!isActive) return <Badge tone="stale">Deactivated</Badge>;
  return <Badge tone={STATUS_TONE[status]}>{status}</Badge>;
}
