import type { RoomStatus } from '../../api/types';

/** Labels and number formatting shared by the room screens. Display only: every value comes from the API. */

/** What the backend does for each status (shown in the Change status dialog). */
export const STATUS_EXPLANATION: Record<RoomStatus, string> = {
  Active: 'The rule engine checks this room again on its next run, and the room can receive stock.',
  Maintenance:
    'The rule engine stops checking this room. Its open alerts are resolved with the reason "Room taken out of service". Stock can still be taken out, but nothing can be put in.',
  Offline:
    'The rule engine stops checking this room. Its open alerts are resolved with the reason "Room taken out of service". Stock can still be taken out, but nothing can be put in.',
};

export const ROOM_STATUSES: RoomStatus[] = ['Active', 'Maintenance', 'Offline'];

/** 8 -> "8°C", -18.5 -> "-18.5°C" (no trailing zeros from DECIMAL columns). */
export function c(value: number | null | undefined): string {
  return value === null || value === undefined ? '—' : `${Number(value)}°C`;
}

export function pct(value: number | null | undefined): string {
  return value === null || value === undefined ? '—' : `${Number(value)}%`;
}

/** "2 to 8°C" */
export function rangeC(min: number, max: number): string {
  return `${Number(min)} to ${Number(max)}°C`;
}

/** "0 to 85% RH" */
export function rangeP(min: number, max: number): string {
  return `${Number(min)} to ${Number(max)}% RH`;
}

/** 70.000 -> "70", 2.5 -> "2.5" */
export function qty(value: number): string {
  return String(Number(value));
}
