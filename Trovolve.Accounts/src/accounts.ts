import crypto from "node:crypto";
import { DEVICES_PER_ACCOUNT, hasRoomFor, type DeviceKind } from "./devices.ts";
import type { Pass } from "./passes.ts";
import { link, PLAN, planIn, type Plan, type PlanRow, type Purchase } from "./plans.ts";
import type { Database, Query } from "./postgres.ts";

/** A device signing in: its own lasting id, what it is, and what its person calls it. */
export interface NewDevice {
  id: string;
  kind: DeviceKind;
  name: string;
}

/** A device an account is signed in on, as it is listed. */
export interface Device extends NewDevice {
  /** When it last asked for the account's plan. */
  seenAt: Date;
}

/** What came of a device signing in: its key, the devices that fill the account, or neither when the pass opens nothing. */
export type SignedIn = { key: string } | { full: Device[] } | null;

/** A computer signed in by a phone's pass: its key, and the email the phone is signed in with. */
export interface ComputerSignedIn {
  key: string;
  email: string;
}

/** What is left to do once an account is deleted: which of its sign-ins were with Apple, which asks to be told. */
export interface Deleted {
  /** The one the person was signed in with. */
  ownApple: boolean;
  /** Another, connected to it. */
  otherApple: boolean;
}

/** How lately a person must have signed in to delete the account, or to connect another sign-in to it. */
export const FRESH_MINUTES = 10;

/** How old the time a device was last seen may grow before it is written again: devices are listed by the day. */
const SEEN_MINUTES = 60;

/** How long a computer has to use a phone's pass: they are talking to each other as it is asked for. */
const PASS_MINUTES = 5;

/** One of the sign-ins that open an account: a Neon Auth user, and the ways in it has besides an emailed code. */
export interface SignIn {
  email: string;
  password: boolean;
  google: boolean;
  apple: boolean;
}

/** What a device's own key may read of its account. */
export interface AccountRead {
  /** What a store is told the account is called, so that a purchase says whose it is. It opens nothing. */
  storeId: string;
  /** The plan it has; null on the free plan. */
  plan: Plan | null;
  /** The email this device signed in with. */
  email: string;
  /** It is signed in to with a password, and so is sent no sign-in codes. */
  hasPassword: boolean;
  /** Every sign-in that opens the account, the first joined first. */
  signIns: SignIn[];
}

/** Trovolve's accounts, kept in Postgres beside Neon Auth's own tables. */
export interface Accounts {
  /**
   * Whether the account this email opens has a password, on whichever of its sign-ins; false when there is none. Only a
   * password on a confirmed address counts, or a stranger could stop somebody's codes by signing up with their address.
   */
  hasPassword(email: string): Promise<boolean>;
  /** Whether the person signed in lately enough to delete the account or connect to it; null when the pass opens no account. */
  fresh(pass: Pass): Promise<boolean | null>;
  /**
   * Joins the other pass's sign-in to the first's account, so that both open it. An account the other had of its own ends:
   * its sign-ins come along, and its devices are signed out. "stale" when either must sign in again first, and "plan" when
   * the other has a plan of its own, which would be lost sight of.
   */
  connect(pass: Pass, other: Pass): Promise<"connected" | "stale" | "plan" | null>;
  /**
   * Signs a device in, making the account at its first. `accepted` is the day its person accepted the terms of use
   * ("2026-11-23"), when the device knows it: the account keeps the first.
   */
  signIn(pass: Pass, device: NewDevice, accepted?: string): Promise<SignedIn>;
  /**
   * A pass with which a computer signs in to the account of this phone or tablet, once and within minutes; asking again
   * ends the one before. "computer" when the key is a computer's, which signs nothing in, and null once it has ended.
   */
  passForComputer(key: string): Promise<{ pass: string } | "computer" | null>;
  /** Signs a computer in with that pass, as the person the phone is signed in as; null when it opens nothing. */
  signInComputer(pass: string, computer: NewDevice, accepted?: string): Promise<ComputerSignedIn | null>;
  /** The devices signed in, latest first; null when the pass opens nothing. */
  devices(pass: Pass): Promise<Device[] | null>;
  /** Signs a device out from another; false when the pass opens nothing. */
  remove(pass: Pass, deviceId: string): Promise<boolean>;
  /** The account a device is signed in to; null once its key has ended. */
  account(key: string): Promise<AccountRead | null>;
  /** Whether a device's key still works. */
  isSignedIn(key: string): Promise<boolean>;
  /** Gives the account of a device a purchase its store vouches for; "elsewhere" when it is another account's, null once the key has ended. */
  link(key: string, bought: Purchase): Promise<"linked" | "elsewhere" | null>;
  /** Signs out the device whose key this is. */
  signOut(key: string): Promise<void>;
  /** Deletes the account with every sign-in and device; "stale" when the person must sign in again first. */
  delete(pass: Pass): Promise<Deleted | "stale" | null>;
}

