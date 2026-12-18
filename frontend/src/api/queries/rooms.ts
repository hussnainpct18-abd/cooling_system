import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type {
  ChangeRoomStatusRequest,
  CreateRequirementRequest,
  CreateRoomRequest,
  RecordMovementRequest,
  RecordMovementResponse,
  Requirement,
  Room,
  RoomConditions,
  RoomStatus,
  RoomStatusChange,
  RoomStock,
  StockDirection,
  StockMovementPage,
  UpdateRoomRequest,
} from '../types';

/** Builds "?a=1&b=x" from the defined values only. */
function query(params: Record<string, string | number | boolean | undefined>): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') search.set(key, String(value));
  }
  const text = search.toString();
  return text ? `?${text}` : '';
}

/**
 * GET /api/rooms[?locationId=]: rooms ordered by code (filter dropdowns, chart heat limits, the alerts map
 * layer). Default freshness (30 s), because the open-alert counts change.
 */
export function useRooms(locationId?: number) {
  return useQuery({
    queryKey: queryKeys.rooms(locationId),
    queryFn: ({ signal }) => apiFetch<Room[]>(`/api/rooms${query({ locationId })}`, { signal }),
  });
}

export interface RoomListParams {
  locationId?: number;
  status?: RoomStatus;
  search?: string;
  includeInactive?: boolean;
}

/** GET /api/rooms with filters. A Room operator only gets their assigned rooms (the API filters). */
export function useRoomList(params: RoomListParams) {
  return useQuery({
    queryKey: queryKeys.roomList(params),
    queryFn: ({ signal }) => apiFetch<Room[]>(`/api/rooms${query({ ...params })}`, { signal }),
    placeholderData: keepPreviousData,
  });
}

export function useRoom(id: number) {
  return useQuery({
    queryKey: queryKeys.room(id),
    queryFn: ({ signal }) => apiFetch<Room>(`/api/rooms/${id}`, { signal }),
  });
}

/**
 * GET /api/rooms/{id}/conditions: effective range, conflicts, outside limits and 48 h risk, all computed by
 * the API. `withProductId` asks "what if this product were also in the room?" (nothing is saved).
 */
export function useRoomConditions(id: number, withProductId?: number, enabled = true) {
  return useQuery({
    queryKey: queryKeys.roomConditions(id, withProductId),
    queryFn: ({ signal }) =>
      apiFetch<RoomConditions>(`/api/rooms/${id}/conditions${query({ withProductId })}`, { signal }),
    enabled,
    placeholderData: withProductId ? keepPreviousData : undefined,
  });
}

export function useRoomRequirements(id: number, enabled = true) {
  return useQuery({
    queryKey: queryKeys.roomRequirements(id),
    queryFn: ({ signal }) => apiFetch<Requirement[]>(`/api/rooms/${id}/requirements`, { signal }),
    enabled,
  });
}

/** GET /api/rooms/{id}/stock[?asOfUtc=]: stock summed from the movements, now or at a past moment. */
export function useRoomStock(id: number, asOfUtc?: string) {
  return useQuery({
    queryKey: queryKeys.roomStock(id, asOfUtc),
    queryFn: ({ signal }) => apiFetch<RoomStock>(`/api/rooms/${id}/stock${query({ asOfUtc })}`, { signal }),
    placeholderData: keepPreviousData,
  });
}

export interface MovementParams {
  page: number;
  pageSize: number;
  productId?: number;
  direction?: StockDirection;
  fromUtc?: string;
  toUtc?: string;
}

export function useRoomMovements(id: number, params: MovementParams) {
  return useQuery({
    queryKey: queryKeys.roomMovements(id, params),
    queryFn: ({ signal }) =>
      apiFetch<StockMovementPage>(`/api/rooms/${id}/stock-movements${query({ ...params })}`, { signal }),
    placeholderData: keepPreviousData,
  });
}

/** Everything that shows rooms, stock or alert counts is refreshed after a change. */
function useRefreshRooms() {
  const queryClient = useQueryClient();
  return () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.roomsAll });
    void queryClient.invalidateQueries({ queryKey: queryKeys.productsAll }); // "held in" column
    void queryClient.invalidateQueries({ queryKey: queryKeys.alertsAll });
  };
}

/** POST /api/rooms/{id}/stock-movements. Errors are handled by the form (field errors, 422 message). */
export function useRecordMovement(roomId: number) {
  const refresh = useRefreshRooms();
  return useMutation({
    mutationFn: (body: RecordMovementRequest) =>
      apiFetch<RecordMovementResponse>(`/api/rooms/${roomId}/stock-movements`, { method: 'POST', body }),
    onSuccess: ({ movement, quantityAfter }) => {
      const verb = movement.direction === 'In' ? 'in' : 'out';
      toast.success(`Recorded ${movement.quantity} ${movement.unit} ${movement.productName} ${verb}`, {
        description: `Now ${quantityAfter} ${movement.unit} in the room.`,
      });
      refresh();
    },
  });
}

export function useAddRequirement(roomId: number) {
  const refresh = useRefreshRooms();
  return useMutation({
    mutationFn: (body: CreateRequirementRequest) =>
      apiFetch<Requirement>(`/api/rooms/${roomId}/requirements`, { method: 'POST', body }),
    onSuccess: (requirement) => {
      toast.success(
        requirement.period === 'Upcoming' ? 'Requirement scheduled' : 'New requirement applies now',
      );
      refresh();
    },
  });
}

export function useChangeRoomStatus(roomId: number) {
  const refresh = useRefreshRooms();
  return useMutation({
    mutationFn: (body: ChangeRoomStatusRequest) =>
      apiFetch<RoomStatusChange>(`/api/rooms/${roomId}/status`, { method: 'PUT', body }),
    onSuccess: ({ room, alertsResolved }) => {
      toast.success(`${room.code} is now ${room.status}`, {
        description: alertsResolved > 0 ? `${alertsResolved} open alert(s) resolved.` : undefined,
      });
      refresh();
    },
  });
}

/** POST /api/rooms (id undefined) or PUT /api/rooms/{id}. */
export function useSaveRoom(id?: number) {
  const refresh = useRefreshRooms();
  return useMutation({
    mutationFn: (body: CreateRoomRequest | UpdateRoomRequest) =>
      id === undefined
        ? apiFetch<Room>('/api/rooms', { method: 'POST', body })
        : apiFetch<Room>(`/api/rooms/${id}`, { method: 'PUT', body }),
    onSuccess: (room) => {
      toast.success(id === undefined ? `Room ${room.code} created` : `Room ${room.code} saved`);
      refresh();
    },
  });
}

export function useDeactivateRoom() {
  const refresh = useRefreshRooms();
  return useMutation({
    mutationFn: (id: number) => apiFetch<RoomStatusChange>(`/api/rooms/${id}`, { method: 'DELETE' }),
    onSuccess: ({ room }) => {
      toast.success(`Room ${room.code} deactivated`);
      refresh();
    },
  });
}
