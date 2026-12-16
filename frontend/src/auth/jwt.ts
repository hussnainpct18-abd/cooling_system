/**
 * Reads the claims inside a JWT FOR DISPLAY ONLY (name, role, expiry). The signature is not checked here
 * and cannot be: the signing key lives only on the server. The server checks the signature and the role on
 * every request, so editing a token in the browser gains nothing.
 */
export interface JwtClaims {
  sub?: string;
  name?: string;
  unique_name?: string;
  role?: string;
  exp?: number; // seconds since 1970
}

export function decodeJwt(token: string): JwtClaims | null {
  const payload = token.split('.')[1];
  if (!payload) return null;
  try {
    const base64 = payload
      .replace(/-/g, '+')
      .replace(/_/g, '/')
      .padEnd(Math.ceil(payload.length / 4) * 4, '=');
    const json = new TextDecoder().decode(Uint8Array.from(atob(base64), (c) => c.charCodeAt(0)));
    return JSON.parse(json) as JwtClaims;
  } catch {
    return null;
  }
}

/** Expiry as a Date, or null if the token has no readable exp claim. */
export function tokenExpiry(token: string): Date | null {
  const exp = decodeJwt(token)?.exp;
  return typeof exp === 'number' ? new Date(exp * 1000) : null;
}
