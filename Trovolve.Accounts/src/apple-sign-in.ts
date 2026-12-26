import crypto from "node:crypto";

/** What Apple knows Trovolve's sign-in by: the key made for it, that key's name, and our team's. */
export interface AppleSignInSettings {
  /** The private key, as Apple gave it. */
  key: string;
  keyId: string;
  teamId: string;
}

/** Tells Apple that a person no longer signs in here, by a token it gave for them; false when Apple could not be told. */
export type TakeBack = (token: string) => Promise<boolean>;

const APPLE = "https://appleid.apple.com";
/** Trovolve's sign-in, as Neon sends people to Apple with. */
const CLIENT = "com.lostcreekforge.trovolve.signin";
/** How long Apple has to answer: the account is gone already, and the person is waiting. */
const APPLE_MS = 5000;

const encoded = (value: unknown) => Buffer.from(JSON.stringify(value)).toString("base64url");

/** Apple's sign-in over HTTPS. It never throws, as deleting an account must not wait on Apple. */
export function takingBack({ key, keyId, teamId }: AppleSignInSettings, ask: typeof fetch, now: () => number, log: (line: string) => void): TakeBack {
  const signer = crypto.createPrivateKey(key);

  /** Proof that it is Trovolve asking, good for five minutes. */
  function secret(): string {
    const at = Math.floor(now() / 1000);
    const said = `${encoded({ alg: "ES256", kid: keyId })}.${encoded({ iss: teamId, iat: at, exp: at + 300, aud: APPLE, sub: CLIENT })}`;
    return `${said}.${crypto.sign("sha256", Buffer.from(said), { key: signer, dsaEncoding: "ieee-p1363" }).toString("base64url")}`;
  }

  return async (token) => {
    try {
      const answer = await ask(`${APPLE}/auth/revoke`, {
        method: "POST",
        body: new URLSearchParams({ client_id: CLIENT, client_secret: secret(), token, token_type_hint: "access_token" }),
        signal: AbortSignal.timeout(APPLE_MS),
      });
      if (answer.ok) return true;
      const why = (await answer.json().catch(() => null)) as { error?: string } | null;
      log(`apple sign-in: not taken back: ${answer.status} ${why?.error ?? ""}`.trimEnd());
    } catch (error) {
      log(`apple sign-in: not taken back: ${(error as Error).name}`);
    }
    return false;
  };
}
