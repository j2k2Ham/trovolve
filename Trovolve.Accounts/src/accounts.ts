import crypto from "node:crypto";
import { DEVICES_PER_ACCOUNT, hasRoomFor, type DeviceKind } from "./devices.ts";
import type { Pass } from "./passes.ts";
import type { Query, Transaction } from "./postgres.ts";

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

/** How lately a person must have signed in to delete the account, or to connect another sign-in to it. */
export const FRESH_MINUTES = 10;

/** One of the sign-ins that open an account: a Neon Auth user, and the ways in it has besides an emailed code. */
export interface SignIn {
  email: string;
  password: boolean;
  google: boolean;
  apple: boolean;
}

/** What a device's own key may read of its account. */
export interface AccountRead {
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
   * its sign-ins come along, and its devices are signed out. "stale" when either must sign in again first.
   */
  connect(pass: Pass, other: Pass): Promise<"connected" | "stale" | null>;
  /** Signs a device in, making the account at its first. */
  signIn(pass: Pass, device: NewDevice): Promise<SignedIn>;
  /** The devices signed in, latest first; null when the pass opens nothing. */
  devices(pass: Pass): Promise<Device[] | null>;
  /** Signs a device out from another; false when the pass opens nothing. */
  remove(pass: Pass, deviceId: string): Promise<boolean>;
  /** The account a device is signed in to; null once its key has ended. */
  account(key: string): Promise<AccountRead | null>;
  /** Signs out the device whose key this is. */
  signOut(key: string): Promise<void>;
  /** Deletes the account with every sign-in and device; "stale" when the person must sign in again first. */
  delete(pass: Pass): Promise<"deleted" | "stale" | null>;
}

const hash = (key: string) => crypto.createHash("sha256").update(key).digest("hex");

/** Neon Auth's user is not one we have closed. */
const OPEN = `not (coalesce(u.banned, false) and coalesce(u."banExpires", 'infinity') > now())`;

/** No password of these users changed after the person proved who they are. Neon gives that time in whole seconds. */
const unchangedSince = (proved: string, users: string) => `not exists (
  select 1 from neon_auth.account a
  where a."userId" in (${users}) and a.password is not null and a."updatedAt" >= ${proved} + interval '1 second')`;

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

/** Accounts over a database. */
export function accounts(transaction: Transaction, limit = DEVICES_PER_ACCOUNT): Accounts {
  return {
    hasPassword: (email) =>
      transaction(async (query) => {
        const found = await query(
          `select 1 from neon_auth."user" u left join sign_ins mine on mine.user_id = u.id
           where lower(u.email) = lower($1) and ${withPassword("select u.id union select s.user_id from sign_ins s where s.account_id = mine.account_id")}`,
          [email],
        );
        return found.length > 0;
      }),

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
        const held = await query("select 1 from accounts where id = any($1::uuid[]) order by id for update", [both]);
        if (held.length < both.length) return null;
        // Once subscriptions are built (#190), an account with a plan of its own must be refused here, and the person told why.
        await query("update sign_ins set account_id = $1, joined_at = now() where account_id = $2", [mine.accountId, theirs.accountId]);
        await query("delete from accounts where id = $1", [theirs.accountId]);
        await query("insert into sign_ins (user_id, account_id) values ($1, $2) on conflict (user_id) do nothing", [other.userId, mine.accountId]);
        return "connected";
      }),

    signIn: (pass, device) =>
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

        await query(`delete from devices where account_id = $1 and id not in (select d.id from ${LIVE} and d.account_id = $1)`, [accountId]);
        const others = (await listed(query, accountId)).filter(({ id }) => id !== device.id);
        if (!hasRoomFor(device.kind, others.map(({ kind }) => kind), limit)) return { full: others.filter(({ kind }) => kind !== "computer") };

        const key = crypto.randomBytes(32).toString("base64url");
        await query(
          `insert into devices (account_id, id, user_id, kind, name, key_hash, proved_at) values ($1, $2, $3, $4, $5, $6, $7)
           on conflict (account_id, id) do update set user_id = excluded.user_id, kind = excluded.kind, name = excluded.name,
             key_hash = excluded.key_hash, proved_at = excluded.proved_at, seen_at = now()`,
          [accountId, device.id, pass.userId, device.kind, device.name, hash(key), pass.issuedAt],
        );
        return { key };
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

    account: (key) =>
      transaction(async (query) => {
        const [found] = await query<{ email: string; accountId: string }>(`select u.email, d.account_id as "accountId" from ${LIVE} and d.key_hash = $1`, [hash(key)]);
        if (!found) return null;
        await query("update devices set seen_at = now() where key_hash = $1", [hash(key)]);
        const withProvider = (name: string) => `exists (select 1 from neon_auth.account a where a."userId" = u.id and a."providerId" = '${name}')`;
        const signIns = await query<SignIn>(
          `select u.email, ${withPassword("u.id")} as password, ${withProvider("google")} as google, ${withProvider("apple")} as apple
           from sign_ins s join neon_auth."user" u on u.id = s.user_id where s.account_id = $1 order by s.joined_at, u.email`,
          [found.accountId],
        );
        return { email: found.email, hasPassword: signIns.some(({ password }) => password), signIns };
      }),

    signOut: (key) => transaction(async (query) => void (await query("delete from devices where key_hash = $1", [hash(key)]))),

    delete: (pass) =>
      transaction(async (query) => {
        await oneAtATime(query, pass);
        const who = await holder(query, pass);
        if (!who) return null;
        if (!(await signedInLately(query, pass))) return "stale";

        await query("select 1 from accounts where id = $1 for update", [who.accountId]);
        // Neon's own sessions and ways in go with its user.
        await query(`delete from neon_auth."user" where id = $1 or id in (select user_id from sign_ins where account_id = $2)`, [pass.userId, who.accountId]);
        await query("delete from accounts where id = $1", [who.accountId]);
        return "deleted";
      }),
  };
}
