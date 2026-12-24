import type { Transaction } from "./postgres.ts";

/** One change to the database's tables: its file's name, and the SQL in it. */
export interface Migration {
  name: string;
  sql: string;
}

/** Makes the changes a database has not had yet, in order of name and all together, and says which they were. */
export function migrate(transaction: Transaction, migrations: Migration[]): Promise<string[]> {
  return transaction(async (query) => {
    // Two runs at once would both find a change not made.
    await query("select pg_advisory_xact_lock(190)");
    await query("create table if not exists migrations (name text primary key, made_at timestamptz not null default now())");
    const made = new Set((await query<{ name: string }>("select name from migrations")).map((row) => row.name));
    const waiting = migrations.filter(({ name }) => !made.has(name)).sort((a, b) => a.name.localeCompare(b.name));
    for (const { name, sql } of waiting) {
      await query(sql);
      await query("insert into migrations (name) values ($1)", [name]);
    }
    return waiting.map(({ name }) => name);
  });
}
