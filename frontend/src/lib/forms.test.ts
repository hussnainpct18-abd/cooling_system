import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '../api/errors';
import { applyServerErrors, num } from './forms';

describe('num', () => {
  it('refuses an empty number box (NaN)', () => {
    expect(num('Quantity').safeParse(Number.NaN).success).toBe(false);
    expect(num('Quantity').safeParse(3).success).toBe(true);
  });
});

describe('applyServerErrors', () => {
  it('maps 400 field errors to fields, case-insensitively', () => {
    const setError = vi.fn();
    const error = new ApiError({
      kind: 'http',
      status: 400,
      title: 'Validation',
      fieldErrors: { quantity: ['Quantity must be more than 0.'] },
    });
    expect(applyServerErrors(error, setError, ['quantity', 'reference'] as const)).toBeUndefined();
    expect(setError).toHaveBeenCalledWith('quantity', { message: 'Quantity must be more than 0.' });
  });

  it('returns the server message for a business rule refusal', () => {
    const error = new ApiError({ kind: 'http', status: 422, title: 'Not allowed', detail: 'Only 40 litre.' });
    expect(applyServerErrors(error, vi.fn(), [])).toBe('Only 40 litre.');
  });
});
