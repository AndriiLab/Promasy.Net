import { jwtDecode } from "jwt-decode";

// do not start using a token which expires before the request reaches the server
const expirationMarginMs = 10_000;

export function isTokenExpired(token: string): boolean {
  const { exp } = jwtDecode(token);
  return !exp || exp * 1000 <= Date.now() + expirationMarginMs;
}
