import { attachDatabasePool } from "@neon/functions";
import { Pool } from "pg";
import { accountsServer } from "./handler.ts";
import { resend } from "./resend.ts";

const pool = new Pool({ connectionString: process.env.DATABASE_URL, max: 5 });
attachDatabasePool(pool);

export default {
  fetch: accountsServer({
    fetchKeys: async () => (await fetch(`${process.env.NEON_AUTH_BASE_URL}/.well-known/jwks.json`)).json(),
    hasPassword: async (email) => {
      const found = await pool.query(
        `select 1 from neon_auth."user" u join neon_auth.account a on a."userId" = u.id
         where lower(u.email) = lower($1) and a.password is not null limit 1`,
        [email],
      );
      return found.rows.length > 0;
    },
    send: resend(process.env.RESEND_API_KEY!, process.env.EMAIL_FROM!, fetch),
    now: Date.now,
    log: console.log,
  }),
};
