import assert from "node:assert/strict";
import crypto from "node:crypto";
import { before, beforeEach, test } from "node:test";
import { accounts, type Accounts } from "../src/accounts.ts";
import type { Pass } from "../src/passes.ts";
import { isSold, noticed, type Notice, type Purchase } from "../src/plans.ts";
import type { Query, Transaction } from "../src/postgres.ts";
import { madeDatabase } from "./database.ts";

let query: Query;
let transaction: Transaction;
let made: Accounts;
let count = 0;

before(async () => {
  ({ query, transaction } = await madeDatabase());
  made = accounts({ query, transaction });
});
beforeEach(() => query('delete from neon_auth."user"; delete from accounts; delete from store_events'));

const HOUR = 3_600_000;
const from = (hours: number) => new Date(Date.now() + hours * HOUR);

/** Somebody signed in on a phone, with its key and what the stores are told the account is called. */
async function someone(): Promise<{ id: string; pass: Pass; key: string; account: string }> {
  const [user] = await query<{ id: string }>('insert into neon_auth."user" (email) values ($1) returning id', [`q${++count}@b.c`]);
  await query('insert into neon_auth.session ("userId") values ($1)', [user!.id]);
  const pass = { userId: user!.id, issuedAt: new Date(Math.floor(Date.now() / 1000) * 1000) };
  const outcome = await made.signIn(pass, { id: crypto.randomUUID(), kind: "phone", name: "Mine" });
  assert.ok(outcome && "key" in outcome);
  return { id: user!.id, pass, key: outcome.key, account: (await made.account(outcome.key))!.storeId };
}

/** The yearly plan, paid for at Apple, but for what is changed. */
const yearly = (change: Partial<Purchase> = {}): Purchase =>
  ({ store: "apple", id: "1", product: "trovolve.pro.yearly", started: from(-24), until: from(24), trial: false, renews: true, test: true, said: from(0), ...change });
const planFor = async (key: string) => (await made.account(key))!.plan;
const notice = (purchase: Purchase | null, id = "n1"): Notice => ({ store: "apple", id, kind: "DID_RENEW", purchase });

test("only Trovolve's own plans are sold", () => {
  assert.deepEqual(["trovolve.pro.monthly", "other", undefined].map(isSold), [true, false, false]);
});

test("an account has the plan bought for it, until it ends", async () => {
  const { key } = await someone();
  assert.equal(await planFor(key), null);
  const bought = yearly();
  assert.equal(await made.link(key, bought), "linked");
  assert.deepEqual(await planFor(key), { tier: "pro", kind: "yearly", store: "apple", started: bought.started, until: bought.until, renews: true });
  await made.link(key, yearly({ until: from(-1), said: from(1) }));
  assert.equal(await planFor(key), null);
});

test("a trial says so, and Family is Family though on trial", async () => {
  const { key } = await someone();
  await made.link(key, yearly({ trial: true }));
  assert.equal((await planFor(key))!.tier, "trial");
  await made.link(key, yearly({ id: "2", store: "google", product: "trovolve.family.monthly", trial: true }));
  const { tier, kind, store } = (await planFor(key))!;
  assert.deepEqual([tier, kind, store], ["family", "familyMonthly", "google"]);
});

test("the widest of several plans counts", async () => {
  const { key } = await someone();
  for (const [i, product] of ["trovolve.pro.monthly", "trovolve.family.yearly", "trovolve.pro.yearly"].entries()) await made.link(key, yearly({ id: `${i}`, product }));
  assert.equal((await planFor(key))!.kind, "family");
});

test("older word never replaces newer, so a refund stands", async () => {
  const { key } = await someone();
  await made.link(key, yearly());
  await made.link(key, yearly({ until: from(-1), renews: false, said: from(1) }));
  await made.link(key, yearly());
  assert.equal(await planFor(key), null);
});

test("whether it renews is kept while the store does not say, and taken as yes at first", async () => {
  const { key } = await someone();
  await made.link(key, yearly({ renews: undefined }));
  assert.equal((await planFor(key))!.renews, true);
  await made.link(key, yearly({ renews: false }));
  await made.link(key, yearly({ renews: undefined, said: from(1) }));
  assert.equal((await planFor(key))!.renews, false);
});

