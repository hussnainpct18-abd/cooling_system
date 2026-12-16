import type { UserRole } from '../api/types';

export const ROLE_LABELS: Record<UserRole, string> = {
  RoomOperator: 'Room operator',
  RegionalManager: 'Regional manager',
  Administrator: 'Administrator',
};
