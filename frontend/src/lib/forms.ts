import type { FieldValues, Path, UseFormSetError } from 'react-hook-form';
import { z } from 'zod';
import { isApiError } from '../api/errors';

/**
 * Form helpers shared by every Part 3 form. zod checks first (fast feedback); the API checks again and
 * its answer wins: a 400 puts each field error under its field, anything else becomes the form message.
 */

/** A required number field (inputs use valueAsNumber, so an empty box is NaN). */
export function num(label: string) {
  return z.number({ error: `${label} is required.` }).refine(Number.isFinite, `${label} is required.`);
}

/**
 * Puts the API's field errors under the matching fields. Returns the message to show above the buttons
 * when the error is not about one known field (409 duplicate, 422 business rule, network...).
 */
export function applyServerErrors<T extends FieldValues>(
  error: unknown,
  setError: UseFormSetError<T>,
  fields: readonly Path<T>[],
): string | undefined {
  if (!isApiError(error)) return 'Something went wrong. Try again.';
  let unmatched: string | undefined;
  for (const [field, messages] of Object.entries(error.fieldErrors)) {
    const match = fields.find((f) => f.toLowerCase() === field.toLowerCase());
    if (match && messages[0]) setError(match, { message: messages[0] });
    else unmatched ??= messages[0];
  }
  if (Object.keys(error.fieldErrors).length > 0) return unmatched;
  return error.userMessage;
}
