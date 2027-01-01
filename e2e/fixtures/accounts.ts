// The two servers an account is kept on, Neon Auth and Trovolve's own, stood in for on this computer: the program asks
// them over HTTP as it asks the real ones, and seals what they give it.
import { createServer, type Server } from 'node:http';
import type { AddressInfo } from 'node:net';

/** The code every email would hold. */
export const CODE = '246810';

/** What every sign-in the servers give out begins with, so that a test can look for one where none should be. */
export const SESSION = 'session-of-jo-';

interface Device { readonly id: string; readonly kind: string; readonly name: string; readonly seenAt: string }

/** One account and its devices, as the servers keep them. */
export class AccountServers {
  /** The devices signed in, each by its key. */
  readonly devices = new Map<string, Device>();
  /** The addresses a code was sent to. */
  readonly codes: string[] = [];
  /** The addresses a code to set a password was sent to. */
  readonly passwordCodes: string[] = [];
  /** The account's password; none until one is set. */
  password?: string;
  /** The person signed in within the last ten minutes, as deleting the account needs. */
  fresh = true;
  /** The sign-in used for the list of devices still lasts, as it does for a week. */
  lasting = true;
  /** The sign-ins connected to jo@example.com's, by the address of each. */
  readonly connected = new Map<string, 'google' | 'apple'>();
  private provider: 'google' | 'apple' = 'google';
  /** The address Google and Apple say the person has. */
  browserOpens = 'jo@example.com';
  /** The answers brought back by a browser that are still unused, each with the challenge it needs. */
  private readonly answers = new Map<string, string>();
  /** The account's plan, as its server says it; none until a test gives it one. */
  plan: { tier: string; kind: string; store: string; started: string; until: string; renews: boolean } | null = null;
  private made = 0;
  private server!: Server;

  /** The account is signed in on as many phones and tablets as it may be: another waits until one of them is signed out. */
  full = false;

  /** Starts answering, on a port of its own unless one is given; gives the address of both. */
  async start(port = 0): Promise<string> {
    this.server = createServer(async (req, res) => {
      let body = '';
      for await (const chunk of req) body += String(chunk);
      const to = new URL(req.url!, `http://${req.headers.host}`);
      if (to.pathname === '/google' || to.pathname === '/apple') { res.writeHead(200, { 'Content-Type': 'text/html' }).end(this.providersPage(to)); return; }
      // Trovolve's own page, which hands the browser on to the program, or to the phone's app.
      if (to.pathname === '/return') {
        const program = to.searchParams.get('port');
        // Only the port is the asker's, so that the browser goes to this computer and nowhere else, as from the real page.
        const back = new URL(program ? 'http://127.0.0.1/api/account/browser/back' : 'com.lostcreekforge.trovolve.auth:/account');
        if (program) back.port = program;
        back.search = to.search;
        res.writeHead(302, { Location: back.href }).end();
        return;
      }
      if (to.pathname === '/get-session') {
        const answer = to.searchParams.get('neon_auth_session_verifier')!;
        const right = this.answers.get(answer) === req.headers.cookie;
        this.answers.delete(answer);
        const { status, answer: said, cookie } = right ? this.signedIn(this.browserOpens) : { status: 400, answer: {}, cookie: undefined };
        res.writeHead(status, { 'Content-Type': 'application/json', ...(cookie && { 'Set-Cookie': `session_token=${cookie}; Path=/` }) }).end(JSON.stringify(said));
        return;
      }
      if (to.pathname === '/sign-in/social') {
        const { provider, callbackURL } = JSON.parse(body) as Record<string, string>;
        this.provider = provider as 'google' | 'apple';
        const challenge = `session_challenge=c${++this.made}`;
        res.writeHead(200, { 'Content-Type': 'application/json', 'Set-Cookie': `${challenge}; Path=/` })
          .end(JSON.stringify({ url: `${to.origin}/${provider}?${new URLSearchParams({ back: callbackURL, challenge })}`, redirect: false }));
        return;
      }
      const { status, answer, cookie } = this.answer(`${req.method} ${req.url}`, body ? JSON.parse(body) : {}, req.headers.authorization?.replace('Bearer ', '') ?? '');
      if (cookie) res.setHeader('Set-Cookie', `session_token=${cookie}; Path=/; HttpOnly`);
      res.writeHead(status, { 'Content-Type': 'application/json' }).end(status === 204 ? undefined : JSON.stringify(answer));
    });
    await new Promise<void>(up => this.server.listen(port, '127.0.0.1', up));
    return `http://127.0.0.1:${(this.server.address() as AddressInfo).port}`;
  }

