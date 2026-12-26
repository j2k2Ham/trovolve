import crypto from "node:crypto";

/** The keys somebody signs with, as they publish them. */
export interface Keys {
  keys: (crypto.JsonWebKey & { kid?: string })[];
}

/** Asks for those keys, to find the one of this name among them. */
export type FetchKeys = (kid?: string) => Promise<Keys>;

/** How long published keys are gone by before they are asked for again, so that one withdrawn is not trusted for long. */
export const KEYS_KEPT_MS = 10 * 60 * 1000;

/**
 * Keeps the published keys, as fetching them takes longer than all else a request does. One not among them may be new, so
 * they are asked for again at once; requests that come together share one answer.
 */
export function keptKeys(fetchThem: () => Promise<Keys>, now: () => number): FetchKeys {
  let kept: { keys: Keys; until: number } | null = null;
  let asking: Promise<Keys> | null = null;
  return async (kid) => {
    if (kept && kept.until > now() && kept.keys.keys.some((key) => key.kid === kid)) return kept.keys;
    asking ??= fetchThem()
      .then((keys) => {
        kept = { keys, until: now() + KEYS_KEPT_MS };
        return keys;
      })
      .finally(() => (asking = null));
    return asking;
  };
}

/** How old, or how far ahead, a notice may be: an older one could be a copy sent again. */
export const MAX_AGE_MS = 5 * 60 * 1000;

/**
 * Whether Neon itself sent this notice, unchanged and just now. The function's address is public,
 * so nothing in a notice is believed before this.
 */
export async function isFromNeon(body: string, headers: Headers, fetchKeys: FetchKeys, now: number): Promise<boolean> {
  const signature = headers.get("neon-better-auth-signature");
  const kid = headers.get("neon-better-auth-signature-kid");
  const timestamp = headers.get("neon-better-auth-timestamp");
  if (!signature || !kid || !timestamp) return false;

  const age = Math.abs(now - Number(timestamp));
  // Written this way round so that a time that is no number is refused too.
  if (!(age <= MAX_AGE_MS)) return false;

  const parts = signature.split(".");
  if (parts.length !== 3 || parts[1] !== "") return false;

  const jwk = (await fetchKeys(kid)).keys.find((key) => key.kid === kid);
  if (!jwk) return false;

  // Neon signs the time and the body together, each encoded, as a JWS without its middle part.
  const encode = (text: string) => Buffer.from(text, "utf8").toString("base64url");
  const signed = `${parts[0]}.${encode(`${timestamp}.${encode(body)}`)}`;
  return crypto.verify(null, Buffer.from(signed), crypto.createPublicKey({ key: jwk, format: "jwk" }), Buffer.from(parts[2]!, "base64url"));
}
