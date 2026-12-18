import { z } from 'zod';
import { num } from '../../lib/forms';
import { qty } from './roomFormat';

/** zod schemas of the room forms, kept apart from the components so they can be unit-tested. */

export const REFERENCE_MAX = 200; // same as RecordMovementRequestValidator

/**
 * The form's rules. For OUT the available quantity (from GET /stock) is passed in, so the form refuses
 * "more than there is" before sending; the API checks again inside its transaction (422).
 */
export function movementSchema(available: number | undefined, unit: string) {
  return z
    .object({
      direction: z.enum(['In', 'Out']),
      productId: num('Product').refine((v) => v > 0, 'Choose a product.'),
      quantity: num('Quantity').refine((v) => v > 0, 'Quantity must be more than 0.'),
      reference: z.string().trim().max(REFERENCE_MAX, `At most ${REFERENCE_MAX} characters.`),
    })
    .superRefine((value, ctx) => {
      if (value.direction === 'Out' && available !== undefined && value.quantity > available) {
        ctx.addIssue({
          code: 'custom',
          path: ['quantity'],
          message: `Only ${qty(available)} ${unit} in this room. Stock can never go below zero.`,
        });
      }
    });
}
export type MovementForm = z.infer<ReturnType<typeof movementSchema>>;

/** Same rules as CreateRequirementRequestValidator (the API checks them again). */
export const requirementSchema = z
  .object({
    effectiveFrom: z.string(), // local time in the room's zone; empty = now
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
export type RequirementForm = z.infer<typeof requirementSchema>;
