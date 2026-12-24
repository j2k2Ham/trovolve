import { codeEmail, usesPasswordEmail, type Email } from "./emails.ts";
import { handOn } from "./return.ts";
import { isFromNeon, type FetchKeys } from "./signature.ts";

/** What the server asks of the outside world, so that the tests can stand in for it. */
export interface Outside {
  fetchKeys: FetchKeys;
  /** Whether the account with this email has a password; false when there is no account. */
  hasPassword: (email: string) => Promise<boolean>;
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

/** The accounts server: answers Neon's notice that a code is to be sent, and hands a browser back to Trovolve. */
export function accountsServer(outside: Outside): (request: Request) => Promise<Response> {
  return async (request) => {
    const address = new URL(request.url);
    if (request.method === "GET" && address.pathname === "/return") return handOn(address);
    if (request.method !== "POST" || address.pathname !== "/neon-auth") return new Response(null, { status: 404 });

    const body = await request.text();
    if (!(await isFromNeon(body, request.headers, outside.fetchKeys, outside.now()))) return new Response(null, { status: 401 });

    const notice = JSON.parse(body) as CodeNotice;
    if (notice.event_type !== "send.otp") return new Response(null, { status: 204 });

    const to = notice.user.email;
    const { otp_code: code, otp_type: type } = notice.event_data;
    try {
      // Should the account not be found out about, no code goes: the rule fails closed, and Neon asks again.
      const withheld = type === "sign-in" && (await outside.hasPassword(to));
      await outside.send(withheld ? usesPasswordEmail(to) : codeEmail(to, type, code), notice.event_id);
      outside.log(`${type}: ${withheld ? "withheld, as the account has a password" : "sent"}`);
      return new Response(null, { status: 204 });
    } catch (error) {
      outside.log(`${type}: not sent: ${(error as Error).message}`);
      return new Response(null, { status: 502 });
    }
  };
}
