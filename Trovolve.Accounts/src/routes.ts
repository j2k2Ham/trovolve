import type { Accounts, NewDevice } from "./accounts.ts";
import type { Pass } from "./passes.ts";

/** What answering a device needs. */
export interface AccountRoutes {
  accounts: Accounts;
  /** The pass in a request, or null when it is not Neon's or has run out. */
  readPass: (token: string) => Promise<Pass | null>;
}

const UUID = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;
const KINDS = ["phone", "tablet", "computer"];
const LONGEST_NAME = 60;
const LARGEST_BODY = 4096;

const json = (body: unknown, status = 200) => Response.json(body, { status, headers: { "Cache-Control": "no-store" } });
const done = () => new Response(null, { status: 204 });
const refused = (status: number, error: string) => json({ error }, status);
const signedOut = () => refused(401, "signed_out");

/** The device a request describes, or null when it is not described properly. */
async function describedDevice(request: Request): Promise<NewDevice | null> {
  const text = await request.text();
  if (text.length > LARGEST_BODY) return null;
  let said: Partial<Record<keyof NewDevice, unknown>> | null;
  try {
    said = JSON.parse(text);
  } catch {
    return null;
  }
  const { id, kind, name } = said ?? {};
  if (typeof id !== "string" || !UUID.test(id) || typeof kind !== "string" || !KINDS.includes(kind) || typeof name !== "string") return null;
  const shown = name.replace(/\p{C}/gu, "").trim();
  return shown === "" ? null : { id: id.toLowerCase(), kind: kind as NewDevice["kind"], name: [...shown].slice(0, LONGEST_NAME).join("") };
}

/** The other pass in a request to connect a sign-in, or an empty one when there is none. */
async function otherPass(request: Request): Promise<string> {
  const text = await request.text();
  try {
    const pass: unknown = text.length > LARGEST_BODY ? null : JSON.parse(text)?.pass;
    return typeof pass === "string" ? pass : "";
  } catch {
    return "";
  }
}

/**
 * Answers a device about its account; null when the address is none of these. Signing in, the list of devices,
 * connecting another sign-in and deleting take Neon's pass; the device's own key reads the account and signs the device out, and does nothing else.
 */
export async function answerDevice(request: Request, path: string, { accounts, readPass }: AccountRoutes): Promise<Response | null> {
  const asked = `${request.method} ${path}`;
  const token = /^Bearer (\S+)$/.exec(request.headers.get("authorization") ?? "")?.[1] ?? "";

  if (asked === "GET /account") {
    const account = await accounts.account(token);
    return account ? json(account) : signedOut();
  }
  if (asked === "DELETE /device") {
    await accounts.signOut(token);
    return done();
  }

  const removing = /^DELETE \/devices\/([^/]+)$/.exec(asked)?.[1];
  if (!removing && !["POST /devices", "GET /devices", "GET /fresh", "POST /sign-ins", "DELETE /account"].includes(asked)) return null;
  const pass = await readPass(token);
  if (!pass) return signedOut();

  if (removing) {
    if (!UUID.test(removing)) return refused(404, "no_such_device");
    return (await accounts.remove(pass, removing)) ? done() : signedOut();
  }
  if (asked === "GET /devices") {
    const devices = await accounts.devices(pass);
    return devices ? json({ devices }) : signedOut();
  }
  if (asked === "GET /fresh") {
    const fresh = await accounts.fresh(pass);
    if (fresh === null) return signedOut();
    return fresh ? done() : refused(403, "sign_in_again");
  }
  if (asked === "POST /sign-ins") {
    // Neither sign-in is taken on another's word: each brings the pass Neon gave it.
    const other = await readPass(await otherPass(request));
    const outcome = other && (await accounts.connect(pass, other));
    if (!outcome) return signedOut();
    return outcome === "connected" ? done() : refused(403, "sign_in_again");
  }
  if (asked === "DELETE /account") {
    const outcome = await accounts.delete(pass);
    if (!outcome) return signedOut();
    return outcome === "deleted" ? done() : refused(403, "sign_in_again");
  }

  const device = await describedDevice(request);
  if (!device) return refused(400, "bad_device");
  const outcome = await accounts.signIn(pass, device);
  if (!outcome) return signedOut();
  return "key" in outcome ? json(outcome, 201) : json({ error: "too_many_devices", devices: outcome.full }, 409);
}
