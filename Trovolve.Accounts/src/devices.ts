import product from "../../product.json" with { type: "json" };

/** What a device is. Only phones and tablets count toward an account's limit. */
export type DeviceKind = "phone" | "tablet" | "computer";

/** How many phones and tablets an account may be signed in on at once. */
export const DEVICES_PER_ACCOUNT = product.devicesPerAccount;

/** Whether one more device may sign in to an account already signed in on these. */
export function hasRoomFor(joining: DeviceKind, signedIn: readonly DeviceKind[], limit = DEVICES_PER_ACCOUNT): boolean {
  return joining === "computer" || signedIn.filter((kind) => kind !== "computer").length < limit;
}
