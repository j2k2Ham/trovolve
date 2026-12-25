import assert from "node:assert/strict";
import { before, beforeEach, test } from "node:test";
import { accounts, type Accounts, type NewDevice } from "../src/accounts.ts";
import type { Pass } from "../src/passes.ts";
import type { Query, Transaction } from "../src/postgres.ts";
import { madeDatabase } from "./database.ts";

let query: Query;
let transaction: Transaction;
let made: Accounts;

before(async () => {
  ({ query, transaction } = await madeDatabase());
  made = accounts(transaction, 3);
});
beforeEach(() => query('delete from neon_auth."user"; delete from accounts'));

const MINUTE = 60_000;
let count = 0;

/** A pass Neon gave some minutes ago, in whole seconds as Neon gives them. */
const passFor = (userId: string, minutesAgo = 0): Pass => ({ userId, issuedAt: new Date(Math.floor(Date.now() / 1000) * 1000 - minutesAgo * MINUTE) });

/** Somebody signed in to Neon Auth just now, with a password changed some minutes ago when one is given. */
async function person(passwordMinutesAgo?: number): Promise<{ id: string; email: string; pass: Pass }> {
  const email = `p${++count}@b.c`;
  const [user] = await query<{ id: string }>('insert into neon_auth."user" (email) values ($1) returning id', [email]);
  await query('insert into neon_auth.session ("userId") values ($1)', [user!.id]);
  if (passwordMinutesAgo !== undefined) await setPassword(user!.id, passwordMinutesAgo);
  return { id: user!.id, email, pass: passFor(user!.id) };
}

const setPassword = (userId: string, minutesAgo = 0) =>
  query(`insert into neon_auth.account ("userId", "providerId", password, "updatedAt") values ($1, 'credential', 'hash', $2)`, [userId, new Date(Date.now() - minutesAgo * MINUTE)]);

const device = (kind: NewDevice["kind"] = "phone", name: string = kind): NewDevice => ({ id: crypto.randomUUID(), kind, name });

/** Signs a device in, and gives the key it was given. */
async function keyFor(pass: Pass, as = device()): Promise<string> {
  const outcome = await made.signIn(pass, as);
  assert.ok(outcome && "key" in outcome);
  return outcome.key;
}

/** Joins a person's sign-in to another's account. */
const join = (user: string, to: string) => query("insert into sign_ins (user_id, account_id) select $1, account_id from sign_ins where user_id = $2", [user, to]);

test("a first sign-in makes the account, and its key reads it", async () => {
  const someone = await person();
  const key = await keyFor(someone.pass);
  assert.match(key, /^[\w-]{43}$/);
  assert.deepEqual(await made.account(key), { email: someone.email, hasPassword: false });
  assert.equal((await query("select 1 from accounts")).length, 1);
});

test("the key itself is not kept", async () => {
  const key = await keyFor((await person()).pass);
  assert.ok(!JSON.stringify(await query("select * from devices")).includes(key));
});

test("a second device joins the same account", async () => {
  const { pass } = await person();
  await keyFor(pass, device("phone", "Mine"));
  await keyFor(pass, device("computer", "Desk"));
  assert.deepEqual((await made.devices(pass))!.map(({ name }) => name).sort(), ["Desk", "Mine"]);
  assert.equal((await query("select 1 from accounts")).length, 1);
});

test("a device signing in again takes no second place, and its old key ends", async () => {
  const { pass } = await person();
  const phone = device();
  const old = await keyFor(pass, phone);
  const key = await keyFor(pass, { ...phone, name: "Renamed" });
  assert.equal(await made.account(old), null);
  assert.ok(await made.account(key));
  assert.deepEqual((await made.devices(pass))!.map(({ name }) => name), ["Renamed"]);
});

test("a fourth phone or tablet is told of the three, and computers do not count", async () => {
  const { pass } = await person();
  for (const kind of ["phone", "tablet", "computer", "phone", "computer"] as const) await keyFor(pass, device(kind));
  const outcome = await made.signIn(pass, device("tablet"));
  assert.ok(outcome && "full" in outcome);
  assert.deepEqual(outcome.full.map(({ kind }) => kind).sort(), ["phone", "phone", "tablet"]);
  await keyFor(pass, device("computer"));

  assert.equal(await made.remove(pass, outcome.full[0]!.id), true);
  await keyFor(pass, device("tablet"));
});

test("one of the three signs in again though the account is full", async () => {
  const { pass } = await person();
  const phone = device();
  await keyFor(pass, phone);
  await keyFor(pass);
  await keyFor(pass);
  await keyFor(pass, phone);
});

test("removing a device ends its key, and only its own account can", async () => {
  const [one, other] = [await person(), await person()];
  const phone = device();
  const key = await keyFor(one.pass, phone);
  await keyFor(other.pass);
  await made.remove(other.pass, phone.id);
  assert.ok(await made.account(key));
  await made.remove(one.pass, phone.id);
  assert.equal(await made.account(key), null);
});

