import { attachDatabasePool } from "@neon/functions";
import { Pool } from "pg";
import { accounts } from "./accounts.ts";
import { accountsServer } from "./handler.ts";
import { transactions } from "./postgres.ts";
import { resend } from "./resend.ts";

const pool = new Pool({ connectionString: process.env.DATABASE_URL, max: 5 });
attachDatabasePool(pool);

export default {
  fetch: accountsServer({
    fetchKeys: async () => (await fetch(process.env.NEON_AUTH_JWKS_URL!)).json(),
    accounts: accounts(transactions(pool)),
    issuer: new URL(process.env.NEON_AUTH_BASE_URL!).origin,
    send: resend(process.env.RESEND_API_KEY!, process.env.EMAIL_FROM!, fetch),
    now: Date.now,
    log: console.log,
  }),
};
