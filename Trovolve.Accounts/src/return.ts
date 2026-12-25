/** What Neon adds to the address it sends the browser back to: the one-time answer, or why there is none. */
const CARRIED = ["neon_auth_session_verifier", "error"];

/** Where a phone hands the browser back to its Trovolve app: an address no web site has. */
const APP = "com.lostcreekforge.trovolve.auth:/account";

/**
 * Hands the browser on from Google or Apple to the Trovolve waiting on this computer, or to the app on this phone when no
 * port is named, as Neon returns only to a web address it was told of. The answer it carries opens nothing without the
 * secret that program kept, so another app that took the phone's address could not use it, and it goes
 * nowhere but to this device itself, so the page cannot be used to send anyone elsewhere. The ticket is the program's
 * own mark of the sign-in it began, by which it knows a browser it sent out from any other page's request.
 */
export function handOn(address: URL): Response {
  const port = address.searchParams.get("port");
  if (port !== null && (!/^\d{4,5}$/.test(port) || Number(port) < 1024 || Number(port) > 65535)) return new Response(null, { status: 400 });
  const ticket = address.searchParams.get("ticket") ?? "";
  if (!/^[\w-]{16,64}$/.test(ticket)) return new Response(null, { status: 400 });

  const back = new URL(`${port === null ? APP : `http://127.0.0.1:${port}/api/account/browser/back`}?ticket=${ticket}`);
  for (const name of CARRIED) {
    const value = address.searchParams.get(name);
    if (value !== null) back.searchParams.set(name, value);
  }
  return new Response(null, {
    status: 302,
    headers: { Location: back.href, "Cache-Control": "no-store", "Referrer-Policy": "no-referrer" },
  });
}
