import crypto from "node:crypto";
import { isSold, type Notice, type Purchase } from "./plans.ts";
import type { FetchKeys } from "./signature.ts";

/** Google Play, as this server asks it. */
export interface GoogleStore {
  /** The purchase of this token, as Google Play now has it; null when there is none of Trovolve's. */
  purchase(token: string): Promise<Purchase | null>;
  /** A notice Google sent; null when it did not. */
  notice(request: Request): Promise<Notice | null>;
}

/** What Google Play is asked with, and what its notices must say. */
export interface GoogleSettings {
  /** The service account that may read Trovolve's purchases: the JSON of its key. */
  key: string;
  /** Whom the notices are made out to, and which of our service accounts sends them. */
  audience: string;
  sender: string;
}

/** The Android app's id. */
const APP = "com.lostcreekforge.trovolve";
const TOKENS = "https://oauth2.googleapis.com/token";
const API = "https://androidpublisher.googleapis.com/androidpublisher/v3";

interface Subscribed {
  startTime?: string;
  subscriptionState?: string;
  linkedPurchaseToken?: string;
  testPurchase?: object;
  externalAccountIdentifiers?: { obfuscatedExternalAccountId?: string };
  lineItems?: { productId?: string; expiryTime?: string; autoRenewingPlan?: { autoRenewEnabled?: boolean }; offerPhase?: { freeTrial?: object } }[];
}

interface Told {
  packageName?: string;
  subscriptionNotification?: { notificationType?: number; purchaseToken?: string };
  voidedPurchaseNotification?: { purchaseToken?: string };
}

/** The states in which what was paid for may still be used, until its time is up. */
const STANDING = ["SUBSCRIPTION_STATE_ACTIVE", "SUBSCRIPTION_STATE_IN_GRACE_PERIOD", "SUBSCRIPTION_STATE_CANCELED"];
/** The states in which nothing has been paid yet. */
const UNPAID = ["SUBSCRIPTION_STATE_PENDING", "SUBSCRIPTION_STATE_PENDING_PURCHASE_CANCELED"];

const encoded = (value: unknown) => Buffer.from(JSON.stringify(value)).toString("base64url");

function read<T>(text: string): T | null {
  try {
    return JSON.parse(text) as T;
  } catch {
    return null;
  }
}

/** Whether Google signed this pass, for these notices, sent by our own service account, and it has not run out. */
async function isFromGoogle(token: string, keys: FetchKeys, { audience, sender }: GoogleSettings, now: number): Promise<boolean> {
  const [head = "", body = "", signature = ""] = token.split(".");
  const part = <T>(text: string) => read<T>(Buffer.from(text, "base64url").toString("utf8"));
  const kid = part<{ kid?: string }>(head)?.kid;
  const jwk = kid && (await keys(kid)).keys.find((key) => key.kid === kid && key.kty === "RSA");
  if (!jwk) return false;
  if (!crypto.verify("RSA-SHA256", Buffer.from(`${head}.${body}`), crypto.createPublicKey({ key: jwk, format: "jwk" }), Buffer.from(signature, "base64url"))) return false;
  const said = part<{ iss?: string; aud?: string; email?: string; email_verified?: boolean; exp?: number }>(body);
  return !!said && ["https://accounts.google.com", "accounts.google.com"].includes(said.iss ?? "") && said.aud === audience
    && said.email === sender && said.email_verified === true && (said.exp ?? 0) * 1000 > now;
}

/** Google Play over HTTPS. Nothing in a notice is believed but which purchase to ask about. */
export function googleStore(settings: GoogleSettings, ask: typeof fetch, keys: FetchKeys, now: () => number): GoogleStore {
  const { client_email: account, private_key: key } = JSON.parse(settings.key) as { client_email: string; private_key: string };
  let pass: { token: string; until: number } | null = null;

  async function passNow(): Promise<string> {
    if (pass && pass.until > now()) return pass.token;
    const at = Math.floor(now() / 1000);
    const asked = `${encoded({ alg: "RS256", typ: "JWT" })}.${encoded({ iss: account, scope: "https://www.googleapis.com/auth/androidpublisher", aud: TOKENS, iat: at, exp: at + 3600 })}`;
    const assertion = `${asked}.${crypto.sign("RSA-SHA256", Buffer.from(asked), key).toString("base64url")}`;
    const answer = await ask(TOKENS, { method: "POST", body: new URLSearchParams({ grant_type: "urn:ietf:params:oauth:grant-type:jwt-bearer", assertion }) });
    if (!answer.ok) throw new Error(`Google's sign-in answered ${answer.status}`);
    const given = (await answer.json()) as { access_token: string; expires_in: number };
    // A minute early, so that it does not run out on the way.
    pass = { token: given.access_token, until: now() + (given.expires_in - 60) * 1000 };
    return pass.token;
  }

  async function purchase(token: string): Promise<Purchase | null> {
    const answer = await ask(`${API}/applications/${APP}/purchases/subscriptionsv2/tokens/${encodeURIComponent(token)}`, { headers: { Authorization: `Bearer ${await passNow()}` } });
    // No such purchase, one long over, or no token at all.
    if ([400, 404, 410].includes(answer.status)) return null;
    if (!answer.ok) throw new Error(`Google Play answered ${answer.status}`);
    const bought = (await answer.json()) as Subscribed;
    const item = bought.lineItems?.find(({ productId }) => isSold(productId));
    const state = bought.subscriptionState ?? "";
    if (!item?.productId || !item.expiryTime || !bought.startTime || UNPAID.includes(state)) return null;
    const said = new Date(now()), expiry = new Date(item.expiryTime);
    return {
      store: "google",
      id: token,
      replaces: bought.linkedPurchaseToken,
      accountId: bought.externalAccountIdentifiers?.obfuscatedExternalAccountId,
      product: item.productId,
      started: new Date(bought.startTime),
      until: STANDING.includes(state) || expiry < said ? expiry : said,
      trial: item.offerPhase?.freeTrial !== undefined,
      renews: item.autoRenewingPlan?.autoRenewEnabled === true,
      test: bought.testPurchase !== undefined,
      said,
    };
  }

  return {
    purchase,
    async notice(request) {
      const token = /^Bearer (\S+)$/.exec(request.headers.get("authorization") ?? "")?.[1] ?? "";
      if (!(await isFromGoogle(token, keys, settings, now()))) return null;
      const message = read<{ message?: { messageId?: string; data?: string } }>(await request.text())?.message;
      if (!message?.messageId) return null;
      const told = read<Told>(Buffer.from(message.data ?? "", "base64").toString("utf8"));
      const about = told?.packageName === APP ? (told.subscriptionNotification?.purchaseToken ?? told.voidedPurchaseNotification?.purchaseToken) : undefined;
      return { store: "google", id: message.messageId, kind: String(told?.subscriptionNotification?.notificationType ?? "other"), purchase: about ? await purchase(about) : null };
    },
  };
}