  async stop() {
    this.server.closeAllConnections();
    await new Promise(down => this.server.close(down));
  }

  private answer(asked: string, body: Record<string, string>, bearer: string): { status: number; answer?: unknown; cookie?: string } {
    const no = { status: 401, answer: { error: 'signed_out' } };
    const wrong = { status: 400, answer: { code: 'INVALID_OTP' } };
    switch (asked) {
      case 'POST /email-otp/send-verification-otp': (body.type === 'sign-in' ? this.codes : this.passwordCodes).push(body.email); return { status: 200, answer: { success: true } };
      case 'POST /sign-in/email-otp':
        return body.otp === CODE ? this.signedIn(body.email) : wrong;
      case 'POST /sign-in/email':
        return body.password === this.password ? this.signedIn(body.email) : { status: 401, answer: { code: 'INVALID_EMAIL_OR_PASSWORD' } };
      case 'POST /sign-up/email': return { status: 200, answer: { token: null } };
      case 'POST /email-otp/reset-password':
        if (body.otp !== CODE) return wrong;
        this.password = body.password;
        this.devices.clear();
        return { status: 200, answer: { success: true } };
      case 'GET /list-accounts': return { status: 200, answer: [] };
      case 'GET /token': return this.lasting ? { status: 200, answer: { token: 'pass' } } : no;
      case 'POST /sign-out': return { status: 200, answer: { success: true } };
      case 'GET /devices': return { status: 200, answer: { devices: [...this.devices.values()] } };
      case 'GET /account': return this.devices.has(bearer) ? { status: 200, answer: { email: '', hasPassword: this.password !== undefined, signIns: this.signIns(), storeId: '6a1b7c1e-0000-4000-8000-000000000001', plan: this.plan } } : no;
      case 'GET /fresh': return this.fresh ? { status: 204 } : { status: 403, answer: { error: 'sign_in_again' } };
      case 'POST /sign-ins':
        this.connected.set(this.browserOpens, this.provider);
        return { status: 204 };
      case 'DELETE /device': this.devices.delete(bearer); return { status: 204 };
      case 'DELETE /account':
        if (!this.fresh) return { status: 403, answer: { error: 'sign_in_again' } };
        this.devices.clear();
        // Our server has no pass to tell Apple of a sign-in that was connected, so the person is told instead.
        return { status: 200, answer: { appleLeft: [...this.connected.values()].includes('apple') } };
      case 'POST /devices': {
        if (this.full) return { status: 409, answer: { error: 'too_many_devices', devices: [...this.devices.values()].filter(d => d.kind !== 'computer') } };
        this.remove(body.id);
        const key = `key-${++this.made}`;
        this.devices.set(key, { id: body.id, kind: body.kind, name: body.name, seenAt: new Date().toISOString() });
        return { status: 201, answer: { key } };
      }
    }
    if (!asked.startsWith('DELETE /devices/')) return { status: 404, answer: {} };
    this.remove(decodeURIComponent(asked.slice('DELETE /devices/'.length)));
    this.full = false;
    return { status: 204 };
  }

  private signIns() {
    return [{ email: 'jo@example.com', password: this.password !== undefined, google: false, apple: false },
      ...[...this.connected].map(([email, by]) => ({ email, password: false, google: by === 'google', apple: by === 'apple' }))];
  }

  /** Google's or Apple's page, where the person says yes or no. */
  private providersPage(at: URL): string {
    const answer = `a${++this.made}`;
    this.answers.set(answer, at.searchParams.get('challenge')!);
    const back = at.searchParams.get('back')!;
    return `<title>Sign in</title><a href="${back}&neon_auth_session_verifier=${answer}">Yes, sign in</a> <a href="${back}&error=access_denied">No</a>`;
  }

  private signedIn(email: string) {
    [this.fresh, this.lasting] = [true, true];
    return { status: 200, answer: { user: { email } }, cookie: `${SESSION}${++this.made}` };
  }

  private remove(id: string) {
    for (const [key, device] of this.devices) if (device.id === id) this.devices.delete(key);
  }
}
