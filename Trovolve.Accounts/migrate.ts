import { readdirSync, readFileSync } from "node:fs";
import { Pool } from "pg";
import { migrate } from "./src/migrations.ts";
import { transactions } from "./src/postgres.ts";

// The branch is named each time, so that the settings file at hand cannot decide by itself which database changes.
const branch = process.argv[2];
if (!branch || branch !== process.env.NEON_BRANCH) {
  console.error(`Name the branch to change. These settings are for ${process.env.NEON_BRANCH ?? "no branch"}.`);
  process.exit(1);
}

const folder = new URL("migrations/", import.meta.url);
const files = readdirSync(folder).filter((name) => name.endsWith(".sql"));
const pool = new Pool({ connectionString: process.env.DATABASE_URL_UNPOOLED, max: 1 });
try {
  const made = await migrate(transactions(pool), files.map((name) => ({ name, sql: readFileSync(new URL(name, folder), "utf8") })));
  console.log(made.length ? `${branch}: made ${made.join(", ")}` : `${branch}: nothing to change`);
} finally {
  await pool.end();
}
