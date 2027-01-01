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
  made = accounts({ query, transaction }, 3);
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
  const { storeId, ...read } = (await made.account(key))!;
  assert.match(storeId, /^[0-9a-f-]{36}$/);
  assert.deepEqual(read, { plan: null, email: someone.email, hasPassword: false, signIns: [{ email: someone.email, password: false, google: false, apple: false }] });
  assert.equal((await query("select 1 from accounts")).length, 1);
});

/** The day the one account there is has for the terms of use. */
const termsDay = async () => (await query<{ day: string | null }>("select terms_accepted_on::text as day from accounts"))[0]!.day;

test("the account keeps the first day its person accepted the terms", async () => {
  const { pass } = await person();
  await keyFor(pass);
  assert.equal(await termsDay(), null);
  for (const [said, kept] of [["2026-12-03", "2026-12-03"], ["2026-11-30", "2026-11-30"], ["2026-12-25", "2026-11-30"], [undefined, "2026-11-30"]] as const) {
    await made.signIn(pass, device("computer"), said);
    assert.equal(await termsDay(), kept);
  }
});

test("two accounts that become one keep the earlier day", async () => {
  for (const [mine, theirs] of [["2026-12-03", "2026-11-30"], ["2026-11-30", "2026-12-03"], ["2026-11-30", undefined], [undefined, "2026-11-30"]] as const) {
    await query("delete from accounts");
    const [one, other] = [await person(), await person()];
    await made.signIn(one.pass, device(), mine);
    await made.signIn(other.pass, device(), theirs);
    assert.equal(await made.connect(one.pass, other.pass), "connected");
    assert.equal(await termsDay(), "2026-11-30");
  }
});

test("a device reads its account in one trip, and when it was last seen is written once an hour", async () => {
  const phone = device();
  const key = await keyFor((await person()).pass, phone);
  let trips = 0;
  const counted = accounts({ query: (text, values) => (trips++, query(text, values)), transaction: () => assert.fail("a transaction takes three trips") });
  const age = (minutes: number) => query("update devices set seen_at = now() - make_interval(mins => $1)", [minutes]);
  const minutes = async () => (await query<{ minutes: number }>("select round(extract(epoch from now() - seen_at) / 60)::int as minutes from devices"))[0]!.minutes;
  await age(50);
  assert.ok(await counted.account(key));
  assert.equal(await minutes(), 50);
  await age(70);
  assert.ok(await counted.account(key));
  assert.equal(await minutes(), 0);
  assert.equal(trips, 2);
});

test("whether a device is signed in is known by its key", async () => {
  const one = await person();
  const phone = device();
  const key = await keyFor(one.pass, phone);
  assert.equal(await made.isSignedIn(key), true);
  await made.remove(one.pass, phone.id);
  assert.equal(await made.isSignedIn(key), false);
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
  await query("update sign_ins set joined_at = now() - interval '1 hour'");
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
  assert.deepEqual(await made.delete(one.pass), { ownApple: false, otherApple: false });
  assert.equal(await made.account(key), null);
  assert.ok(await made.account(others));
  assert.deepEqual(await query('select id from neon_auth."user"'), [{ id: other.id }]);
  for (const table of ["accounts", "sign_ins", "devices", "neon_auth.account", "neon_auth.session"]) assert.equal((await query(`select 1 from ${table}`)).length, 1, table);
  assert.equal(await made.signIn(one.pass, device()), null, "a pass still in date makes no new account");
});

test("a person with no device yet can delete what Neon keeps", async () => {
  assert.ok(await made.delete((await person()).pass));
  assert.deepEqual(await query('select 1 from neon_auth."user"'), []);
});

test("deleting says which of the sign-ins were with Apple", async () => {
  const withApple = ({ id }: { id: string }) => query(`insert into neon_auth.account ("userId", "providerId", "updatedAt") values ($1, 'apple', now())`, [id]);
  const [own, one, joined] = [await person(), await person(), await person()];
  await withApple(own);
  assert.deepEqual(await made.delete(own.pass), { ownApple: true, otherApple: false });

  await keyFor(one.pass);
  await join(joined.id, one.id);
  await withApple(joined);
  assert.deepEqual(await made.delete(one.pass), { ownApple: false, otherApple: true });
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
  const slow = accounts({ query, transaction: (work) => transaction((on) => work((text, values) => on(text.includes("for update") ? `${text} and false`.replace("for update and false", "and false for update") : text, values))) });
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
  const read = await made.account(key);
  assert.deepEqual([read!.email, read!.hasPassword, read!.signIns.map(({ password }) => password)], [one.email, true, [false, true]]);
});

