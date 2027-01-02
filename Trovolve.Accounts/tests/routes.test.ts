import assert from "node:assert/strict";
import { test } from "node:test";
import type { Accounts, Deleted, Device, NewDevice } from "../src/accounts.ts";
import type { AppleStore } from "../src/apple.ts";
import type { TakeBack } from "../src/apple-sign-in.ts";
import type { GoogleStore } from "../src/google.ts";
import type { Pass } from "../src/passes.ts";
import type { Purchase } from "../src/plans.ts";
import { answerDevice } from "../src/routes.ts";

const ID = "0f8fad5b-d9cb-469f-a165-70867728950e";
const PASS: Pass = { userId: "u", issuedAt: new Date(0) };
const OTHER: Pass = { userId: "o", issuedAt: new Date(0) };
const phone: Device = { id: ID, kind: "phone", name: "Mine", seenAt: new Date(0) };

/** What the stores say was bought, by the proof given. */
const purchase = (id: string) => ({ id }) as Purchase;
const APPLE = { purchase: async (proof, renewal) => (proof === "good" ? purchase(`apple ${renewal}`) : null) } as AppleStore;
const GOOGLE = { purchase: async (token) => purchase(`google ${token}`) } as GoogleStore;

/** Asks for one thing with the token "pass", the accounts answering as they are told and writing down what they are asked. */
async function ask(method: string, path: string, answers: Partial<Accounts> = {}, body?: unknown, authorization: string | null = "Bearer pass", google: GoogleStore | null = null, takeBack: TakeBack | null = null) {
  const asked: unknown[][] = [];
  const accounts = new Proxy(answers, {
    get: (from, name) => (...values: unknown[]) => (asked.push([name, ...values]), (from as Record<string, (...v: unknown[]) => unknown>)[name as string]!(...values)),
  }) as Accounts;
  const request = new Request(`https://x${path}`, {
    method,
    headers: authorization ? { authorization } : {},
    body: body === undefined ? undefined : typeof body === "string" ? body : JSON.stringify(body),
  });
  const answer = await answerDevice(request, path, { accounts, readPass: async (token) => ({ pass: PASS, other: OTHER })[token] ?? null, apple: APPLE, google, takeBack });
  return { asked, status: answer?.status, said: answer?.body ? await answer.json() : null, answer };
}

test("a device signs in and is given its key", async () => {
  const { asked, status, said, answer } = await ask("POST", "/devices", { signIn: async () => ({ key: "k" }) }, { id: ID.toUpperCase(), kind: "phone", name: " Jo's\u0000 phone\n" });
  assert.equal(status, 201);
  assert.deepEqual(said, { key: "k" });
  assert.equal(answer!.headers.get("cache-control"), "no-store");
  assert.deepEqual(asked, [["signIn", PASS, { id: ID, kind: "phone", name: "Jo's phone" }, undefined]]);
});

test("the day the terms were accepted goes with the device, and one that cannot be right is left out", async () => {
  const heard = async (accepted: unknown) => {
    const { asked, status } = await ask("POST", "/devices", { signIn: async () => ({ key: "k" }) }, { id: ID, kind: "phone", name: "x", accepted });
    assert.equal(status, 201);
    return asked[0]![3];
  };
  const inDays = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString().slice(0, 10);
  // It is tomorrow already in the east.
  for (const day of ["2026-11-23", "2024-02-29", inDays(1)]) assert.equal(await heard(day), day);
  for (const day of [null, 20261123, "23 November 2026", "2026-02-30", "2026-13-01", inDays(3)]) assert.equal(await heard(day), undefined);
});

test("a long name is cut", async () => {
  const { asked } = await ask("POST", "/devices", { signIn: async () => ({ key: "k" }) }, { id: ID, kind: "phone", name: "📱".repeat(80) });
  assert.equal((asked[0]![2] as NewDevice).name, "📱".repeat(60));
});

test("a device too many is shown the others", async () => {
  const { status, said } = await ask("POST", "/devices", { signIn: async () => ({ full: [phone] }) }, { id: ID, kind: "phone", name: "x" });
  assert.equal(status, 409);
  assert.deepEqual(said, { error: "too_many_devices", devices: [{ id: ID, kind: "phone", name: "Mine", seenAt: "1970-01-01T00:00:00.000Z" }] });
});

test("a device not described properly is refused", async () => {
  const good = { id: ID, kind: "phone", name: "x" };
  for (const body of ["{", "null", "[]", { ...good, id: "1" }, { ...good, id: 1 }, { ...good, kind: "watch" }, { ...good, kind: 1 }, { ...good, name: 1 }, { ...good, name: " \n" }, { ...good, name: "x".repeat(5000) }]) {
    const { status, said } = await ask("POST", "/devices", {}, body);
    assert.equal(status, 400, JSON.stringify(body).slice(0, 60));
    assert.deepEqual(said, { error: "bad_device" });
  }
});

