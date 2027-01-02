import assert from "node:assert/strict";
import { before, beforeEach, test } from "node:test";
import { accounts } from "../src/accounts.ts";
import { heldAbout } from "../src/held.ts";
import type { Query, Transaction } from "../src/postgres.ts";
import { madeDatabase } from "./database.ts";

let query: Query;
let transaction: Transaction;

before(async () => void ({ query, transaction } = await madeDatabase()));
beforeEach(() => query('delete from neon_auth."user"; delete from neon_auth.verification; delete from accounts'));

/** Somebody Neon knows, signed in once. */
async function person(email: string): Promise<string> {
  const [user] = await query<{ id: string }>('insert into neon_auth."user" (email, name) values ($1, $2) returning id', [email, `Name of ${email}`]);
  await query(`insert into neon_auth.session ("userId", "ipAddress", "userAgent", token) values ($1, '203.0.113.7', 'Trovolve', 'SECRET-session')`, [user!.id]);
  return user!.id;
}
const code = (email: string) => query(`insert into neon_auth.verification (identifier, value) values ($1, 'SECRET-code')`, [`sign-in-otp-${email}`]);

/** An account opened by two addresses, with a device and a purchase. */
async function whole(one: string, other: string): Promise<void> {
  const [first, second] = [await person(one), await person(other)];
  await query(
    `insert into neon_auth.account ("userId", "providerId", "accountId", password, "accessToken", "updatedAt") values ($1, 'credential', 'c', 'SECRET-password', null, now()), ($2, 'google', 'g-1', null, 'SECRET-token', now())`,
    [first, second],
  );
  const made = accounts({ query, transaction }, 3);
  const phone = await made.signIn({ userId: first, issuedAt: new Date(Date.now() + 1000) }, { id: crypto.randomUUID(), kind: "phone", name: `Phone of ${one}` }, "2026-11-23");
  await made.passForComputer((phone as { key: string }).key);
  const [account] = await query<{ id: string }>("select account_id as id from sign_ins where user_id = $1", [first]);
  await query("insert into sign_ins (user_id, account_id, joined_at) values ($1, $2, now() + interval '1 minute')", [second, account!.id]);
  await query("insert into subscriptions values ('apple', $2, $1, 'trovolve.pro.yearly', now(), now(), false, true, false, now())", [account!.id, `purchase of ${one}`]);
  await code(other);
}

test("everything kept about a person is found by any address of the account, and nothing of anybody else's", async () => {
  await whole("jo@b.c", "jo.other@b.c");
  await whole("al@b.c", "al.other@b.c");
  for (const asked of ["jo@b.c", "JO.Other@b.c"]) {
    const held = (await heldAbout(transaction, asked))!;
    assert.deepEqual(held.signIns.map(({ person }) => [person.email, person.name]), [["jo@b.c", "Name of jo@b.c"], ["jo.other@b.c", "Name of jo.other@b.c"]]);
    assert.deepEqual(held.signIns.map(({ ways }) => ways.map(({ providerId, accountId }) => [providerId, accountId])), [[["credential", "c"]], [["google", "g-1"]]]);
    assert.deepEqual(held.signIns.map(({ sessions }) => sessions.map(({ ipAddress, userAgent }) => [ipAddress, userAgent])), [[["203.0.113.7", "Trovolve"]], [["203.0.113.7", "Trovolve"]]]);
    assert.deepEqual(held.signIns.map(({ codes }) => codes.length), [0, 1]);
    assert.ok(held.account?.created_at);
    assert.equal(held.account.terms_accepted_on, "2026-11-23");
    assert.deepEqual(held.devices.map(({ name }) => name), ["Phone of jo@b.c"]);
    assert.equal(held.computerPasses.length, 1);
    assert.deepEqual(held.purchases.map(({ id }) => id), ["purchase of jo@b.c"]);
    assert.doesNotMatch(JSON.stringify(held), /al@b|al\.other/);
  }
});

test("what would let somebody in is named and not shown", async () => {
  await whole("jo@b.c", "jo.other@b.c");
  const held = (await heldAbout(transaction, "jo@b.c"))!;
  assert.doesNotMatch(JSON.stringify(held), /SECRET/);
  const hidden = "kept, and not shown";
  assert.equal(held.signIns[0]!.ways[0]!.password, hidden);
  assert.equal(held.signIns[0]!.ways[0]!.accessToken, null);
  assert.equal(held.signIns[1]!.ways[0]!.accessToken, hidden);
  assert.equal(held.signIns[0]!.sessions[0]!.token, hidden);
  assert.equal(held.signIns[1]!.codes[0]!.value, hidden);
  assert.equal(held.devices[0]!.key_hash, hidden);
  assert.equal(held.computerPasses[0]!.pass_hash, hidden);
});

test("somebody who never had an account is told of what there is, or that there is nothing", async () => {
  await person("new@b.c");
  const begun = (await heldAbout(transaction, "new@b.c"))!;
  assert.equal(begun.signIns[0]!.person.email, "new@b.c");
  assert.deepEqual([begun.account, begun.devices, begun.computerPasses, begun.purchases], [null, [], [], []]);

  await code("asked@b.c");
  assert.equal((await heldAbout(transaction, "asked@b.c"))!.signIns[0]!.codes.length, 1);
  assert.equal(await heldAbout(transaction, "nobody@b.c"), null);
  // Another address that only ends alike is another person's.
  assert.equal(await heldAbout(transaction, "ked@b.c"), null);
});

test("a table added to the database is looked at for what it holds about a person", async () => {
  const tables = await query<{ name: string }>("select table_name as name from information_schema.tables where table_schema = 'public' order by 1");
  // `store_events` and `migrations` name no person and no account. A new table goes into heldAbout, or here with the reason.
  assert.deepEqual(tables.map(({ name }) => name), ["accounts", "computer_passes", "devices", "migrations", "sign_ins", "store_events", "subscriptions"]);
});
