import { attachDatabasePool } from "@neon/functions";
import { Pool } from "pg";
import { accounts } from "./accounts.ts";
import { appleStore, appleVerifiers } from "./apple.ts";
import { googleStore } from "./google.ts";
import { accountsServer } from "./handler.ts";
import { noticed } from "./plans.ts";
import { database } from "./postgres.ts";
import { resend } from "./resend.ts";
import { keptKeys } from "./signature.ts";

const pool = new Pool({ connectionString: process.env.DATABASE_URL, max: 5 });
attachDatabasePool(pool);
const kept = database(pool);

const keysAt = (address: string) => keptKeys(async () => (await fetch(address)).json(), Date.now);

// Named only once Trovolve is registered with Google Play.
const { GOOGLE_PLAY_KEY: key, GOOGLE_NOTICES_AUDIENCE: audience, GOOGLE_NOTICES_SENDER: sender } = process.env;

export default {
  fetch: accountsServer({
    fetchKeys: keysAt(process.env.NEON_AUTH_JWKS_URL!),
    accounts: accounts(kept),
    apple: appleStore(appleVerifiers(process.env.APPLE_APP_NUMBER)),
    google: key && audience && sender ? googleStore({ key, audience, sender }, fetch, keysAt("https://www.googleapis.com/oauth2/v3/certs"), Date.now) : null,
    noticed: (notice) => noticed(kept.transaction, notice),
    issuer: new URL(process.env.NEON_AUTH_BASE_URL!).origin,
    send: resend(process.env.RESEND_API_KEY!, process.env.EMAIL_FROM!, fetch),
    now: Date.now,
    log: console.log,
  }),
};