test("the devices are listed, and one removed", async () => {
  assert.deepEqual((await ask("GET", "/devices", { devices: async () => [phone] })).said.devices.length, 1);
  const { status, asked } = await ask("DELETE", `/devices/${ID}`, { remove: async () => true });
  assert.equal(status, 204);
  assert.deepEqual(asked, [["remove", PASS, ID]]);
  assert.equal((await ask("DELETE", "/devices/1")).status, 404);
});

test("a device reads its account and signs out with its own key", async () => {
  const read = await ask("GET", "/account", { account: async () => ({ storeId: "s", plan: null, email: "a@b.c", hasPassword: true, signIns: [] }) }, undefined, "Bearer key");
  assert.deepEqual([read.status, read.said, read.asked], [200, { storeId: "s", plan: null, email: "a@b.c", hasPassword: true, signIns: [] }, [["account", "key"]]]);
  const out = await ask("DELETE", "/device", { signOut: async () => {} }, undefined, "Bearer key");
  assert.deepEqual([out.status, out.asked], [204, [["signOut", "key"]]]);
});

test("an account is deleted, or a sign-in asked for first", async () => {
  const gone = await ask("DELETE", "/account", { delete: async () => ({ ownApple: false, otherApple: false }) });
  assert.deepEqual([gone.status, gone.said], [200, { appleLeft: false }]);
  const stale = await ask("DELETE", "/account", { delete: async () => "stale" });
  assert.deepEqual([stale.status, stale.said], [403, { error: "sign_in_again" }]);
});

test("Apple is told of its own sign-in once the account has gone, and what is left is said", async () => {
  const deleting = async (own: boolean, other: boolean, body: unknown, takeBack: TakeBack | null, outcome: unknown = { ownApple: own, otherApple: other }) =>
    (await ask("DELETE", "/account", { delete: async () => outcome as Deleted }, body, "Bearer pass", null, takeBack)).said;
  const told: string[] = [];
  const willing: TakeBack = async (token) => told.push(token) > 0;

  assert.deepEqual(await deleting(true, false, { apple: "t1" }, willing), { appleLeft: false });
  assert.deepEqual(await deleting(true, true, { apple: "t2" }, willing), { appleLeft: true }, "one connected is left");
  assert.deepEqual(told, ["t1", "t2"]);

  assert.deepEqual(await deleting(true, false, { apple: "t" }, async () => false), { appleLeft: true }, "Apple could not be told");
  assert.deepEqual(await deleting(true, false, { apple: "t" }, null), { appleLeft: true }, "no key to ask with");
  for (const body of [undefined, {}, { apple: 1 }]) assert.deepEqual(await deleting(true, false, body, willing), { appleLeft: true }, "no token");
  assert.deepEqual(await deleting(false, false, { apple: "t" }, willing), { appleLeft: false }, "no sign-in with Apple");
  assert.deepEqual(await deleting(true, false, { apple: "t" }, willing, "stale"), { error: "sign_in_again" });
  assert.equal(told.length, 2, "nothing more was told");
});

test("another sign-in is connected by its own pass, both signed in lately", async () => {
  const { status, asked } = await ask("POST", "/sign-ins", { connect: async () => "connected" }, { pass: "other" });
  assert.deepEqual([status, asked], [204, [["connect", PASS, OTHER]]]);
  const stale = await ask("POST", "/sign-ins", { connect: async () => "stale" }, { pass: "other" });
  assert.deepEqual([stale.status, stale.said], [403, { error: "sign_in_again" }]);
  assert.equal((await ask("POST", "/sign-ins", { connect: async () => null }, { pass: "other" })).status, 401);
  for (const body of ["{", "null", {}, { pass: 1 }, { pass: "nobody's" }, { pass: "other", more: "x".repeat(5000) }]) {
    const none = await ask("POST", "/sign-ins", {}, body);
    assert.deepEqual([none.status, none.asked], [401, []]);
  }
  assert.equal((await ask("GET", "/fresh", { fresh: async () => true })).status, 204);
  assert.equal((await ask("GET", "/fresh", { fresh: async () => false })).status, 403);
});

test("a pass or key that opens nothing is signed out", async () => {
  const none = { signIn: async () => null, devices: async () => null, remove: async () => false, account: async () => null, delete: async () => null, fresh: async () => null };
  const asked: [string, string, unknown?][] = [["POST", "/devices", { id: ID, kind: "phone", name: "x" }], ["GET", "/devices"], ["DELETE", `/devices/${ID}`], ["GET", "/account"], ["GET", "/fresh"], ["DELETE", "/account"]];
  for (const [method, path, body] of asked)
    for (const authorization of ["Bearer pass", "Bearer nobody", "Basic pass", null]) {
      const { status, said } = await ask(method, path, none, body, authorization);
      assert.deepEqual([status, said], [401, { error: "signed_out" }], `${method} ${path} ${authorization}`);
    }
});