const newKey = () => crypto.randomBytes(32).toString("base64url");
const hash = (key: string) => crypto.createHash("sha256").update(key).digest("hex");

/** Neon Auth's user is not one we have closed. */
const OPEN = `not (coalesce(u.banned, false) and coalesce(u."banExpires", 'infinity') > now())`;

/** No password of these users changed after the person proved who they are. Neon gives that time in whole seconds. */
const unchangedSince = (proved: string, users: string) => `not exists (
  select 1 from neon_auth.account a
  where a."userId" in (${users}) and a.password is not null and a."updatedAt" >= ${proved} + interval '1 second')`;

/** The user `u` signs in with this provider. */
const withProvider = (name: string) => `exists (select 1 from neon_auth.account a where a."userId" = u.id and a."providerId" = '${name}')`;

/** One of these users has a password, on an address its owner confirmed. */
const withPassword = (users: string) => `exists (
  select 1 from neon_auth.account a join neon_auth."user" p on p.id = a."userId"
  where p.id in (${users}) and p."emailVerified" and a.password is not null)`;

/**
 * The devices whose keys still work: a password reset, a closed account or a deleted user ends them by itself. A password
 * another sign-in had from before it was connected (`a` is its row, in unchangedSince) is no reset of this account's.
 */
const LIVE = `devices d join neon_auth."user" u on u.id = d.user_id
  where ${OPEN} and ${unchangedSince("d.proved_at", `select s.user_id from sign_ins s where s.account_id = d.account_id and (s.user_id = d.user_id or s.joined_at <= a."updatedAt")`)}`;

/**
 * Ends the Neon sessions a password reset on another of the account's sign-ins should have ended: Neon ends only those of
 * the user whose password it was. False when the pass can have come from none that is left.
 */
async function endSessionsBeforeReset(query: Query, pass: Pass, accountId: string): Promise<boolean> {
  const ended = await query<{ userId: string }>(
    `delete from neon_auth.session x using sign_ins mine
     where mine.user_id = x."userId" and mine.account_id = $1 and exists (
       select 1 from sign_ins s join neon_auth.account a on a."userId" = s.user_id
       where s.account_id = $1 and s.user_id <> x."userId" and a.password is not null and a."updatedAt" >= s.joined_at and a."updatedAt" > x."createdAt")
     returning x."userId"`,
    [accountId],
  );
  if (!ended.some(({ userId }) => userId === pass.userId)) return true;
  return (await query('select 1 from neon_auth.session where "userId" = $1 limit 1', [pass.userId])).length > 0;
}

/** Who a pass opens an account for; null when it opens nothing any more. */
async function holder(query: Query, pass: Pass): Promise<{ accountId: string | null } | null> {
  const [found] = await query<{ accountId: string | null }>(
    `select mine.account_id as "accountId" from neon_auth."user" u left join sign_ins mine on mine.user_id = u.id
     where u.id = $1 and ${OPEN}
       and ${unchangedSince("$2::timestamptz", "select u.id union select s.user_id from sign_ins s where s.account_id = mine.account_id")}`,
    [pass.userId, pass.issuedAt],
  );
  if (!found) return null;
  return found.accountId === null || (await endSessionsBeforeReset(query, pass, found.accountId)) ? found : null;
}

/** Whether the person signed in within the last minutes, however old the session of this pass. */
async function signedInLately(query: Query, pass: Pass): Promise<boolean> {
  const lately = await query(`select 1 from neon_auth.session where "userId" = $1 and "createdAt" > now() - make_interval(mins => $2) limit 1`, [pass.userId, FRESH_MINUTES]);
  return lately.length > 0;
}

/** Makes one person's sign-ins and deletions wait for each other, so that none works from what another is changing. */
const oneAtATime = (query: Query, pass: Pass) => query("select pg_advisory_xact_lock(hashtextextended($1, 190))", [pass.userId]);

const listed = (query: Query, accountId: string | null) =>
  query<Device>(`select d.id, d.kind, d.name, d.seen_at as "seenAt" from ${LIVE} and d.account_id = $1 order by d.seen_at desc, d.id`, [accountId]);

/** Keeps the day the terms of use were accepted, unless the account has an earlier one. */
const acceptedOn = (query: Query, accountId: string, day: string) =>
  query("update accounts set terms_accepted_on = least(terms_accepted_on, $2::date) where id = $1", [accountId, day]);

