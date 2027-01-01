import assert from "node:assert/strict";
import crypto from "node:crypto";
import { test } from "node:test";
import type { Accounts } from "../src/accounts.ts";
import type { Email } from "../src/emails.ts";
import { accountsServer, type Outside } from "../src/handler.ts";
import { resend } from "../src/resend.ts";

const NOW = 1_800_000_000_000;
const { publicKey, privateKey } = crypto.generateKeyPairSync("ed25519");
const b64 = (text: string) => Buffer.from(text).toString("base64url");

/** A notice signed as Neon signs its own, with any header changed or taken away. */
function notice(type: string, change: Record<string, string | null> = {}, event = "send.otp", at = String(NOW)): Request {
  const body = JSON.stringify({ event_id: "e1", event_type: event, user: { email: "a@b.c" }, event_data: { otp_code: "123456", otp_type: type } });
  const head = b64('{"alg":"EdDSA"}');
  const signature = crypto.sign(null, Buffer.from(`${head}.${b64(`${at}.${b64(body)}`)}`), privateKey).toString("base64url");
  const headers = new Headers({
    "neon-better-auth-signature": `${head}..${signature}`,
    "neon-better-auth-signature-kid": "k1",
    "neon-better-auth-timestamp": at,
  });
  for (const [name, value] of Object.entries(change)) value === null ? headers.delete(name) : headers.set(name, value);
  return new Request("https://x/neon-auth", { method: "POST", body, headers });
}

/** The server with the outside world stood in for, and what it sent and logged. */
function server(accounts: Partial<Accounts> = {}, change: Partial<Outside> = {}) {
  const sent: { email: Email; id: string }[] = [];
  const log: string[] = [];
  const answer = accountsServer({
    fetchKeys: async () => ({ keys: [{ ...publicKey.export({ format: "jwk" }), kid: "k1" }] }),
    accounts: { hasPassword: async () => false, ...accounts } as Accounts,
    apple: { purchase: async () => null, notice: async () => null },
    google: null,
    takeBack: null,
    noticed: async () => "kept",
    issuer: "https://neon",
    send: async (email, id) => void sent.push({ email, id }),
    now: () => NOW,
    log: (line) => log.push(line),
    ...change,
  });
  return { answer, sent, log };
}

test("a sign-in code goes to an account with no password", async () => {
  const { answer, sent, log } = server();
  assert.equal((await answer(notice("sign-in"))).status, 204);
  assert.equal(sent[0]!.id, "e1");
  assert.equal(sent[0]!.email.to, "a@b.c");
  assert.match(sent[0]!.email.text, /to sign in:\n\n123456/);
  assert.ok(!log.join().includes("123456") && !log.join().includes("a@b.c"));
});

test("an account with a password is sent no sign-in code", async () => {
  const { answer, sent } = server({ hasPassword: async () => true });
  assert.equal((await answer(notice("sign-in"))).status, 204);
  assert.match(sent[0]!.email.subject, /uses a password/);
  assert.ok(!JSON.stringify(sent).includes("123456"));
});

test("a password code goes to an account with a password", async () => {
  const { answer, sent } = server({ hasPassword: async () => true });
  await answer(notice("forget-password"));
  assert.match(sent[0]!.email.text, /set your password:\n\n123456/);
});

test("a code that would confirm an address with a stranger's password goes to nobody", async () => {
  const { answer, sent } = server();
  assert.equal((await answer(notice("email-verification"))).status, 204);
  assert.equal(sent.length, 0);
});

test("no code goes when the account cannot be looked up", async () => {
  const { answer, sent } = server({ hasPassword: async () => { throw new Error("down"); } });
  assert.equal((await answer(notice("sign-in"))).status, 502);
  assert.equal(sent.length, 0);
});

test("an email that cannot be sent is in the log without the address, and Neon is asked to try again", async () => {
  const failures: [Error, string][] = [
    [Object.assign(new Error("a@b.c 123456"), { code: "Resend answered 500" }), "Resend answered 500"],
    [new DOMException("a@b.c", "TimeoutError"), "TimeoutError"],
    [new TypeError("a@b.c"), "TypeError"],
  ];
  for (const [error, said] of failures) {
    const { answer, log } = server({}, { send: async () => { throw error; } });
    assert.equal((await answer(notice("sign-in"))).status, 502);
    assert.deepEqual(log, [`sign-in: not sent: ${said}`]);
  }
  const { answer, log } = server({ hasPassword: async () => { throw Object.assign(new Error("a@b.c"), { code: "57P01" }); } });
  await answer(notice("sign-in"));
  assert.deepEqual(log, ["sign-in: not sent: 57P01"]);
});

test("a notice sent again, as when the first answer was lost, sends one email", async () => {
  // Resend's own promise, stood in for: one email for each id.
  const emails = new Map<string, string>();
  let lost = true;
  const send = resend("key", "me", async (_, init) => {
    emails.set((init!.headers as Record<string, string>)["Idempotency-Key"]!, init!.body as string);
    if (lost) throw new DOMException("too slow", "TimeoutError");
    return new Response("{}");
  });
  const { answer } = server({}, { send });
  assert.equal((await answer(notice("sign-in"))).status, 502);
  lost = false;
  assert.equal((await answer(notice("sign-in"))).status, 204);
  assert.equal(emails.size, 1);
});