test("a device's key opens nothing that takes a pass", async () => {
  for (const [method, path] of [["POST", "/devices"], ["GET", "/devices"], ["DELETE", `/devices/${ID}`], ["GET", "/fresh"], ["POST", "/sign-ins"], ["DELETE", "/account"]] as const) {
    const { status, asked } = await ask(method, path, {}, undefined, "Bearer key");
    assert.deepEqual([status, asked], [401, []]);
  }
});

test("any other address is not answered", async () => {
  for (const [method, path] of [["GET", "/"], ["PUT", "/devices"], ["GET", "/device"], ["DELETE", "/devices"], ["DELETE", `/devices/${ID}/x`]] as const) assert.equal((await ask(method, path)).answer, null);
});

const signedIn = { isSignedIn: async () => true };

test("a purchase is given to the account once its store vouches for it", async () => {
  const linked = await ask("POST", "/purchases", { ...signedIn, link: async () => "linked" }, { store: "apple", proof: "good", renewal: "r" }, "Bearer key");
  assert.deepEqual([linked.status, linked.asked], [204, [["isSignedIn", "key"], ["link", "key", { id: "apple r" }]]]);
  const plain = await ask("POST", "/purchases", { ...signedIn, link: async () => "linked" }, { store: "apple", proof: "good", renewal: 1 }, "Bearer key");
  assert.deepEqual(plain.asked[1], ["link", "key", { id: "apple undefined" }]);
  const google = await ask("POST", "/purchases", { ...signedIn, link: async () => "linked" }, { store: "google", proof: "t" }, "Bearer key", GOOGLE);
  assert.deepEqual(google.asked[1], ["link", "key", { id: "google t" }]);
});

test("a purchase of another account, or a device signed out meanwhile, is told so", async () => {
  const bought = { store: "apple", proof: "good" };
  const elsewhere = await ask("POST", "/purchases", { ...signedIn, link: async () => "elsewhere" }, bought);
  assert.deepEqual([elsewhere.status, elsewhere.said], [409, { error: "linked_elsewhere" }]);
  assert.equal((await ask("POST", "/purchases", { ...signedIn, link: async () => null }, bought)).status, 401);
  assert.equal((await ask("POST", "/purchases", { isSignedIn: async () => false }, bought)).status, 401);
});

test("a purchase nothing vouches for is refused", async () => {
  for (const body of ["{", "null", { store: "apple" }, { store: "apple", proof: "" }, { store: "apple", proof: "bad" }, { store: "other", proof: "good" }, { store: "apple", proof: "good", more: "x".repeat(70000) }]) {
    const { status, said } = await ask("POST", "/purchases", signedIn, body);
    assert.deepEqual([status, said], [400, { error: "bad_proof" }]);
  }
  const closed = await ask("POST", "/purchases", signedIn, { store: "google", proof: "t" });
  assert.deepEqual([closed.status, closed.said], [503, { error: "store_closed" }]);
});

test("a sign-in with a plan of its own is not connected", async () => {
  const { status, said } = await ask("POST", "/sign-ins", { connect: async () => "plan" }, { pass: "other" });
  assert.deepEqual([status, said], [409, { error: "has_plan" }]);
});

test("a phone is given a pass for a computer, by its own key", async () => {
  const given = await ask("POST", "/computers/pass", { passForComputer: async () => ({ pass: "once" }) }, undefined, "Bearer key");
  assert.deepEqual([given.status, given.said, given.asked], [201, { pass: "once" }, [["passForComputer", "key"]]]);
  const computer = await ask("POST", "/computers/pass", { passForComputer: async () => "computer" }, undefined, "Bearer key");
  assert.deepEqual([computer.status, computer.said], [403, { error: "not_a_phone" }]);
  assert.equal((await ask("POST", "/computers/pass", { passForComputer: async () => null }, undefined, "Bearer key")).status, 401);
});

test("a computer signs in with that pass, and nothing else does", async () => {
  const mac = { id: ID, kind: "computer", name: "Studio iMac", accepted: "2026-11-23" };
  const { status, said, asked } = await ask("POST", "/computers", { signInComputer: async () => ({ key: "k", email: "a@b.c" }) }, mac, "Bearer once");
  assert.deepEqual([status, said], [201, { key: "k", email: "a@b.c" }]);
  assert.deepEqual(asked, [["signInComputer", "once", { id: ID, kind: "computer", name: "Studio iMac" }, "2026-11-23"]]);
  assert.equal((await ask("POST", "/computers", { signInComputer: async () => null }, mac, "Bearer used")).status, 401);
  for (const body of ["{", { ...mac, kind: "phone" }, { ...mac, kind: "tablet" }]) {
    const refused = await ask("POST", "/computers", {}, body, "Bearer once");
    assert.deepEqual([refused.status, refused.said, refused.asked], [400, { error: "bad_device" }, []]);
  }
});