test("signing out ends that device's key alone", async () => {
  const { pass } = await person();
  const [mine, other] = [await keyFor(pass), await keyFor(pass)];
  await made.signOut(mine);
  assert.equal(await made.account(mine), null);
  assert.ok(await made.account(other));
});

test("a password reset ends every device and every pass from before it", async () => {
  const someone = await person(60);
  const old = passFor(someone.id, 5);
  const key = await keyFor(old);
  await query('update neon_auth.account set "updatedAt" = $1 where "userId" = $2', [new Date(Date.now() - MINUTE), someone.id]);
  assert.equal(await made.account(key), null);
  assert.equal(await made.signIn(old, device()), null);
  assert.equal(await made.devices(old), null);
  assert.equal(await made.remove(old, crypto.randomUUID()), false);
  assert.equal(await made.delete(old), null);
  assert.deepEqual(await made.devices(someone.pass), []);
});

test("devices a reset signed out leave their places", async () => {
  const someone = await person(60);
  for (let i = 0; i < 3; i++) await keyFor(passFor(someone.id, 5));
  await query('update neon_auth.account set "updatedAt" = $1', [new Date(Date.now() - MINUTE)]);
  await keyFor(someone.pass);
  assert.equal((await query("select 1 from devices")).length, 1);
});

test("signing in within the second a password was set works", async () => {
  const someone = await person();
  await query(`insert into neon_auth.account ("userId", "providerId", password, "updatedAt") values ($1, 'credential', 'hash', $2)`, [
    someone.id,
    new Date(someone.pass.issuedAt.getTime() + 900),
  ]);
  assert.ok(await made.account(await keyFor(someone.pass)));
});

test("a reset on one sign-in ends the devices of every sign-in of the account", async () => {
  const [one, other] = [await person(), await person(60)];
  await keyFor(one.pass);
  await join(other.id, one.id);
  const key = await keyFor(passFor(one.id, 5));
  assert.ok(await made.account(key));
  await query('update neon_auth.account set "updatedAt" = $1 where "userId" = $2', [new Date(Date.now() - MINUTE), other.id]);
  assert.equal(await made.account(key), null);
  assert.equal(await made.signIn(passFor(one.id, 5), device()), null);
});

test("a closed account opens nothing until its closing ends", async () => {
  const someone = await person();
  const key = await keyFor(someone.pass);
  await query('update neon_auth."user" set banned = true');
  assert.equal(await made.account(key), null);
  assert.equal(await made.signIn(someone.pass, device()), null);
  await query(`update neon_auth."user" set "banExpires" = now() - interval '1 minute'`);
  assert.ok(await made.account(key));
});

test("deleting the account takes every sign-in, device and way in, and nobody else's", async () => {
  const [one, joined, other] = [await person(), await person(60), await person(60)];
  const key = await keyFor(one.pass);
  await join(joined.id, one.id);
  const others = await keyFor(other.pass);
  assert.equal(await made.delete(one.pass), "deleted");
  assert.equal(await made.account(key), null);
  assert.ok(await made.account(others));
  assert.deepEqual(await query('select id from neon_auth."user"'), [{ id: other.id }]);
  for (const table of ["accounts", "sign_ins", "devices", "neon_auth.account", "neon_auth.session"]) assert.equal((await query(`select 1 from ${table}`)).length, 1, table);
  assert.equal(await made.signIn(one.pass, device()), null, "a pass still in date makes no new account");
});

test("a person with no device yet can delete what Neon keeps", async () => {
  assert.equal(await made.delete((await person()).pass), "deleted");
  assert.deepEqual(await query('select 1 from neon_auth."user"'), []);
});

test("deleting asks for a sign-in of the last ten minutes", async () => {
  const someone = await person();
  await query(`update neon_auth.session set "createdAt" = now() - interval '11 minutes'`);
  assert.equal(await made.delete(someone.pass), "stale");
  assert.equal((await query('select 1 from neon_auth."user"')).length, 1);
});

test("an account deleted as a device signs in gives it no key", async () => {
  const someone = await person();
  await keyFor(someone.pass);
  // As when the deletion finishes between the account being found and being held.
  const slow = accounts((work) => transaction((on) => work((text, values) => on(text.includes("for update") ? `${text} and false`.replace("for update and false", "and false for update") : text, values))));
  assert.equal(await slow.signIn(someone.pass, device()), null);
});

test("a password counts for every sign-in of the account, and for nobody else", async () => {
  const [one, other, stranger] = [await person(), await person(60), await person()];
  assert.equal(await made.hasPassword(one.email), false);
  assert.equal(await made.hasPassword(other.email.toUpperCase()), true);
  const key = await keyFor(one.pass);
  await join(other.id, one.id);
  assert.equal(await made.hasPassword(one.email), true);
  assert.equal(await made.hasPassword(stranger.email), false);
  assert.equal(await made.hasPassword("nobody@b.c"), false);
  assert.deepEqual(await made.account(key), { email: one.email, hasPassword: true });
});

test("a password on an address nobody confirmed stops no codes", async () => {
  const someone = await person(60);
  await query('update neon_auth."user" set "emailVerified" = false where id = $1', [someone.id]);
  assert.equal(await made.hasPassword(someone.email), false);
});
