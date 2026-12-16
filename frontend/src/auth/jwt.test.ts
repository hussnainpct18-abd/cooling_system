import { describe, expect, it } from 'vitest';
import { decodeJwt, tokenExpiry } from './jwt';

function fakeToken(payload: object) {
  const b64 = (o: object) =>
    btoa(JSON.stringify(o)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_');
  return `${b64({ alg: 'HS256', typ: 'JWT' })}.${b64(payload)}.signature`;
}

describe('decodeJwt (display only)', () => {
  it('reads name, role and expiry', () => {
    const token = fakeToken({
      sub: '3',
      name: 'Demo Room Operator 1',
      role: 'RoomOperator',
      exp: 1797000000,
    });
    expect(decodeJwt(token)).toMatchObject({ sub: '3', role: 'RoomOperator' });
    expect(tokenExpiry(token)?.toISOString()).toBe(new Date(1797000000 * 1000).toISOString());
  });

  it('returns null for garbage', () => {
    expect(decodeJwt('not-a-token')).toBeNull();
    expect(tokenExpiry('a.b.c')).toBeNull();
  });
});
