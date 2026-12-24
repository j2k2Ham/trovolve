import type { Outside } from "./handler.ts";

/** Sends email through Resend, which sends each id only once however often it is asked. */
export function resend(key: string, from: string, ask: typeof fetch): Outside["send"] {
  return async (email, id) => {
    const answer = await ask("https://api.resend.com/emails", {
      method: "POST",
      headers: { Authorization: `Bearer ${key}`, "Content-Type": "application/json", "Idempotency-Key": id },
      body: JSON.stringify({ from, to: [email.to], subject: email.subject, text: email.text }),
    });
    // Only the status: Resend's own words can repeat the address.
    if (!answer.ok) throw new Error(`Resend answered ${answer.status}`);
  };
}
