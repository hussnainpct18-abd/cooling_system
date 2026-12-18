import type { MovementParams } from '../../api/queries/rooms';
import type { StockDirection } from '../../api/types';
import { localDayRangeToUtc } from '../../lib/time';

/** The movement filters as they live in the URL of the room page (prefixed "mv" so they do not clash). */
export const MOVEMENT_URL_DEFAULTS = {
  mvPage: '1',
  mvSize: '25',
  mvProduct: '',
  mvDir: '',
  mvFrom: '',
  mvTo: '',
};
export type MovementUrl = typeof MOVEMENT_URL_DEFAULTS;

export function toMovementParams(url: MovementUrl, timeZone: string): MovementParams {
  const { fromUtc, toUtc } = localDayRangeToUtc(url.mvFrom || undefined, url.mvTo || undefined, timeZone);
  return {
    page: Math.max(1, Number(url.mvPage) || 1),
    pageSize: [25, 50, 100].includes(Number(url.mvSize)) ? Number(url.mvSize) : 25,
    productId: url.mvProduct ? Number(url.mvProduct) : undefined,
    direction: url.mvDir === 'In' || url.mvDir === 'Out' ? (url.mvDir as StockDirection) : undefined,
    fromUtc,
    toUtc,
  };
}
