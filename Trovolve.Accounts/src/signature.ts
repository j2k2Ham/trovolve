import crypto from "node:crypto";

/** The keys Neon signs its notices with, as it publishes them. */
export type FetchKeys = () => Promise<{ keys: (crypto.JsonWebKey & { kid?: string })[] }>;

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

  const jwk = (await fetchKeys()).keys.find((key) => key.kid === kid);
  if (!jwk) return false;

  // Neon signs the time and the body together, each encoded, as a JWS without its middle part.
  const encode = (text: string) => Buffer.from(text, "utf8").toString("base64url");
  const signed = `${parts[0]}.${encode(`${timestamp}.${encode(body)}`)}`;
  return crypto.verify(null, Buffer.from(signed), crypto.createPublicKey({ key: jwk, format: "jwk" }), Buffer.from(parts[2]!, "base64url"));
}
