import assert from "node:assert/strict";
import crypto from "node:crypto";
import { test } from "node:test";
import { readPass } from "../src/passes.ts";

const NOW = 1_800_000_000_000;
const ISSUER = "https://neon";
const { publicKey, privateKey } = crypto.generateKeyPairSync("ed25519");
const rsa = crypto.generateKeyPairSync("rsa", { modulusLength: 2048 });
const keys = [
  { ...rsa.publicKey.export({ format: "jwk" }), kid: "rsa" },
  { ...crypto.generateKeyPairSync("x25519").publicKey.export({ format: "jwk" }), kid: "x" },
  { ...publicKey.export({ format: "jwk" }), kid: "k1" },
];
const claims = { iss: ISSUER, aud: ISSUER, sub: "u1", iat: NOW / 1000 - 60, exp: NOW / 1000 + 60 };
const part = (value: unknown) => Buffer.from(typeof value === "string" ? value : JSON.stringify(value)).toString("base64url");

/** A pass with these claims and head, signed with this key. */
function pass(said: unknown = claims, head: unknown = { alg: "EdDSA", kid: "k1" }, key = privateKey): string {
  const signed = `${part(head)}.${part(said)}`;
  return `${signed}.${crypto.sign(key === rsa.privateKey ? "sha256" : null, Buffer.from(signed), key).toString("base64url")}`;
}
const read = (token: string) => readPass(token, async () => ({ keys }), ISSUER, NOW);

test("a pass Neon gave says who it is for and when it was given", async () => {
  assert.deepEqual(await read(pass()), { userId: "u1", issuedAt: new Date(NOW - 60_000) });
});

test("a pass that is not Neon's, not for Trovolve or run out is refused", async () => {
  const [head, body, signature] = pass().split(".") as [string, string, string];
  const refused = {
    "no pass": "",
    "two parts": `${head}.${body}`,
    "four parts": `${pass()}.x`,
    "no signature": `${head}.${body}.`,
    "a head that is not JSON": pass(claims, "{"),
    "a head that is null": pass(claims, "null"),
    "a key Neon has not": pass(claims, { alg: "EdDSA", kid: "k2" }),
    "no key named": pass(claims, { alg: "EdDSA" }),
    "another kind of key": pass(claims, { alg: "RS256", kid: "rsa" }, rsa.privateKey),
    "a key that does not sign": pass(claims, { alg: "EdDSA", kid: "x" }),
    "somebody else's signature": pass(claims, undefined, crypto.generateKeyPairSync("ed25519").privateKey),
    "other claims under the signature": `${head}.${part({ ...claims, sub: "u2" })}.${signature}`,
    "claims that are not JSON": pass("{"),
    "another giver": pass({ ...claims, iss: "https://other" }),
    "another taker": pass({ ...claims, aud: "https://other" }),
    "run out": pass({ ...claims, exp: NOW / 1000 }),
    "never running out": pass({ ...claims, exp: undefined }),
    "nobody": pass({ ...claims, sub: undefined }),
    "no time given": pass({ ...claims, iat: undefined }),
  };
  for (const [why, token] of Object.entries(refused)) assert.equal(await read(token), null, why);
});
