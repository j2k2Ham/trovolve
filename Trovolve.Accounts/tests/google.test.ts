import assert from "node:assert/strict";
import crypto from "node:crypto";
import { test } from "node:test";
import { googleStore } from "../src/google.ts";

const NOW = 1_800_000_000_000;
const { publicKey, privateKey } = crypto.generateKeyPairSync("rsa", { modulusLength: 2048 });
const settings = { key: JSON.stringify({ client_email: "reads@x", private_key: privateKey.export({ type: "pkcs8", format: "pem" }) }), audience: "us", sender: "sends@x" };
const b64 = (value: unknown) => Buffer.from(JSON.stringify(value)).toString("base64url");
const soon = new Date(NOW + 60_000).toISOString();

const bought = {
  startTime: new Date(NOW - 60_000).toISOString(), subscriptionState: "SUBSCRIPTION_STATE_ACTIVE", linkedPurchaseToken: "old", testPurchase: {},
  externalAccountIdentifiers: { obfuscatedExternalAccountId: "a" },
  lineItems: [{ productId: "other" }, { productId: "trovolve.pro.yearly", expiryTime: soon, autoRenewingPlan: { autoRenewEnabled: true }, offerPhase: { freeTrial: {} } }],
};
const item = (change: object) => ({ ...bought, lineItems: [{ ...bought.lineItems[1], ...change }] });

/** Google Play answering with this, and what it was asked. */
function play(answer: unknown = bought, status = 200, signIn = 200) {
  const asked: { url: string; init: RequestInit }[] = [];
  let now = NOW;
  const ask = (async (url: string, init: RequestInit) => {
    asked.push({ url, init });
    return url.includes("oauth2") ? Response.json({ access_token: `pass${asked.length}`, expires_in: 3600 }, { status: signIn }) : Response.json(answer, { status });
  }) as typeof fetch;
  const store = googleStore(settings, ask, async () => ({ keys: [{ ...publicKey.export({ format: "jwk" }), kid: "g1" }] }), () => now);
  return { store, asked, later: (ms: number) => { now += ms; } };
}

test("a purchase is asked of Google Play, signed in as our service account", async () => {
  const { store, asked } = play();
  assert.deepEqual(await store.purchase("to/ken"), {
    store: "google", id: "to/ken", replaces: "old", accountId: "a", product: "trovolve.pro.yearly", started: new Date(NOW - 60_000), until: new Date(NOW + 60_000),
    trial: true, renews: true, test: true, said: new Date(NOW),
  });
  const [head, body, signature] = (asked[0]!.init.body as URLSearchParams).get("assertion")!.split(".") as [string, string, string];
  assert.ok(crypto.verify("RSA-SHA256", Buffer.from(`${head}.${body}`), publicKey, Buffer.from(signature, "base64url")));
  assert.equal(JSON.parse(Buffer.from(body, "base64url").toString()).iss, "reads@x");
  assert.match(asked[1]!.url, /applications\/com\.lostcreekforge\.trovolve\/purchases\/subscriptionsv2\/tokens\/to%2Fken$/);
  assert.deepEqual(asked[1]!.init.headers, { Authorization: "Bearer pass1" });
});

test("the sign-in to Google is used until it has nearly run out", async () => {
  const { store, asked, later } = play();
  await store.purchase("t");
  later(3_500_000);
  await store.purchase("t");
  assert.equal(asked.length, 3);
  later(50_000);
  await store.purchase("t");
  assert.equal(asked.length, 5);
});

test("a cancelled plan stands until its end, and one on hold does not", async () => {
  const plain = { subscriptionState: "SUBSCRIPTION_STATE_CANCELED", testPurchase: undefined, linkedPurchaseToken: undefined, externalAccountIdentifiers: undefined };
  const cancelled = await play({ ...item({ autoRenewingPlan: undefined, offerPhase: undefined }), ...plain }).store.purchase("t");
  assert.deepEqual([cancelled!.until, cancelled!.renews, cancelled!.trial, cancelled!.test, cancelled!.accountId], [new Date(NOW + 60_000), false, false, false, undefined]);
  assert.deepEqual((await play({ ...bought, subscriptionState: "SUBSCRIPTION_STATE_ON_HOLD" }).store.purchase("t"))!.until, new Date(NOW));
  const over = new Date(NOW - 1000);
  assert.deepEqual((await play({ ...item({ expiryTime: over.toISOString() }), subscriptionState: undefined }).store.purchase("t"))!.until, over);
});

