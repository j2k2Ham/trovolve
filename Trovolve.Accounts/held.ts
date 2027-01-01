import { Pool } from "pg";
import { heldAbout } from "./src/held.ts";
import { transactions } from "./src/postgres.ts";

// As in migrate.ts, the branch is named each time, so that the settings file at hand cannot decide by itself whose data is read.
const [branch, email] = process.argv.slice(2);
if (!branch || !email || branch !== process.env.NEON_BRANCH) {
  console.error(`Name the branch, then the person's email address. These settings are for ${process.env.NEON_BRANCH ?? "no branch"}.`);
  process.exit(1);
}

const pool = new Pool({ connectionString: process.env.DATABASE_URL_UNPOOLED, max: 1 });
try {
  const held = await heldAbout(transactions(pool), email);
  if (held) console.log(JSON.stringify(held, null, 2));
  else console.error(`${branch}: nothing is kept about that address.`);
} finally {
  await pool.end();
}
