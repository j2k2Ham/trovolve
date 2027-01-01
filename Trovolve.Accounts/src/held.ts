import type { Transaction } from "./postgres.ts";

/** One row of a table, as it is kept. */
type Row = Record<string, unknown>;

/** A Neon Auth user that opens the account, with what Neon keeps of it. */
export interface HeldSignIn {
  person: Row;
  /** Each way in: a password, Google or Apple. */
  ways: Row[];
  /** Each time of signing in, with the internet address and the browser or app it came from. */
  sessions: Row[];
  /** Codes sent and not used yet. */
  codes: Row[];
}

/** Everything kept about one person's account. */
export interface Held {
  signIns: HeldSignIn[];
  /** Null for somebody who began to sign in and never had an account. */
  account: Row | null;
  devices: Row[];
  /** Passes its phones asked for, for a computer to sign in with, and not used yet. */
  computerPasses: Row[];
  purchases: Row[];
}

/** What is kept only to check a password, a key or a code: a copy of it would let whoever reads the answer in. */
const SECRET = /(token|password|hash|value)$/i;

/** A row with its secrets named and not shown. */
const shown = (row: Row): Row => Object.fromEntries(Object.entries(row).map(([name, value]) => [name, value !== null && SECRET.test(name) ? "kept, and not shown" : value]));

/**
 * Everything kept about the person with this email address, to give them when they ask for it; null when nothing is. Any
 * address that opens the account finds the whole of it. Rows are read whole, so that a column added later is not left out.
 * Nothing is changed.
 */
export const heldAbout = (transaction: Transaction, email: string): Promise<Held | null> =>
  transaction(async (query) => {
    await query("set transaction read only");
    const rows = async (text: string, values: unknown[]) => (await query<{ row: Row }>(text, values)).map(({ row }) => shown(row));

    const people = await rows(
      `select to_jsonb(u) as row from neon_auth."user" u left join sign_ins s on s.user_id = u.id
       where lower(u.email) = lower($1) or s.account_id in (
         select mine.account_id from sign_ins mine join neon_auth."user" me on me.id = mine.user_id where lower(me.email) = lower($1))
       order by s.joined_at, u.email`,
      [email],
    );
    // A code is kept under the address it went to, whether or not anybody ever signed in with it.
    const codes = (address: unknown) => rows(`select to_jsonb(v) as row from neon_auth.verification v where right(lower(v.identifier), length($1) + 1) = '-' || lower($1) order by v."createdAt"`, [address]);
    if (people.length === 0) {
      const waiting = await codes(email);
      return waiting.length > 0 ? { signIns: [{ person: { email }, ways: [], sessions: [], codes: waiting }], account: null, devices: [], computerPasses: [], purchases: [] } : null;
    }

    const signIns: HeldSignIn[] = [];
    for (const person of people) {
      signIns.push({
        person,
        ways: await rows(`select to_jsonb(a) as row from neon_auth.account a where a."userId" = $1 order by a."createdAt"`, [person.id]),
        sessions: await rows(`select to_jsonb(x) as row from neon_auth.session x where x."userId" = $1 order by x."createdAt"`, [person.id]),
        codes: await codes(person.email),
      });
    }
    const [account] = await rows("select to_jsonb(a) as row from accounts a join sign_ins s on s.account_id = a.id where s.user_id = $1", [people[0]!.id]);
    if (!account) return { signIns, account: null, devices: [], computerPasses: [], purchases: [] };
    return {
      signIns,
      account,
      devices: await rows("select to_jsonb(d) as row from devices d where d.account_id = $1 order by d.seen_at desc", [account.id]),
      computerPasses: await rows("select to_jsonb(c) as row from computer_passes c where c.account_id = $1 order by c.made_at", [account.id]),
      purchases: await rows("select to_jsonb(p) as row from subscriptions p where p.account_id = $1 order by p.started_at", [account.id]),
    };
  });