test("a password on an address nobody confirmed stops no codes", async () => {
  const someone = await person(60);
  await query('update neon_auth."user" set "emailVerified" = false where id = $1', [someone.id]);
  assert.equal(await made.hasPassword(someone.email), false);
});

/** Marks a person as having signed in with Google or Apple. */
const withProvider = (userId: string, name: string) => query(`insert into neon_auth.account ("userId", "providerId", "updatedAt") values ($1, $2, now())`, [userId, name]);

test("a sign-in connected opens the same account, and both are listed", async () => {
  const [one, google] = [await person(60), await person()];
  await withProvider(google.id, "google");
  await withProvider(one.id, "apple");
  const key = await keyFor(one.pass);
  assert.equal(await made.connect(one.pass, google.pass), "connected");
  assert.equal(await made.connect(one.pass, google.pass), "connected", "connected already");
  assert.equal(await made.connect(one.pass, one.pass), "connected", "Google with the account's own address");
  assert.deepEqual((await made.account(key))!.signIns, [
    { email: one.email, password: true, google: false, apple: true },
    { email: google.email, password: false, google: true, apple: false },
  ]);
  await keyFor(google.pass, device("computer", "By Google"));
  assert.equal((await made.devices(one.pass))!.length, 2);
  assert.equal((await query("select 1 from accounts")).length, 1);
});

test("an account the other had of its own ends, its sign-ins coming along and its devices signed out", async () => {
  const [one, other, others] = [await person(), await person(), await person()];
  const [key, gone] = [await keyFor(one.pass), await keyFor(other.pass)];
  await join(others.id, other.id);
  assert.equal(await made.connect(one.pass, other.pass), "connected");
  assert.ok(await made.account(key));
  assert.equal(await made.account(gone), null);
  assert.equal((await query("select 1 from accounts")).length, 1);
  assert.equal((await made.account(await keyFor(others.pass)))!.signIns.length, 3);
});

test("connecting needs both signed in lately, and an account to connect to", async () => {
  const [one, other] = [await person(), await person()];
  assert.equal(await made.fresh(one.pass), null);
  assert.equal(await made.connect(one.pass, other.pass), null);
  await keyFor(one.pass);
  assert.equal(await made.fresh(one.pass), true);
  assert.equal(await made.connect(one.pass, passFor(crypto.randomUUID())), null);
  const age = (user: string, minutes: number) => query('update neon_auth.session set "createdAt" = now() - make_interval(mins => $2) where "userId" = $1', [user, minutes]);
  await age(other.id, 11);
  assert.equal(await made.connect(one.pass, other.pass), "stale");
  await age(other.id, 0);
  await age(one.id, 11);
  assert.equal(await made.fresh(one.pass), false);
  assert.equal(await made.connect(one.pass, other.pass), "stale");
  assert.equal((await query("select 1 from sign_ins")).length, 1);
});

test("an account deleted as another sign-in is connected joins nothing", async () => {
  const [one, other] = [await person(), await person()];
  await keyFor(one.pass);
  const slow = accounts({ query, transaction: (work) => transaction((on) => work((text, values) => on(text.includes("for update") ? text.replace("order by", "and false order by") : text, values))) });
  assert.equal(await slow.connect(one.pass, other.pass), null);
  assert.equal((await query("select 1 from sign_ins")).length, 1);
});

test("a password from before its sign-in was connected signs no device out, and one changed since does", async () => {
  const [one, other] = [await person(), await person(1)];
  const key = await keyFor(passFor(one.id, 5));
  assert.equal(await made.connect(one.pass, other.pass), "connected");
  assert.ok(await made.account(key));
  await query('update neon_auth.account set "updatedAt" = now() where "userId" = $1', [other.id]);
  assert.equal(await made.account(key), null);
});

