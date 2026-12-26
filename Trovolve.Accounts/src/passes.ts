import crypto from "node:crypto";
import type { FetchKeys } from "./signature.ts";

/** Who a pass is for, and when Neon gave it. */
export interface Pass {
  userId: string;
  issuedAt: Date;
}

/** Reads one part of a pass; null when it is not JSON. */
function read(part: string): Record<string, unknown> | null {
  try {
    return JSON.parse(Buffer.from(part, "base64url").toString("utf8"));
  } catch {
    return null;
  }
}

/** The pass Neon Auth gave a signed-in person, or null when Neon did not give it, or it has run out. */
export async function readPass(token: string, fetchKeys: FetchKeys, issuer: string, now: number): Promise<Pass | null> {
  const [head, body, signature, ...more] = token.split(".");
  if (!head || !body || !signature || more.length > 0) return null;

  // The kind of signature is ours to say, never the pass's own: a pass naming a weaker one would sign itself.
  const kid = read(head)?.kid;
  if (typeof kid !== "string") return null;
  const jwk = (await fetchKeys(kid)).keys.find((key) => key.kid === kid && key.kty === "OKP" && key.crv === "Ed25519");
  if (!jwk) return null;
  const key = crypto.createPublicKey({ key: jwk, format: "jwk" });
  if (!crypto.verify(null, Buffer.from(`${head}.${body}`), key, Buffer.from(signature, "base64url"))) return null;

  const claims = read(body);
  if (claims?.iss !== issuer || claims.aud !== issuer) return null;
  if (typeof claims.exp !== "number" || claims.exp * 1000 <= now) return null;
  if (typeof claims.sub !== "string" || typeof claims.iat !== "number") return null;
  return { userId: claims.sub, issuedAt: new Date(claims.iat * 1000) };
}
