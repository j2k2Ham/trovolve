import assert from "node:assert/strict";
import { test } from "node:test";
import { handOn } from "../src/return.ts";

const TICKET = "abcdefghijklmnopqrstuvwxyz-_0123";
const from = (query: string) => handOn(new URL(`https://x/return?${query}`));

test("the browser is handed on to the program on this computer, with the answer", () => {
  const answer = from(`port=47999&ticket=${TICKET}&neon_auth_session_verifier=a%2Bb`);
  assert.equal(answer.status, 302);
  assert.equal(answer.headers.get("location"), `http://127.0.0.1:47999/api/account/browser/back?ticket=${TICKET}&neon_auth_session_verifier=a%2Bb`);
  assert.equal(answer.headers.get("cache-control"), "no-store");
  assert.equal(answer.headers.get("referrer-policy"), "no-referrer");
});

test("a sign-in that did not work says why, and nothing else is carried", () => {
  assert.equal(from(`port=47999&ticket=${TICKET}&error=access_denied&next=https://evil`).headers.get("location"), `http://127.0.0.1:47999/api/account/browser/back?ticket=${TICKET}&error=access_denied`);
});

test("with no port, a phone hands the browser back to its own app", () => {
  const app = "com.lostcreekforge.trovolve.auth:/account";
  assert.equal(from(`ticket=${TICKET}&neon_auth_session_verifier=a%2Bb`).headers.get("location"), `${app}?ticket=${TICKET}&neon_auth_session_verifier=a%2Bb`);
  assert.equal(from(`ticket=${TICKET}&error=access_denied&next=https://evil`).headers.get("location"), `${app}?ticket=${TICKET}&error=access_denied`);
  assert.equal(from("ticket=short").status, 400);
});

test("only a port of this computer is taken", () => {
  for (const port of ["", "80", "1023", "65536", "123456", "47999@evil.com", "47999/x", "abcd"])
    assert.equal(from(`ticket=${TICKET}&port=${encodeURIComponent(port)}`).status, 400, port);
});

test("only a ticket such as the program makes is carried", () => {
  for (const ticket of ["", "short", "a".repeat(65), "abcdefghijklmnop&error=x", "abcdefghijklmnop#x"])
    assert.equal(from(`port=47999&ticket=${encodeURIComponent(ticket)}`).status, 400, ticket);
  assert.equal(from("port=47999").status, 400);
});
