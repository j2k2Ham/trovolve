import { codeEmail, usesPasswordEmail, type Email } from "./emails.ts";
import type { Accounts } from "./accounts.ts";
import { readPass } from "./passes.ts";
import { handOn } from "./return.ts";
import { answerDevice } from "./routes.ts";
import { isFromNeon, type FetchKeys } from "./signature.ts";

/** What the server asks of the outside world, so that the tests can stand in for it. */
export interface Outside {
  fetchKeys: FetchKeys;
  accounts: Accounts;
  /** Who Neon's passes say gave them: the origin of its address. */
  issuer: string;
  /** Sends an email once for each id, however often it is asked. */
  send: (email: Email, id: string) => Promise<void>;
  now: () => number;
  /** Writes a line to the log. It is never given an email address or a code. */
  log: (line: string) => void;
}

interface CodeNotice {
  event_id: string;
  event_type: string;
  user: { email: string };
  event_data: { otp_code: string; otp_type: string };
}

/** The accounts server: sends the codes Neon asks it to, hands a browser back to Trovolve, and answers devices. */
export function accountsServer(outside: Outside): (request: Request) => Promise<Response> {
  return async (request) => {
    const address = new URL(request.url);
    if (request.method === "GET" && address.pathname === "/return") return handOn(address);
    if (request.method !== "POST" || address.pathname !== "/neon-auth") {
      try {
        const answer = await answerDevice(request, address.pathname, {
          accounts: outside.accounts,
          readPass: (token) => readPass(token, outside.fetchKeys, outside.issuer, outside.now()),
        });
        return answer ?? new Response(null, { status: 404 });
      } catch (error) {
        // The database's words can hold what was being written, so only its kind of error is logged.
        outside.log(`${request.method} device: failed: ${(error as { code?: string }).code ?? (error as Error).name}`);
        return new Response(null, { status: 503 });
      }
    }

    const body = await request.text();
    if (!(await isFromNeon(body, request.headers, outside.fetchKeys, outside.now()))) return new Response(null, { status: 401 });

    const notice = JSON.parse(body) as CodeNotice;
    if (notice.event_type !== "send.otp") return new Response(null, { status: 204 });

    const to = notice.user.email;
    const { otp_code: code, otp_type: type } = notice.event_data;
    // Neon sends one of these at each sign-up. Typed, it would confirm the address with whatever password was given first,
    // a stranger's perhaps; a password code confirms it with the password typed beside it, and is the only one Trovolve asks for.
    if (type === "email-verification") return new Response(null, { status: 204 });
    try {
      // Should the account not be found out about, no code goes: the rule fails closed, and Neon asks again.
      const withheld = type === "sign-in" && (await outside.accounts.hasPassword(to));
      await outside.send(withheld ? usesPasswordEmail(to) : codeEmail(to, type, code), notice.event_id);
      outside.log(`${type}: ${withheld ? "withheld, as the account has a password" : "sent"}`);
      return new Response(null, { status: 204 });
    } catch (error) {
      outside.log(`${type}: not sent: ${(error as Error).message}`);
      return new Response(null, { status: 502 });
    }
  };
}
