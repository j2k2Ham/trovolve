import assert from "node:assert/strict";
import { test } from "node:test";
import { handOn } from "../src/return.ts";

const from = (query: string) => handOn(new URL(`https://x/return?${query}`));

test("the browser is handed on to the program on this computer, with the answer", () => {
  const answer = from("port=47999&neon_auth_session_verifier=a%2Bb");
  assert.equal(answer.status, 302);
  assert.equal(answer.headers.get("location"), "http://127.0.0.1:47999/signed-in?neon_auth_session_verifier=a%2Bb");
  assert.equal(answer.headers.get("cache-control"), "no-store");
  assert.equal(answer.headers.get("referrer-policy"), "no-referrer");
});

test("a sign-in that did not work says why, and nothing else is carried", () => {
  assert.equal(from("port=47999&error=access_denied&next=https://evil").headers.get("location"), "http://127.0.0.1:47999/signed-in?error=access_denied");
});

test("only a port of this computer is taken", () => {
  for (const port of ["", "80", "1023", "65536", "123456", "47999@evil.com", "47999/x", "abcd"])
    assert.equal(from(`port=${encodeURIComponent(port)}`).status, 400, port);
  assert.equal(from("").status, 400);
});
