import { codeEmail, usesPasswordEmail, type Email } from "./emails.ts";
import type { Accounts } from "./accounts.ts";
import type { AppleStore } from "./apple.ts";
import type { TakeBack } from "./apple-sign-in.ts";
import type { GoogleStore } from "./google.ts";
import { readPass } from "./passes.ts";
import type { Notice } from "./plans.ts";
import { handOn } from "./return.ts";
import { answerDevice } from "./routes.ts";
import { isFromNeon, type FetchKeys } from "./signature.ts";

/** What the server asks of the outside world, so that the tests can stand in for it. */
export interface Outside {
  fetchKeys: FetchKeys;
  accounts: Accounts;
  apple: AppleStore;
  /** Null until Trovolve is registered with Google Play. */
  google: GoogleStore | null;
  /** Tells Apple of an account deleted; null while the server has no key to ask it with. */
  takeBack: TakeBack | null;
  /** Acts on a store's notice once, and says what came of it. */
  noticed: (notice: Notice) => Promise<string>;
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

/** What kind of failure it was, for the log: the words of the database or the email service can hold an address. */
function kindOf(error: unknown): string {
  // A time limit's own code is a number (23), which says less than its name.
  const { code, name } = error as Error & { code?: unknown };
  return typeof code === "string" ? code : name;
}

/** Takes a store's notice; one not the store's own is refused, and one that could not be acted on is sent again by the store. */
async function answerStore(request: Request, store: string, outside: Outside): Promise<Response> {
  try {
    let notice: Notice | null = null;
    if (store === "google") notice = (await outside.google?.notice(request)) ?? null;
    else {
      const { signedPayload } = ((await request.json().catch(() => null)) ?? {}) as { signedPayload?: unknown };
      if (typeof signedPayload === "string") notice = await outside.apple.notice(signedPayload);
    }
    if (!notice) return new Response(null, { status: 401 });
    outside.log(`${store} notice ${notice.kind}: ${await outside.noticed(notice)}`);
    return new Response(null, { status: 204 });
  } catch (error) {
    outside.log(`${store} notice: failed: ${kindOf(error)}`);
    return new Response(null, { status: 503 });
  }
}

/** The accounts server: sends the codes Neon asks it to, hands a browser back to Trovolve, takes the stores' notices, and answers devices. */
export function accountsServer(outside: Outside): (request: Request) => Promise<Response> {
  return async (request) => {
    const address = new URL(request.url);
    if (request.method === "GET" && address.pathname === "/return") return handOn(address);
    const store = request.method === "POST" && /^\/stores\/(apple|google)$/.exec(address.pathname)?.[1];
    if (store) return answerStore(request, store, outside);
    if (request.method !== "POST" || address.pathname !== "/neon-auth") {
      try {
        const answer = await answerDevice(request, address.pathname, {
          accounts: outside.accounts,
          apple: outside.apple,
          google: outside.google,
          takeBack: outside.takeBack,
          readPass: (token) => readPass(token, outside.fetchKeys, outside.issuer, outside.now()),
        });
        return answer ?? new Response(null, { status: 404 });
      } catch (error) {
        outside.log(`${request.method} device: failed: ${kindOf(error)}`);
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
      // Neon asks again at once, three times in all within 15 seconds, and tells the person that the code was sent whatever
      // comes of it, so that nobody learns who has an account. This line is the only sign of it.
      outside.log(`${type}: not sent: ${kindOf(error)}`);
      return new Response(null, { status: 502 });
    }
  };
}
