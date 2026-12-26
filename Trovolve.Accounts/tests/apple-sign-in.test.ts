import assert from "node:assert/strict";
import crypto from "node:crypto";
import { test } from "node:test";
import { takingBack } from "../src/apple-sign-in.ts";

const NOW = 1_800_000_000_000;
const { publicKey, privateKey } = crypto.generateKeyPairSync("ec", { namedCurve: "P-256" });
const settings = { key: privateKey.export({ type: "pkcs8", format: "pem" }) as string, keyId: "KEY", teamId: "TEAM" };

/** Takes a sign-in back from an Apple that answers as told, and says what it was asked and what was logged. */
async function takeBack(apple: () => Promise<Response>) {
  const asked: { url: string; init: RequestInit }[] = [];
  const log: string[] = [];
  const done = await takingBack(settings, async (url, init) => (asked.push({ url: String(url), init: init! }), apple()), () => NOW, (line) => log.push(line))("the-token");
  return { done, asked, log };
}

test("Apple is told by the token, with proof that it is Trovolve asking", async () => {
  const { done, asked, log } = await takeBack(async () => new Response());
  assert.equal(done, true);
  assert.deepEqual(log, []);
  assert.equal(asked[0]!.url, "https://appleid.apple.com/auth/revoke");
  assert.equal(asked[0]!.init.method, "POST");
  const { client_secret: secret, ...said } = Object.fromEntries(asked[0]!.init.body as URLSearchParams);
  assert.deepEqual(said, { client_id: "com.lostcreekforge.trovolve.signin", token: "the-token", token_type_hint: "access_token" });

  const [head, body, signature] = secret!.split(".") as [string, string, string];
  const part = (text: string) => JSON.parse(Buffer.from(text, "base64url").toString());
  assert.deepEqual(part(head), { alg: "ES256", kid: "KEY" });
  assert.deepEqual(part(body), { iss: "TEAM", iat: NOW / 1000, exp: NOW / 1000 + 300, aud: "https://appleid.apple.com", sub: "com.lostcreekforge.trovolve.signin" });
  assert.ok(crypto.verify("sha256", Buffer.from(`${head}.${body}`), { key: publicKey, dsaEncoding: "ieee-p1363" }, Buffer.from(signature, "base64url")));
});

test("an Apple that refuses or cannot be reached is logged, and never the token", async () => {
  const refused = await takeBack(async () => Response.json({ error: "invalid_client" }, { status: 400 }));
  assert.deepEqual([refused.done, refused.log], [false, ["apple sign-in: not taken back: 400 invalid_client"]]);
  for (const answer of [new Response("<html>", { status: 502 }), Response.json({}, { status: 502 })]) {
    const unclear = await takeBack(async () => answer);
    assert.deepEqual([unclear.done, unclear.log], [false, ["apple sign-in: not taken back: 502"]]);
  }
  const away = await takeBack(async () => { throw new DOMException("the-token", "TimeoutError"); });
  assert.deepEqual([away.done, away.log], [false, ["apple sign-in: not taken back: TimeoutError"]]);
});