test("a purchase belongs to the account that has it, and to no second one", async () => {
  const [one, other] = [await someone(), await someone()];
  assert.equal(await made.link(one.key, yearly()), "linked");
  assert.equal(await made.link(other.key, yearly({ said: from(1) })), "elsewhere");
  assert.equal(await planFor(other.key), null);
  // Nor by way of the purchase that took its place.
  assert.equal(await made.link(other.key, yearly({ id: "2", replaces: "1" })), "elsewhere");
  assert.equal(await made.link(one.key, yearly({ id: "2", replaces: "1" })), "linked");
  assert.deepEqual(await query("select id from subscriptions"), [{ id: "2" }]);
});

test("a purchase made for one account is not another's, though never linked", async () => {
  const [one, other] = [await someone(), await someone()];
  assert.equal(await made.link(other.key, yearly({ accountId: one.account })), "elsewhere");
  assert.equal(await made.link(one.key, yearly({ accountId: one.account })), "linked");
  // Of an account since deleted, or of none at all, it is whoever's has it.
  assert.equal(await made.link(other.key, yearly({ id: "2", accountId: crypto.randomUUID() })), "linked");
  assert.equal(await made.link(other.key, yearly({ id: "3", accountId: "not an account" })), "linked");
});

test("a device signed out links nothing", async () => {
  assert.equal(await made.link("gone", yearly()), null);
});

test("deleting the account lets its purchase go to the next", async () => {
  const [one, other] = [await someone(), await someone()];
  await made.link(one.key, yearly({ accountId: one.account }));
  assert.equal(await made.delete(one.pass), "deleted");
  assert.deepEqual(await query("select 1 from subscriptions"), []);
  assert.equal(await made.link(other.key, yearly({ accountId: one.account })), "linked");
});

test("an account with a plan is not joined to another, and one whose plan is over brings it along", async () => {
  const [one, other] = [await someone(), await someone()];
  await made.link(other.key, yearly());
  assert.equal(await made.connect(one.pass, other.pass), "plan");
  assert.ok(await made.account(other.key));
  await query("update subscriptions set until_at = now() - interval '1 hour'");
  assert.equal(await made.connect(one.pass, other.pass), "connected");
  // Renewed after all: it is the joined account's.
  assert.equal(await noticed(transaction, notice(yearly({ said: from(1) }))), "kept");
  assert.equal((await planFor(one.key))!.kind, "yearly");
});

test("a super admin has Pro without buying, for a week at a time, and only while the database says so", async () => {
  const { key, account } = await someone();
  await query("update accounts set super_admin = true where id = $1", [account]);
  const { until, ...plan } = (await planFor(key))!;
  assert.deepEqual(plan, { tier: "pro", kind: null, store: null, started: null, renews: true });
  assert.ok(Math.abs(until.getTime() - from(7 * 24).getTime()) < 60_000);
  await query("update accounts set super_admin = false");
  assert.equal(await planFor(key), null);
});

test("a notice changes the plan of whoever has the purchase, once", async () => {
  const { key } = await someone();
  await made.link(key, yearly());
  assert.equal(await noticed(transaction, notice(yearly({ until: from(-1), renews: false, said: from(1) }))), "kept");
  assert.equal(await planFor(key), null);
  assert.equal(await noticed(transaction, notice(yearly({ said: from(2) }))), "seen");
  assert.equal(await planFor(key), null);
});

test("a notice about a purchase its phone never told of finds the account it was made for", async () => {
  const { key, account } = await someone();
  assert.equal(await noticed(transaction, notice(yearly({ accountId: account }))), "kept");
  assert.equal((await planFor(key))!.kind, "yearly");
});

test("a notice about nobody's purchase, or none, changes nothing", async () => {
  assert.equal(await noticed(transaction, notice(yearly())), "nobody's");
  assert.equal(await noticed(transaction, notice(null, "n2")), "nobody's");
  assert.deepEqual(await query("select 1 from subscriptions"), []);
});

test("a notice that could not be acted on is not taken for seen, and old ones are forgotten", async () => {
  const { account } = await someone();
  await assert.rejects(noticed(transaction, notice(yearly({ accountId: account, until: new Date(NaN) }))));
  await query("insert into store_events (store, id, kind, received_at) values ('apple', 'old', 'TEST', now() - interval '91 days')");
  assert.equal(await noticed(transaction, notice(null)), "nobody's");
  assert.deepEqual(await query("select id from store_events"), [{ id: "n1" }]);
});
