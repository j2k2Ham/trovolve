import type { Query, Transaction } from "./postgres.ts";

/** The stores a plan is bought in. */
export type Store = "apple" | "google";

/** Trovolve's plans, as the apps name them, by the stores' ids (PlanProducts in Trovolve.Domain), the widest first. */
const KINDS: Readonly<Record<string, string>> = {
  "trovolve.family.yearly": "family",
  "trovolve.family.monthly": "familyMonthly",
  "trovolve.pro.yearly": "yearly",
  "trovolve.pro.monthly": "monthly",
};
const WIDEST_FIRST = Object.keys(KINDS);

/** Whether the stores sell a plan of Trovolve's under this id. */
export const isSold = (product: string | undefined): product is string => product !== undefined && WIDEST_FIRST.includes(product);

/** A subscription as its store says it is; never as an app says. */
export interface Purchase {
  store: Store;
  id: string;
  /** The subscription this one took the place of, when the store gives a new one at a change of plan. */
  replaces?: string;
  /** The account it was bought for, when it was bought signed in. */
  accountId?: string;
  product: string;
  started: Date;
  until: Date;
  trial: boolean;
  /** Unknown when the store did not say. */
  renews?: boolean;
  test: boolean;
  /** When the store said so. */
  said: Date;
}

/** An account's plan, as a device is told it. */
export interface Plan {
  tier: "trial" | "pro" | "family";
  /** Which plan was bought; null for one given and not bought. */
  kind: string | null;
  store: Store | null;
  started: Date | null;
  until: Date;
  renews: boolean;
}

/** How long a super admin's plan lasts on a device that cannot ask again. */
export const GIVEN_DAYS = 7;

/** How long a notice is remembered: the stores give up sending one again well before. */
const EVENT_DAYS = 90;

const UUID = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;

/** What PLAN reads: when a plan given to a super admin ends, or the subscription that counts; all null when there is neither. */
export interface PlanRow {
  given: Date | null;
  store: Store | null;
  product: string | null;
  started: Date | null;
  until: Date | null;
  trial: boolean | null;
  renews: boolean | null;
}

// Ours, and written into the statement, as they never change while the server runs.
const WIDTH = `array_position(array[${WIDEST_FIRST.map((product) => `'${product}'`).join(", ")}], s.product)`;

/** The columns that say an account's plan, and the join that finds it: the account is `a`. */
export const PLAN = {
  columns: `case when a.super_admin then now() + interval '${GIVEN_DAYS} days' end as given, best.store, best.product, best.started_at as started, best.until_at as until, best.trial, best.renews`,
  join: `left join lateral (select * from subscriptions s where s.account_id = a.id and s.until_at > now() order by ${WIDTH}, s.until_at desc limit 1) best on true`,
};

/** The widest plan an account has now, or null when it has none. */
export function planIn(row: PlanRow): Plan | null {
  if (row.given) return { tier: "pro", kind: null, store: null, started: null, until: row.given, renews: true };
  if (!row.product) return null;
  const kind = KINDS[row.product]!;
  return { tier: kind.startsWith("family") ? "family" : row.trial ? "trial" : "pro", kind, store: row.store, started: row.started, until: row.until!, renews: row.renews! };
}

/** The account a purchase was bought for, while there is one. */
async function boughtFor(query: Query, { accountId }: Purchase): Promise<string | null> {
  if (!accountId || !UUID.test(accountId)) return null;
  return (await query<{ id: string }>("select id from accounts where id = $1", [accountId]))[0]?.id ?? null;
}

/** The account that has a purchase, or the one it took the place of. */
async function owner(query: Query, { store, id, replaces }: Purchase): Promise<string | null> {
  const [found] = await query<{ accountId: string }>(
    `select account_id as "accountId" from subscriptions where store = $1 and id in ($2, $3) order by id = $2 desc limit 1`,
    [store, id, replaces ?? id],
  );
  return found?.accountId ?? null;
}

/** Writes down what a store says of an account's purchase, unless something newer is written already. */
async function keep(query: Query, accountId: string, bought: Purchase): Promise<void> {
  await query(
    `insert into subscriptions as had (store, id, account_id, product, started_at, until_at, trial, renews, test, said_at)
     values ($1, $2, $3, $4, $5, $6, $7, coalesce($8, true), $9, $10)
     on conflict (store, id) do update set product = excluded.product, started_at = excluded.started_at, until_at = excluded.until_at,
       trial = excluded.trial, renews = coalesce($8, had.renews), test = excluded.test, said_at = excluded.said_at
     where had.account_id = excluded.account_id and had.said_at <= excluded.said_at`,
    [bought.store, bought.id, accountId, bought.product, bought.started, bought.until, bought.trial, bought.renews ?? null, bought.test, bought.said],
  );
  if (bought.replaces) await query("delete from subscriptions where store = $1 and id = $2 and account_id = $3", [bought.store, bought.replaces, accountId]);
}

/** Makes everything about one purchase wait its turn, so that two accounts cannot both be given it. */
const oneAtATime = (query: Query, { store, id, replaces }: Purchase) =>
  query("select pg_advisory_xact_lock(hashtextextended(name, 191)) from (select unnest($1::text[]) as name order by 1) names", [[...new Set([id, replaces ?? id])].map((name) => `${store} ${name}`)]);

/** Gives a purchase to an account; "elsewhere" when it is another's. */
export async function link(query: Query, accountId: string, bought: Purchase): Promise<"linked" | "elsewhere"> {
  await oneAtATime(query, bought);
  const whose = (await owner(query, bought)) ?? (await boughtFor(query, bought));
  if (whose !== null && whose !== accountId) return "elsewhere";
  await keep(query, accountId, bought);
  return "linked";
}

/** A store's notice: its own id, what kind it is, and the purchase as it now stands, when it is about one. */
export interface Notice {
  store: Store;
  id: string;
  kind: string;
  purchase: Purchase | null;
}

/** Acts on a store's notice once; says what came of it. */
export function noticed(transaction: Transaction, { store, id, kind, purchase }: Notice): Promise<"kept" | "seen" | "nobody's"> {
  return transaction(async (query) => {
    await query("delete from store_events where received_at < now() - make_interval(days => $1)", [EVENT_DAYS]);
    const first = await query("insert into store_events (store, id, kind) values ($1, $2, $3) on conflict do nothing returning id", [store, id, kind]);
    if (first.length === 0) return "seen";
    if (!purchase) return "nobody's";
    await oneAtATime(query, purchase);
    // Bought signed in, it is known whose it is even should the phone never have said so.
    const whose = (await owner(query, purchase)) ?? (await boughtFor(query, purchase));
    if (whose === null) return "nobody's";
    await keep(query, whose, purchase);
    return "kept";
  });
}
