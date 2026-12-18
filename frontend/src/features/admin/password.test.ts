import { describe, expect, it } from 'vitest';
import { checkPassword, generatePassword } from './password';

describe('generatePassword', () => {
  it('always passes the server rule', () => {
    for (let i = 0; i < 50; i++) expect(checkPassword(generatePassword()).ok).toBe(true);
  });
});

describe('checkPassword', () => {
  it('explains what is missing', () => {
    expect(checkPassword('short1').label).toBe('Too short');
    expect(checkPassword('onlyletters').label).toBe('Needs a letter and a digit');
    expect(checkPassword('letters123').label).toBe('OK');
    expect(checkPassword('Letters12345abc').label).toBe('Strong');
  });
});