test("a password reset ends the sessions of every other sign-in from before it", async () => {
  const [one, google] = [await person(60), await person()];
  await keyFor(one.pass);
  assert.equal(await made.connect(one.pass, google.pass), "connected");
  await query('update neon_auth.account set "updatedAt" = now() where "userId" = $1', [one.id]);
  // Neon gave this pass after the reset, from a session of before it.
  const late = { userId: google.id, issuedAt: new Date(Date.now() + 2000) };
  assert.equal(await made.devices(late), null);
  assert.deepEqual(await query('select 1 from neon_auth.session where "userId" = $1', [google.id]), []);
  assert.equal((await query('select 1 from neon_auth.session where "userId" = $1', [one.id])).length, 1, "its own user's are Neon's to end");

  // Signed in again since, by Google, the account opens, though another old session is only now ended.
  await query(`insert into neon_auth.session ("userId", "createdAt") values ($1, now()), ($1, now() - interval '1 day')`, [google.id]);
  assert.ok(await made.devices(late));
  assert.equal((await query('select 1 from neon_auth.session where "userId" = $1', [google.id])).length, 1);
});

/** The pass a phone's key is given for a computer. */
async function computerPass(key: string): Promise<string> {
  const outcome = await made.passForComputer(key);
  assert.ok(outcome && outcome !== "computer");
  return outcome.pass;
}

test("a phone's pass signs a computer in to its account, once, with a key of its own", async () => {
  const someone = await person();
  const phone = await keyFor(someone.pass);
  const pass = await computerPass(phone);
  assert.match(pass, /^[\w-]{43}$/);

  const signedIn = (await made.signInComputer(pass, device("computer", "Studio iMac"), "2026-11-23"))!;
  assert.equal(signedIn.email, someone.email);
  assert.notEqual(signedIn.key, phone);
  assert.equal((await made.account(signedIn.key))!.storeId, (await made.account(phone))!.storeId);
  assert.equal(await termsDay(), "2026-11-23");
  assert.deepEqual((await made.devices(someone.pass))!.map(({ name }) => name).sort(), ["Studio iMac", "phone"]);

  assert.equal(await made.signInComputer(pass, device("computer")), null, "used");
  assert.equal(await made.signInComputer("made up", device("computer")), null);
});

test("a computer signs in on a full account, and again in its own place", async () => {
  const { pass } = await person();
  const phone = await keyFor(pass);
  for (let i = 0; i < 2; i++) await keyFor(pass);
  const mac = device("computer");
  const first = (await made.signInComputer(await computerPass(phone), mac))!.key;
  const second = (await made.signInComputer(await computerPass(phone), mac))!.key;
  assert.equal(await made.account(first), null);
  assert.ok(await made.account(second));
  assert.equal((await made.devices(pass))!.length, 4);
});

test("a computer's key gets no pass, and neither does one that has ended", async () => {
  const { pass } = await person();
  assert.equal(await made.passForComputer(await keyFor(pass, device("computer"))), "computer");
  assert.equal(await made.passForComputer("made up"), null);
});

test("a pass is not kept itself, and only a phone's newest works", async () => {
  const { pass } = await person();
  const phone = await keyFor(pass);
  const [older, newer] = [await computerPass(phone), await computerPass(phone)];
  assert.ok(!JSON.stringify(await query("select * from computer_passes")).includes(newer));
  assert.equal(await made.signInComputer(older, device("computer")), null);
  assert.ok(await made.signInComputer(newer, device("computer")));
  assert.equal((await query("select 1 from computer_passes")).length, 0);
});

test("a pass ends after five minutes, and is deleted as the account is next read", async () => {
  const { pass } = await person();
  const phone = await keyFor(pass);
  const given = await computerPass(phone);
  await made.account(phone);
  assert.equal((await query("select 1 from computer_passes")).length, 1, "still good");
  await query("update computer_passes set made_at = now() - interval '6 minutes'");
  assert.equal(await made.signInComputer(given, device("computer")), null);
  await computerPass(phone);
  await query("update computer_passes set made_at = now() - interval '6 minutes'");
  await made.account(phone);
  assert.equal((await query("select 1 from computer_passes")).length, 0);
});

test("a pass ends with the phone that asked for it, and with a password reset", async () => {
  const someone = await person();
  const phone = device();
  const given = await computerPass(await keyFor(someone.pass, phone));
  await made.remove(someone.pass, phone.id);
  assert.equal(await made.signInComputer(given, device("computer")), null);

  const other = await computerPass(await keyFor(someone.pass));
  await setPassword(someone.id, -1);
  assert.equal(await made.signInComputer(other, device("computer")), null);
});

test("a password reset signs out a computer its phone signed in", async () => {
  const someone = await person();
  const { key } = (await made.signInComputer(await computerPass(await keyFor(someone.pass)), device("computer")))!;
  await setPassword(someone.id, -1);
  assert.equal(await made.account(key), null);
});
