import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { DEVICES_PER_ACCOUNT, hasRoomFor } from "../src/devices.ts";

test("the limit is product.json's", () => {
  assert.equal(DEVICES_PER_ACCOUNT, JSON.parse(readFileSync(new URL("../../product.json", import.meta.url), "utf8")).devicesPerAccount);
  assert.ok(Number.isInteger(DEVICES_PER_ACCOUNT) && DEVICES_PER_ACCOUNT >= 1);
});

test("phones and tablets are let in up to the limit", () => {
  assert.equal(hasRoomFor("phone", ["phone", "tablet"], 3), true);
  assert.equal(hasRoomFor("tablet", ["phone", "tablet", "phone"], 3), false);
  assert.equal(hasRoomFor("phone", Array(DEVICES_PER_ACCOUNT).fill("phone")), false);
});

test("a computer takes no place, and always has room", () => {
  assert.equal(hasRoomFor("phone", ["computer", "computer", "phone", "phone"], 3), true);
  assert.equal(hasRoomFor("computer", ["phone", "phone", "phone"], 3), true);
});