test("any other notice is taken and nothing is sent", async () => {
  const { answer, sent } = server();
  assert.equal((await answer(notice("sign-in", {}, "user.created"))).status, 204);
  assert.equal(sent.length, 0);
});

test("a notice that is not Neon's is refused", async () => {
  const { answer, sent } = server();
  const other = notice("forget-password").headers.get("neon-better-auth-signature")!;
  const refused = [
    notice("sign-in", { "neon-better-auth-signature": null }),
    notice("sign-in", { "neon-better-auth-signature-kid": null }),
    notice("sign-in", { "neon-better-auth-timestamp": null }),
    notice("sign-in", { "neon-better-auth-signature-kid": "k2" }),
    notice("sign-in", { "neon-better-auth-signature": "a.b" }),
    notice("sign-in", { "neon-better-auth-signature": "a.b.c" }),
    notice("sign-in", { "neon-better-auth-signature": other }),
    notice("sign-in", {}, "send.otp", "soon"),
    notice("sign-in", {}, "send.otp", String(NOW - 5 * 60_000 - 1)),
    notice("sign-in", {}, "send.otp", String(NOW + 5 * 60_000 + 1)),
  ];
  for (const request of refused) assert.equal((await answer(request)).status, 401);
  assert.equal(sent.length, 0);
});

test("a browser coming back from Google is handed on", async () => {
  assert.equal((await server().answer(new Request("https://x/return?port=47999&ticket=abcdefghijklmnop"))).status, 302);
});

test("a device is answered, with Neon's pass checked", async () => {
  const { answer } = server({ account: async (key) => (key === "k" ? { storeId: "s", plan: null, email: "a@b.c", hasPassword: false, signIns: [] } : null) });
  assert.equal((await answer(new Request("https://x/account", { headers: { authorization: "Bearer k" } }))).status, 200);
  assert.equal((await answer(new Request("https://x/devices", { headers: { authorization: "Bearer a.b.c" } }))).status, 401);
});

test("a database that fails is said without what it was given", async () => {
  const failing = (error: Error) => server({ account: async () => { throw error; } });
  for (const [error, said] of [[Object.assign(new Error("a@b.c"), { code: "57P01" }), "57P01"], [new TypeError("a@b.c"), "TypeError"]] as const) {
    const { answer, log } = failing(error);
    assert.equal((await answer(new Request("https://x/account"))).status, 503);
    assert.deepEqual(log, [`GET device: failed: ${said}`]);
  }
});

test("anything else is not found", async () => {
  const { answer } = server();
  assert.equal((await answer(new Request("https://x/neon-auth"))).status, 404);
  assert.equal((await answer(new Request("https://x/", { method: "POST" }))).status, 404);
  assert.equal((await answer(new Request("https://x/return?port=47999", { method: "POST" }))).status, 404);
});

test("Resend is asked once for each notice, and a refusal is an error without the address", async () => {
  const asked: RequestInit[] = [];
  const email = { to: "a@b.c", subject: "s", text: "t" };
  const send = (status: number) => resend("key", "me", async (_, init) => (asked.push(init!), new Response("a@b.c", { status })));
  await send(200)(email, "e1");
  assert.equal((asked[0]!.headers as Record<string, string>)["Idempotency-Key"], "e1");
  assert.deepEqual(JSON.parse(asked[0]!.body as string), { from: "me", to: ["a@b.c"], subject: "s", text: "t" });
  assert.ok(asked[0]!.signal instanceof AbortSignal);
  await assert.rejects(send(403)(email, "e1"), { message: "Resend refused the email", code: "Resend answered 403" });
});

test("the stores' notices are acted on once vouched for, and refused otherwise", async () => {
  const told = (store: string, body = '{"signedPayload":"signed"}') => new Request(`https://x/stores/${store}`, { method: "POST", body });
  const about = (store: "apple" | "google") => ({ store, id: "n", kind: "K", purchase: null });
  const apple = { purchase: async () => null, notice: async (signed: string) => (signed === "signed" ? about("apple") : null) };
  const google = { purchase: async () => null, notice: async () => about("google") };
  const { answer, log } = server({}, { apple, google });
  assert.equal((await answer(told("apple"))).status, 204);
  assert.equal((await answer(told("google"))).status, 204);
  assert.deepEqual(log, ["apple notice K: kept", "google notice K: kept"]);
  for (const body of ["{", "null", "{}", '{"signedPayload":"forged"}']) assert.equal((await answer(told("apple", body))).status, 401);
  assert.equal((await server().answer(told("google"))).status, 401);
  assert.equal((await answer(new Request("https://x/stores/apple"))).status, 404);
});

test("a notice that could not be acted on is sent again by its store", async () => {
  for (const [error, said] of [[Object.assign(new Error("a@b.c"), { code: "57P01" }), "57P01"], [new TypeError("a@b.c"), "TypeError"]] as const) {
    const apple = { purchase: async () => null, notice: async () => { throw error; } };
    const { answer, log } = server({}, { apple });
    assert.equal((await answer(new Request("https://x/stores/apple", { method: "POST", body: '{"signedPayload":"s"}' }))).status, 503);
    assert.deepEqual(log, [`apple notice: failed: ${said}`]);
  }
});
