import assert from "node:assert/strict";
import { test } from "node:test";
import { KEYS_KEPT_MS, keptKeys } from "../src/signature.ts";

/** Published keys that change as the test says, with how often they were fetched. */
function published(...kids: string[]) {
  const at = { now: 0, fetched: 0, kids, failing: false };
  const fetchKeys = keptKeys(async () => {
    at.fetched++;
    if (at.failing) throw new Error("out of reach");
    return { keys: at.kids.map((kid) => ({ kid })) };
  }, () => at.now);
  return { at, has: async (kid?: string) => (await fetchKeys(kid)).keys.some((key) => key.kid === kid) };
}

test("published keys are fetched once, until they are old", async () => {
  const { at, has } = published("a");
  assert.deepEqual([await has("a"), await has("a"), at.fetched], [true, true, 1]);
  at.kids = ["b"];
  at.now = KEYS_KEPT_MS;
  assert.deepEqual([await has("a"), at.fetched], [false, 2]);
});

test("a key not among those kept is looked for again at once", async () => {
  const { at, has } = published("a");
  await has("a");
  at.kids = ["a", "b"];
  assert.deepEqual([await has("b"), await has("a"), at.fetched], [true, true, 2]);
});

test("requests that come together share one fetch", async () => {
  const { at, has } = published("a", "b");
  assert.deepEqual([await Promise.all([has("a"), has("b"), has("a")]), at.fetched], [[true, true, true], 1]);
});

test("keys that could not be fetched are asked for again", async () => {
  const { at, has } = published("a");
  at.failing = true;
  await assert.rejects(has("a"), { message: "out of reach" });
  at.failing = false;
  assert.equal(await has("a"), true);
});