/** Keeps a device in the account, in place of itself when it was there, and gives its new key. */
async function keepDevice(query: Query, accountId: string, device: NewDevice, userId: string, provedAt: Date): Promise<string> {
  const key = newKey();
  await query(
    `insert into devices (account_id, id, user_id, kind, name, key_hash, proved_at) values ($1, $2, $3, $4, $5, $6, $7)
     on conflict (account_id, id) do update set user_id = excluded.user_id, kind = excluded.kind, name = excluded.name,
       key_hash = excluded.key_hash, proved_at = excluded.proved_at, seen_at = now()`,
    [accountId, device.id, userId, device.kind, device.name, hash(key), provedAt],
  );
  return key;
}

/** Accounts over a database. */
export function accounts({ query: ask, transaction }: Database, limit = DEVICES_PER_ACCOUNT): Accounts {
  return {
    async hasPassword(email) {
      const found = await ask(
        `select 1 from neon_auth."user" u left join sign_ins mine on mine.user_id = u.id
         where u.email in ($1, lower($1)) and ${withPassword("select u.id union select s.user_id from sign_ins s where s.account_id = mine.account_id")}`,
        [email],
      );
      return found.length > 0;
    },

    fresh: (pass) =>
      transaction(async (query) => {
        const who = await holder(query, pass);
        return who?.accountId ? signedInLately(query, pass) : null;
      }),

    connect: (pass, other) =>
      transaction(async (query) => {
        // Always in the same order, so that two devices connecting the same two people cannot wait for each other for ever.
        for (const person of [pass, other].sort((a, b) => a.userId.localeCompare(b.userId))) await oneAtATime(query, person);
        const [mine, theirs] = [await holder(query, pass), await holder(query, other)];
        if (!mine?.accountId || !theirs) return null;
        if (!(await signedInLately(query, pass)) || !(await signedInLately(query, other))) return "stale";
        if (theirs.accountId === mine.accountId) return "connected";

        const both = [mine.accountId, theirs.accountId].filter((id) => id !== null);
        const held = await query<{ id: string; accepted: string | null }>(
          "select id, terms_accepted_on::text as accepted from accounts where id = any($1::uuid[]) order by id for update", [both]);
        if (held.length < both.length) return null;
        if (theirs.accountId && planIn((await query<PlanRow>(`select ${PLAN.columns} from accounts a ${PLAN.join} where a.id = $1`, [theirs.accountId]))[0]!)) return "plan";
        for (const { accepted } of held) if (accepted) await acceptedOn(query, mine.accountId, accepted);
        // One that has ended may yet be renewed, so it comes along.
        await query("update subscriptions set account_id = $1 where account_id = $2", [mine.accountId, theirs.accountId]);
        await query("update sign_ins set account_id = $1, joined_at = now() where account_id = $2", [mine.accountId, theirs.accountId]);
        await query("delete from accounts where id = $1", [theirs.accountId]);
        await query("insert into sign_ins (user_id, account_id) values ($1, $2) on conflict (user_id) do nothing", [other.userId, mine.accountId]);
        return "connected";
      }),

    signIn: (pass, device, accepted) =>
      transaction(async (query) => {
        await oneAtATime(query, pass);
        const who = await holder(query, pass);
        if (!who) return null;

        let accountId = who.accountId;
        if (accountId === null) {
          accountId = (await query<{ id: string }>("insert into accounts default values returning id"))[0]!.id;
          await query("insert into sign_ins (user_id, account_id) values ($1, $2)", [pass.userId, accountId]);
        }
        // Held until the end, so that two devices signing in at once cannot both take the last place.
        const held = await query("select 1 from accounts where id = $1 for update", [accountId]);
        if (held.length === 0) return null;
        if (accepted) await acceptedOn(query, accountId, accepted);

        await query(`delete from devices where account_id = $1 and id not in (select d.id from ${LIVE} and d.account_id = $1)`, [accountId]);
        const others = (await listed(query, accountId)).filter(({ id }) => id !== device.id);
        if (!hasRoomFor(device.kind, others.map(({ kind }) => kind), limit)) return { full: others.filter(({ kind }) => kind !== "computer") };

        return { key: await keepDevice(query, accountId, device, pass.userId, pass.issuedAt) };
      }),

    passForComputer: (key) =>
      transaction(async (query) => {
        const [found] = await query<{ accountId: string; id: string; kind: DeviceKind }>(`select d.account_id as "accountId", d.id, d.kind from ${LIVE} and d.key_hash = $1`, [hash(key)]);
        if (!found) return null;
        if (found.kind === "computer") return "computer";
        const pass = newKey();
        await query(
          `insert into computer_passes (account_id, device_id, pass_hash) values ($1, $2, $3)
           on conflict (account_id, device_id) do update set pass_hash = excluded.pass_hash, made_at = now()`,
          [found.accountId, found.id, hash(pass)],
        );
        return { pass };
      }),

    signInComputer: (pass, computer, accepted) =>
      transaction(async (query) => {
        // Gone as it is read, so that two computers cannot both use it.
        const [used] = await query<{ accountId: string; deviceId: string; good: boolean }>(
          `delete from computer_passes where pass_hash = $1
           returning account_id as "accountId", device_id as "deviceId", made_at > now() - make_interval(mins => $2) as good`,
          [hash(pass), PASS_MINUTES],
        );
        if (!used?.good) return null;
        // The computer stands or falls with what the phone's person proved: a password changed since ends both.
        const [phone] = await query<{ userId: string; provedAt: Date; email: string }>(
          `select d.user_id as "userId", d.proved_at as "provedAt", u.email from ${LIVE} and d.account_id = $1 and d.id = $2`,
          [used.accountId, used.deviceId],
        );
        if (!phone) return null;
        if (accepted) await acceptedOn(query, used.accountId, accepted);
        return { key: await keepDevice(query, used.accountId, computer, phone.userId, phone.provedAt), email: phone.email };
      }),

    devices: (pass) =>
      transaction(async (query) => {
        const who = await holder(query, pass);
        return who && listed(query, who.accountId);
      }),

    remove: (pass, deviceId) =>
      transaction(async (query) => {
        const who = await holder(query, pass);
        if (!who) return false;
        await query("delete from devices where account_id = $1 and id = $2", [who.accountId, deviceId]);
        return true;
      }),

    // Asked by every device again and again, so it is one statement: one trip to the database.
    async account(key) {
      const [found] = await ask<Omit<AccountRead, "plan" | "hasPassword"> & PlanRow>(
        `with found as materialized (select u.email, d.account_id, d.id from ${LIVE} and d.key_hash = $1),
           seen as (update devices d set seen_at = now() from found where d.account_id = found.account_id and d.id = found.id and d.seen_at < now() - interval '${SEEN_MINUTES} minutes'),
           swept as (delete from computer_passes p using found where p.account_id = found.account_id and p.made_at < now() - interval '${PASS_MINUTES} minutes')
         select found.email, a.id as "storeId", ${PLAN.columns}, (
           select json_agg(json_build_object('email', u.email, 'password', ${withPassword("u.id")}, 'google', ${withProvider("google")}, 'apple', ${withProvider("apple")}) order by s.joined_at, u.email)
           from sign_ins s join neon_auth."user" u on u.id = s.user_id where s.account_id = a.id) as "signIns"
         from found join accounts a on a.id = found.account_id ${PLAN.join}`,
        [hash(key)],
      );
      if (!found) return null;
      const { storeId, email, signIns } = found;
      return { storeId, plan: planIn(found), email, hasPassword: signIns.some(({ password }) => password), signIns };
    },

    isSignedIn: async (key) => (await ask(`select 1 from ${LIVE} and d.key_hash = $1`, [hash(key)])).length > 0,

    link: (key, bought) =>
      transaction(async (query) => {
        const [found] = await query<{ accountId: string }>(`select d.account_id as "accountId" from ${LIVE} and d.key_hash = $1`, [hash(key)]);
        return found ? link(query, found.accountId, bought) : null;
      }),

    signOut: async (key) => void (await ask("delete from devices where key_hash = $1", [hash(key)])),

    delete: (pass) =>
      transaction(async (query) => {
        await oneAtATime(query, pass);
        const who = await holder(query, pass);
        if (!who) return null;
        if (!(await signedInLately(query, pass))) return "stale";

        await query("select 1 from accounts where id = $1 for update", [who.accountId]);
        // Neon's own sessions and ways in go with its user.
        const gone = await query<{ own: boolean; apple: boolean }>(
          `delete from neon_auth."user" u where u.id = $1 or u.id in (select user_id from sign_ins where account_id = $2)
           returning u.id = $1 as own, ${withProvider("apple")} as apple`,
          [pass.userId, who.accountId],
        );
        await query("delete from accounts where id = $1", [who.accountId]);
        return { ownApple: gone.some(({ own, apple }) => apple && own), otherApple: gone.some(({ own, apple }) => apple && !own) };
      }),
  };
}