test("what is not paid for, or not Trovolve's, is no purchase", async () => {
  for (const answer of [{}, { ...bought, lineItems: [{ productId: "other" }] }, item({ expiryTime: undefined }), { ...bought, startTime: undefined }, { ...bought, subscriptionState: "SUBSCRIPTION_STATE_PENDING" }])
    assert.equal(await play(answer).store.purchase("t"), null);
  for (const status of [400, 404, 410]) assert.equal(await play({}, status).store.purchase("t"), null);
});

test("Google failing is no refusal", async () => {
  await assert.rejects(play({}, 500).store.purchase("t"), { message: "Google Play answered 500" });
  await assert.rejects(play({}, 200, 403).store.purchase("t"), { message: "Google's sign-in answered 403" });
});

const claims = { iss: "https://accounts.google.com", aud: "us", email: "sends@x", email_verified: true, exp: NOW / 1000 + 60 };

/** A notice as Pub/Sub hands it on, signed as Google signs, with parts changed. */
function pushed(told: unknown, { said = claims as object | string, kid = "g1", spoilt = false, body = undefined as string | undefined } = {}): Request {
  const signed = `${b64({ alg: "RS256", kid })}.${typeof said === "string" ? Buffer.from(said).toString("base64url") : b64(said)}`;
  const signature = crypto.sign("RSA-SHA256", Buffer.from(spoilt ? "other" : signed), privateKey).toString("base64url");
  return new Request("https://x/stores/google", {
    method: "POST", headers: { authorization: `Bearer ${signed}.${signature}` },
    body: body ?? JSON.stringify({ message: { messageId: "m1", data: told === undefined ? undefined : Buffer.from(JSON.stringify(told)).toString("base64") } }),
  });
}
const APP = "com.lostcreekforge.trovolve";

test("a notice says only which purchase to ask about", async () => {
  const { store, asked } = play();
  const notice = await store.notice(pushed({ packageName: APP, subscriptionNotification: { notificationType: 2, purchaseToken: "t" } }));
  assert.deepEqual([notice!.store, notice!.id, notice!.kind, notice!.purchase!.id], ["google", "m1", "2", "t"]);
  assert.match(asked[1]!.url, /tokens\/t$/);
  assert.equal((await play().store.notice(pushed({ packageName: APP, voidedPurchaseNotification: { purchaseToken: "v" } })))!.purchase!.id, "v");
});

test("a notice about nothing of ours asks nothing", async () => {
  for (const told of [undefined, { packageName: APP }, { packageName: "other", subscriptionNotification: { purchaseToken: "t" } }]) {
    const { store, asked } = play();
    assert.deepEqual(await store.notice(pushed(told)), { store: "google", id: "m1", kind: "other", purchase: null });
    assert.equal(asked.length, 0);
  }
});

test("a notice that is not Google's own to us is refused", async () => {
  const changed = (change: object) => pushed({}, { said: { ...claims, ...change } });
  const refused = [
    changed({ iss: "https://evil" }), changed({ iss: undefined }), changed({ aud: "them" }), changed({ email: "other@x" }), changed({ email_verified: false }), changed({ exp: NOW / 1000 }), changed({ exp: undefined }),
    pushed({}, { kid: "g2" }), pushed({}, { spoilt: true }), pushed({}, { said: "{" }), pushed({}, { body: "{" }), pushed({}, { body: "{}" }), pushed({}, { body: '{"message":{}}' }),
    new Request("https://x/stores/google", { method: "POST" }), new Request("https://x/stores/google", { method: "POST", headers: { authorization: "Bearer x" } }),
  ];
  for (const request of refused) assert.equal(await play().store.notice(request), null);
});
