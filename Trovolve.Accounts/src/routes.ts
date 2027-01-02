import type { Accounts, NewDevice } from "./accounts.ts";
import type { AppleStore } from "./apple.ts";
import type { TakeBack } from "./apple-sign-in.ts";
import type { GoogleStore } from "./google.ts";
import type { Pass } from "./passes.ts";
import type { Purchase } from "./plans.ts";

/** What answering a device needs. */
export interface AccountRoutes {
  accounts: Accounts;
  /** The pass in a request, or null when it is not Neon's or has run out. */
  readPass: (token: string) => Promise<Pass | null>;
  apple: AppleStore;
  /** Null until Trovolve is registered with Google Play. */
  google: GoogleStore | null;
  /** Null while the server has no key to ask Apple with. */
  takeBack: TakeBack | null;
}

const UUID = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;
const KINDS = ["phone", "tablet", "computer"];
const LONGEST_NAME = 60;
const LARGEST_BODY = 4096;
/** Apple signs a purchase with its whole chain of certificates. */
const LARGEST_PROOF = 65536;

const json = (body: unknown, status = 200) => Response.json(body, { status, headers: { "Cache-Control": "no-store" } });
const done = () => new Response(null, { status: 204 });
const refused = (status: number, error: string) => json({ error }, status);
const signedOut = () => refused(401, "signed_out");

const DAY_MS = 86_400_000;

/** A day written "2026-11-23" that has come somewhere in the world; undefined for anything else. */
function pastDay(said: unknown): string | undefined {
  if (typeof said !== "string" || !/^\d{4}-\d\d-\d\d$/.test(said)) return undefined;
  const day = new Date(`${said}T00:00:00Z`);
  // February 30 is read as March 2, so a day there is not comes back written otherwise.
  return !Number.isNaN(day.getTime()) && day.toISOString().startsWith(said) && day.getTime() <= Date.now() + DAY_MS ? said : undefined;
}

/** The device a request describes, with the day its person accepted the terms if it says one; null when it is not described properly. */
async function describedDevice(request: Request): Promise<{ device: NewDevice; accepted?: string } | null> {
  const text = await request.text();
  if (text.length > LARGEST_BODY) return null;
  let said: Partial<Record<keyof NewDevice | "accepted", unknown>> | null;
  try {
    said = JSON.parse(text);
  } catch {
    return null;
  }
  const { id, kind, name, accepted } = said ?? {};
  if (typeof id !== "string" || !UUID.test(id) || typeof kind !== "string" || !KINDS.includes(kind) || typeof name !== "string") return null;
  const shown = name.replace(/\p{C}/gu, "").trim();
  if (shown === "") return null;
  // A day that makes no sense, as a wrong clock gives, is no reason to keep the person out.
  return { device: { id: id.toLowerCase(), kind: kind as NewDevice["kind"], name: [...shown].slice(0, LONGEST_NAME).join("") }, accepted: pastDay(accepted) };
}

/** The purchase a device's proof stands for, asked of its store; null when it proves none. */
async function provenPurchase(request: Request, apple: AppleStore, google: GoogleStore | null): Promise<Purchase | "closed" | null> {
  const text = await request.text();
  let said: { store?: unknown; proof?: unknown; renewal?: unknown } | null;
  try {
    said = text.length > LARGEST_PROOF ? null : JSON.parse(text);
  } catch {
    return null;
  }
  const { store, proof, renewal } = said ?? {};
  if (typeof proof !== "string" || proof === "") return null;
  if (store === "apple") return apple.purchase(proof, typeof renewal === "string" ? renewal : undefined);
  if (store !== "google") return null;
  return google ? google.purchase(proof) : "closed";
}

/** One secret a request carries by this name, or an empty one when there is none. */
async function carried(request: Request, name: "pass" | "apple"): Promise<string> {
  const text = await request.text();
  try {
    const secret: unknown = text.length > LARGEST_BODY ? null : JSON.parse(text)?.[name];
    return typeof secret === "string" ? secret : "";
  } catch {
    return "";
  }
}

/**
 * Answers a device about its account; null when the address is none of these. Signing in, the list of devices,
 * connecting another sign-in and deleting take Neon's pass; the device's own key reads the
 * account, gives it what was bought on the device, and signs the device out; a phone's or tablet's also gets a pass with
 * which one computer signs in. It does nothing else.
 */
export async function answerDevice(request: Request, path: string, { accounts, readPass, apple, google, takeBack }: AccountRoutes): Promise<Response | null> {
  const asked = `${request.method} ${path}`;
  const token = /^Bearer (\S+)$/.exec(request.headers.get("authorization") ?? "")?.[1] ?? "";

  if (asked === "GET /account") {
    const account = await accounts.account(token);
    return account ? json(account) : signedOut();
  }
  if (asked === "POST /purchases") {
    // Asked first, so that nobody signed out can make the server ask the stores.
    if (!(await accounts.isSignedIn(token))) return signedOut();
    const bought = await provenPurchase(request, apple, google);
    if (bought === "closed") return refused(503, "store_closed");
    if (!bought) return refused(400, "bad_proof");
    const outcome = await accounts.link(token, bought);
    if (!outcome) return signedOut();
    return outcome === "linked" ? done() : refused(409, "linked_elsewhere");
  }
  if (asked === "DELETE /device") {
    await accounts.signOut(token);
    return done();
  }

  if (asked === "POST /computers/pass") {
    const given = await accounts.passForComputer(token);
    if (!given) return signedOut();
    return given === "computer" ? refused(403, "not_a_phone") : json(given, 201);
  }
  if (asked === "POST /computers") {
    const described = await describedDevice(request);
    if (described?.device.kind !== "computer") return refused(400, "bad_device");
    const signedIn = await accounts.signInComputer(token, described.device, described.accepted);
    return signedIn ? json(signedIn, 201) : signedOut();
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
    const other = await readPass(await carried(request, "pass"));
    const outcome = other && (await accounts.connect(pass, other));
    if (!outcome) return signedOut();
    if (outcome === "plan") return refused(409, "has_plan");
    return outcome === "connected" ? done() : refused(403, "sign_in_again");
  }
  if (asked === "DELETE /account") {
    const token = await carried(request, "apple");
    const outcome = await accounts.delete(pass);
    if (!outcome) return signedOut();
    if (outcome === "stale") return refused(403, "sign_in_again");
    // Told once the account has gone, so that a deletion refused leaves the sign-in working. Neon gives a token only to
    // the person it is for, so one connected to the account is left for them to take back themselves.
    const told = !outcome.ownApple || (token !== "" && takeBack !== null && (await takeBack(token)));
    return json({ appleLeft: outcome.otherApple || !told });
  }

  const described = await describedDevice(request);
  if (!described) return refused(400, "bad_device");
  const outcome = await accounts.signIn(pass, described.device, described.accepted);
  if (!outcome) return signedOut();
  return "key" in outcome ? json(outcome, 201) : json({ error: "too_many_devices", devices: outcome.full }, 409);
}
