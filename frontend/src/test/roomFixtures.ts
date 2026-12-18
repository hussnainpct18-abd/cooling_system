import type { Product, Room, RoomConditions, RoomStock } from '../api/types';

/**
 * Room, stock and conditions shaped exactly like the real API answers (copied from GET /api/rooms/1,
 * /stock and /conditions on the development database). Test data only.
 */
export function room(overrides: Partial<Room> = {}): Room {
  return {
    id: 1,
    locationId: 1,
    locationName: 'Karachi',
    timeZone: 'Asia/Karachi',
    code: 'KHI-01',
    name: 'Chilled dairy',
    status: 'Active',
    isActive: true,
    storageCapacity: null,
    capacityUnit: null,
    coolingCapacityC: 30,
    heatingCapacityC: 5,
    dehumidifyCapacityPct: 0,
    effective: { minTempC: 2, maxTempC: 8, minHumidityPct: 0, maxHumidityPct: 85, hasConflict: false },
    heatLimitC: 38,
    coldLimitC: -3,
    humidityLimitPct: 85,
    openCritical: 0,
    openWarning: 0,
    createdAtUtc: '2026-12-17T09:59:59Z',
    updatedAtUtc: null,
    ...overrides,
  };
}

export const milk: Product = {
  id: 1,
  name: 'Milk',
  unit: 'litre',
  minTempC: 2,
  maxTempC: 8,
  minHumidityPct: 0,
  maxHumidityPct: 100,
  isActive: true,
  heldIn: [{ roomId: 1, roomCode: 'KHI-01', roomName: 'Chilled dairy', quantity: 70 }],
  createdAtUtc: '2026-12-17T16:12:30Z',
  updatedAtUtc: null,
};

export const bananas: Product = {
  ...milk,
  id: 3,
  name: 'Bananas',
  unit: 'kg',
  minTempC: 13,
  maxTempC: 15,
  minHumidityPct: 85,
  maxHumidityPct: 95,
  heldIn: [],
};

export function stock(quantity = 70): RoomStock {
  return {
    roomId: 1,
    asOfUtc: '2026-12-17T16:12:51Z',
    items: [
      {
        productId: 1,
        productName: 'Milk',
        unit: 'litre',
        quantity,
        minTempC: 2,
        maxTempC: 8,
        minHumidityPct: 0,
        maxHumidityPct: 100,
        lastMovementAtUtc: '2026-12-17T16:12:51Z',
      },
    ],
  };
}

const requirement = {
  id: 1,
  roomId: 1,
  effectiveFromUtc: '2026-12-17T09:59:59Z',
  minTempC: 2,
  maxTempC: 8,
  minHumidityPct: 0,
  maxHumidityPct: 85,
  period: 'Current' as const,
  createdByName: null,
  createdAtUtc: '2026-12-17T16:12:30Z',
};

export function conditions(overrides: Partial<RoomConditions> = {}): RoomConditions {
  return {
    roomId: 1,
    calculatedAtUtc: '2026-12-17T16:12:39Z',
    requirement,
    minTemp: { value: 2, source: 'Room requirement', productId: null },
    maxTemp: { value: 8, source: 'Room requirement', productId: null },
    minHumidity: { value: 0, source: 'Room requirement', productId: null },
    maxHumidity: { value: 85, source: 'Room requirement', productId: null },
    stricterProducts: [],
    conflicts: [],
    heatLimitC: 38,
    coldLimitC: -3,
    humidityLimitPct: 85,
    heatFormula: 'Heat limit 38°C = max 8°C (room requirement) + cooling capacity 30°C.',
    coldFormula: 'Cold limit -3°C = min 2°C (room requirement) - heating capacity 5°C.',
    humidityFormula: 'Humidity limit 85% = max 85% (room requirement) + dehumidify capacity 0%.',
    nextRiskHours: 48,
    nextRisk: [],
    weatherIsStale: false,
    ...overrides,
  };
}

/** GET /conditions?withProductId=3 for KHI-01: bananas cannot be kept at 2..8 °C. */
export const bananaConflict = conditions({
  minTemp: { value: 13, source: 'Bananas', productId: 3 },
  conflicts: [
    {
      measure: 'Temperature',
      needsMore: { name: 'Bananas', productId: 3, min: 13, max: 15 },
      needsLess: { name: 'Room requirement', productId: null, min: 2, max: 8 },
      message: 'Bananas needs 13..15°C, but the room requirement is 2..8°C.',
    },
  ],
});
