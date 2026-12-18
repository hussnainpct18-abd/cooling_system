/**
 * Password helpers for the user forms. The SERVER's rule (PasswordRules.StrongPassword) is: at least
 * 10 characters, at least one letter and one digit. The hint below only explains that rule; the API
 * decides.
 */
export const PASSWORD_MIN = 10;

const LETTERS = 'abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ'; // no l, I, O: easy to read aloud
const DIGITS = '23456789'; // no 0, 1
const ALL = LETTERS + DIGITS;

/** A random 14-character password from the browser's crypto generator, with a letter and a digit. */
export function generatePassword(length = 14): string {
  const random = new Uint32Array(length);
  crypto.getRandomValues(random);
  const chars = Array.from(random, (n) => ALL[n % ALL.length]!);
  chars[0] = LETTERS[random[0]! % LETTERS.length]!;
  chars[1] = DIGITS[random[1]! % DIGITS.length]!;
  // Move the guaranteed letter/digit to random places.
  for (let i = chars.length - 1; i > 0; i--) {
    const j = random[i]! % (i + 1);
    [chars[i], chars[j]] = [chars[j]!, chars[i]!];
  }
  return chars.join('');
}

export interface PasswordCheck {
  ok: boolean;
  label: 'Too short' | 'Needs a letter and a digit' | 'OK' | 'Strong';
}

export function checkPassword(password: string): PasswordCheck {
  if (password.length < PASSWORD_MIN) return { ok: false, label: 'Too short' };
  if (!/[A-Za-z]/.test(password) || !/\d/.test(password))
    return { ok: false, label: 'Needs a letter and a digit' };
  const strong = password.length >= 14 && /[a-z]/.test(password) && /[A-Z]/.test(password);
  return { ok: true, label: strong ? 'Strong' : 'OK' };
}
