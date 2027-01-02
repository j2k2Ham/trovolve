import { keep, readStored } from './stored';

/** How a person signs in with their address alone: with an emailed code, or with their password. */
export type AddressWay = 'code' | 'password';

const KEY = 'trovolve-sign-in-way';

/**
 * How the account was last signed in to here, so that signing in starts there: a password manager can only fill in a
 * password where there is a field for one. An emailed code until a password has been used.
 */
export function lastSignInWay(): AddressWay {
  return readStored(KEY) === 'password' ? 'password' : 'code';
}

/** Remembers how the account was signed in to, in this browser: neither whose it is nor the password. */
export function rememberSignInWay(way: AddressWay): void {
  // A browser that refuses storage only loses the reminder.
  keep(KEY, way);
}
