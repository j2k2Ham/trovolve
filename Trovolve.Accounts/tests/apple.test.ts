import assert from "node:assert/strict";
import { test } from "node:test";
import { VerificationException, VerificationStatus } from "@apple/app-store-server-library";
import { appleStore, appleVerifiers, type AppleVerifier } from "../src/apple.ts";

const AT = 1_800_000_000_000;
const DAY = 86_400_000;
const bought = { productId: "trovolve.pro.yearly", originalTransactionId: "10", purchaseDate: AT, expiresDate: AT + 7 * DAY, signedDate: AT, environment: "Sandbox", appAccountToken: "a", offerDiscountType: "FREE_TRIAL" };
const renewal = { originalTransactionId: "10", autoRenewStatus: 0, signedDate: AT + 5 };

/** A verifier for which these words stand for these signed things; anything else it refuses. */
const taking = (signed: Record<string, unknown>, refusal: Error = new VerificationException(VerificationStatus.VERIFICATION_FAILURE)): AppleVerifier => {
  const read = async (word: string) => { if (word in signed) return signed[word]; throw refusal; };
  return { verifyAndDecodeTransaction: read, verifyAndDecodeRenewalInfo: read, verifyAndDecodeNotification: read } as AppleVerifier;
};
const store = (signed: Record<string, unknown>) => appleStore([taking(signed)]);

test("a signed purchase is read, with its renewal", async () => {
  assert.deepEqual(await store({ t: bought, r: renewal }).purchase("t", "r"), {
    store: "apple", id: "10", accountId: "a", product: "trovolve.pro.yearly", started: new Date(AT), until: new Date(AT + 7 * DAY),
    trial: true, renews: false, test: true, said: new Date(AT + 5),
  });
});

test("without a renewal of its own, whether it renews is not known", async () => {
  const signed = { t: { ...bought, offerDiscountType: undefined, environment: "Production" }, other: { ...renewal, originalTransactionId: "11" }, mute: { originalTransactionId: "10" } };
  for (const word of [undefined, "other", "mute", "forged"]) {
    const read = await store(signed).purchase("t", word);
    assert.deepEqual([read!.renews, read!.trial, read!.test, read!.said], [undefined, false, false, new Date(AT)]);
  }
});

test("a payment that failed is waited for, and a refund ends it", async () => {
  const signed = { t: bought, late: { ...renewal, autoRenewStatus: 1, gracePeriodExpiresDate: AT + 20 * DAY }, back: { ...bought, revocationDate: AT + DAY } };
  const waiting = await store(signed).purchase("t", "late");
  assert.deepEqual([waiting!.until, waiting!.renews], [new Date(AT + 20 * DAY), true]);
  const refunded = await store(signed).purchase("back", "late");
  assert.deepEqual([refunded!.until, refunded!.renews], [new Date(AT + DAY), false]);
});

test("what is not one of Trovolve's subscriptions is none", async () => {
  for (const missing of ["productId", "originalTransactionId", "expiresDate", "purchaseDate", "signedDate"]) assert.equal(await store({ t: { ...bought, [missing]: undefined } }).purchase("t"), null, missing);
  assert.equal(await store({ t: { ...bought, productId: "other" } }).purchase("t"), null);
  assert.equal(await store({}).purchase("forged"), null);
});

test("a test purchase is taken by the second verifier, and Apple out of reach is no refusal", async () => {
  assert.equal((await appleStore([taking({}), taking({ t: bought })]).purchase("t"))!.id, "10");
  for (const error of [new VerificationException(VerificationStatus.RETRYABLE_VERIFICATION_FAILURE), new TypeError("a fault")])
    await assert.rejects(appleStore([taking({}, error), taking({ t: bought })]).purchase("t"), error);
});

test("a notice carries the purchase as it now is", async () => {
  const signed = {
    n: { notificationUUID: "u", notificationType: "REFUND", data: { signedTransactionInfo: "t", signedRenewalInfo: "r" } }, t: bought, r: renewal,
    test: { notificationUUID: "u2", notificationType: "TEST" }, unnamed: { notificationType: "TEST" },
  };
  const notice = await store(signed).notice("n");
  assert.deepEqual([notice!.store, notice!.id, notice!.kind, notice!.purchase!.id], ["apple", "u", "REFUND", "10"]);
  assert.deepEqual(await store(signed).notice("test"), { store: "apple", id: "u2", kind: "TEST", purchase: null });
  assert.equal(await store(signed).notice("unnamed"), null);
  assert.equal(await store(signed).notice("forged"), null);
});

test("Apple's own library refuses what Apple did not sign, for test purchases and real ones", async () => {
  assert.equal(appleVerifiers(undefined).length, 1);
  assert.equal(appleVerifiers("123").length, 2);
  const part = (value: unknown) => Buffer.from(JSON.stringify(value)).toString("base64url");
  const forged = (head: object) => `${part({ alg: "ES256", ...head })}.${part({ ...bought, bundleId: "com.lostcreekforge.trovolve" })}.${part("signature")}`;
  for (const word of ["", "x", forged({}), forged({ x5c: ["a", "b", "c"] })]) assert.equal(await appleStore(appleVerifiers("123")).purchase(word), null);
});
