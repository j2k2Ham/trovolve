import { readdirSync, readFileSync } from "node:fs";
import { PGlite } from "@electric-sql/pglite";
import { migrate } from "../src/migrations.ts";
import type { Query, Transaction } from "../src/postgres.ts";

const folder = new URL("../migrations/", import.meta.url);
/** The migrations as they are run for real. */
export const migrations = readdirSync(folder).map((name) => ({ name, sql: readFileSync(new URL(name, folder), "utf8") }));

/** The parts of Neon Auth's tables that Trovolve reads, as Neon makes them. */
const NEON_AUTH = `
  create schema neon_auth;
  create table neon_auth."user" (id uuid primary key default gen_random_uuid(), name text, email text not null unique, "emailVerified" boolean not null default true, banned boolean, "banExpires" timestamptz);
  create table neon_auth.account (id uuid primary key default gen_random_uuid(), "userId" uuid not null references neon_auth."user" on delete cascade,
    "providerId" text not null, "accountId" text, "accessToken" text, password text, "createdAt" timestamptz not null default now(), "updatedAt" timestamptz not null);
  create table neon_auth.session (id uuid primary key default gen_random_uuid(), "userId" uuid not null references neon_auth."user" on delete cascade,
    token text, "ipAddress" text, "userAgent" text, "createdAt" timestamptz not null default now());
  create table neon_auth.verification (id uuid primary key default gen_random_uuid(), identifier text not null, value text not null, "createdAt" timestamptz not null default now());`;

/** A Postgres in memory, with nothing in it. */
export function emptyDatabase(): { transaction: Transaction; query: Query } {
  const database = new PGlite();
  const over = (on: Pick<PGlite, "query" | "exec">): Query =>
    async <Row>(text: string, values?: unknown[]) => (values ? (await on.query(text, values)).rows : ((await on.exec(text)).at(-1)?.rows ?? [])) as Row[];
  return { transaction: (work) => database.transaction((on) => work(over(on))) as ReturnType<typeof work>, query: over(database) };
}

/** A Postgres in memory with Neon Auth's tables and Trovolve's. */
export async function madeDatabase() {
  const database = emptyDatabase();
  await database.query(NEON_AUTH);
  await migrate(database.transaction, migrations);
  return database;
}
