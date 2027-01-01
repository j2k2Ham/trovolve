// Where the program keeps a sign-in on this computer, looked at from outside it: a sealed file on Windows, the Keychain
// on a Mac.
import { spawnSync } from 'node:child_process';
import { existsSync, readdirSync, readFileSync, rmSync, statSync } from 'node:fs';
import { join } from 'node:path';

const MAC = process.platform === 'darwin';

/**
 * Whether a test may sign in here. A Mac's Keychain is its person's own, so there it is asked for with
 * TROVOLVE_E2E_KEYCHAIN=1; Linux, which only the checks run on, has nowhere safe to keep a sign-in.
 */
export const canSignIn = process.platform === 'win32' || (MAC && process.env.TROVOLVE_E2E_KEYCHAIN === '1');

/** Why a test that signs in is skipped. */
export const WHY_NOT = 'A sign-in is sealed by Windows, or kept in a Mac\'s Keychain when TROVOLVE_E2E_KEYCHAIN=1.';

const sealed = (data: string) => join(data, 'account.sealed');

// By the name the program gives it, which is its data folder's, so a sign-in of the person's own is never touched.
function keychain(ask: 'find' | 'delete', data: string): string | null {
  const { status, stdout, stderr } = spawnSync('security', [`${ask}-generic-password`, '-s', 'com.lostcreekforge.trovolve.account', '-a', sealed(data)], { encoding: 'utf8' });
  // 44 is the Keychain's answer for nothing there.
  if (status !== 0 && status !== 44) throw new Error(`The Keychain refused (${status}): ${stderr}`);
  return status === 0 ? stdout : null;
}

/** What anyone can read of the sign-in kept for a data folder without opening it; null when none is kept. */
export function keptSignIn(data: string): string | null {
  if (MAC) return keychain('find', data);
  return existsSync(sealed(data)) ? readFileSync(sealed(data), 'latin1') : null;
}

/** Takes away the sign-in kept for a data folder, if a test left one. */
export function dropSignIn(data: string) {
  if (MAC) keychain('delete', data);
  else rmSync(sealed(data), { force: true });
}

/** The files in a data folder that hold any of these words as they are. */
export function filesHolding(data: string, words: readonly string[]): string[] {
  return readdirSync(data, { recursive: true, encoding: 'utf8' }).filter(name => {
    if (!statSync(join(data, name)).isFile()) return false;
    const bytes = readFileSync(join(data, name));
    return words.some(word => bytes.includes(word) || bytes.includes(Buffer.from(word, 'utf16le')));
  });
}
