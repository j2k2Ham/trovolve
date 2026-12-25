/** What Neon adds to the address it sends the browser back to: the one-time answer, or why there is none. */
const CARRIED = ["neon_auth_session_verifier", "error"];

/**
 * Hands the browser on from Google or Apple to the Trovolve waiting on this computer, as Neon returns only to a web
 * address it was told of. The answer it carries opens nothing without the secret that program kept, and it goes
 * nowhere but to this computer itself, so the page cannot be used to send anyone elsewhere. The ticket is the program's
 * own mark of the sign-in it began, by which it knows a browser it sent out from any other page's request.
 */
export function handOn(address: URL): Response {
  const port = address.searchParams.get("port") ?? "";
  if (!/^\d{4,5}$/.test(port) || Number(port) < 1024 || Number(port) > 65535) return new Response(null, { status: 400 });
  const ticket = address.searchParams.get("ticket") ?? "";
  if (!/^[\w-]{16,64}$/.test(ticket)) return new Response(null, { status: 400 });

  const back = new URL(`http://127.0.0.1:${port}/api/account/browser/back?ticket=${ticket}`);
  for (const name of CARRIED) {
    const value = address.searchParams.get(name);
    if (value !== null) back.searchParams.set(name, value);
  }
  return new Response(null, {
    status: 302,
    headers: { Location: back.href, "Cache-Control": "no-store", "Referrer-Policy": "no-referrer" },
  });
}
