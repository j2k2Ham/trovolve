import type { Outside } from "./handler.ts";

/**
 * How long Resend may take. Neon gives up on us after 5 seconds and asks again: given up on first, a slow Resend is in the
 * log, and the same id keeps the next try from sending a second email.
 */
export const SEND_LIMIT_MS = 4_000;

/** Sends email through Resend, which sends each id only once however often it is asked. */
export function resend(key: string, from: string, ask: typeof fetch): Outside["send"] {
  return async (email, id) => {
    const answer = await ask("https://api.resend.com/emails", {
      method: "POST",
      headers: { Authorization: `Bearer ${key}`, "Content-Type": "application/json", "Idempotency-Key": id },
      signal: AbortSignal.timeout(SEND_LIMIT_MS),
      body: JSON.stringify({ from, to: [email.to], subject: email.subject, text: email.text }),
    });
    // Only the status: Resend's own words can repeat the address.
    if (!answer.ok) throw Object.assign(new Error("Resend refused the email"), { code: `Resend answered ${answer.status}` });
  };
}
