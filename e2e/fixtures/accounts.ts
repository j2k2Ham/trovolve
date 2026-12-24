// The two servers an account is kept on, Neon Auth and Trovolve's own, stood in for on this computer: the program asks
// them over HTTP as it asks the real ones, and seals what they give it.
import { createServer, type Server } from 'node:http';
import type { AddressInfo } from 'node:net';

/** The code every email would hold. */
export const CODE = '246810';

interface Device { readonly id: string; readonly kind: string; readonly name: string; readonly seenAt: string }

/** One account and its devices, as the servers keep them. */
export class AccountServers {
  /** The devices signed in, each by its key. */
  readonly devices = new Map<string, Device>();
  /** The addresses a code was sent to. */
  readonly codes: string[] = [];
  /** The person signed in within the last ten minutes, as deleting the account needs. */
  fresh = true;
  /** The sign-in used for the list of devices still lasts, as it does for a week. */
  lasting = true;
  private made = 0;
  private server!: Server;

  /** Starts answering; gives the address of both. */
  async start(): Promise<string> {
    this.server = createServer(async (req, res) => {
      let body = '';
      for await (const chunk of req) body += String(chunk);
      const { status, answer, cookie } = this.answer(`${req.method} ${req.url}`, body ? JSON.parse(body) : {}, req.headers.authorization?.replace('Bearer ', '') ?? '');
      if (cookie) res.setHeader('Set-Cookie', `session_token=${cookie}; Path=/; HttpOnly`);
      res.writeHead(status, { 'Content-Type': 'application/json' }).end(status === 204 ? undefined : JSON.stringify(answer));
    });
    await new Promise<void>(up => this.server.listen(0, '127.0.0.1', up));
    return `http://127.0.0.1:${(this.server.address() as AddressInfo).port}`;
  }

  async stop() {
    this.server.closeAllConnections();
    await new Promise(down => this.server.close(down));
  }

  private answer(asked: string, body: Record<string, string>, bearer: string): { status: number; answer?: unknown; cookie?: string } {
    const no = { status: 401, answer: { error: 'signed_out' } };
    switch (asked) {
      case 'POST /email-otp/send-verification-otp': this.codes.push(body.email); return { status: 200, answer: { success: true } };
      case 'POST /sign-in/email-otp':
        if (body.otp !== CODE) return { status: 400, answer: { code: 'INVALID_OTP' } };
        [this.fresh, this.lasting] = [true, true];
        return { status: 200, answer: { user: { email: body.email } }, cookie: `s${++this.made}` };
      case 'GET /token': return this.lasting ? { status: 200, answer: { token: 'pass' } } : no;
      case 'POST /sign-out': return { status: 200, answer: { success: true } };
      case 'GET /devices': return { status: 200, answer: { devices: [...this.devices.values()] } };
      case 'GET /account': return this.devices.has(bearer) ? { status: 200, answer: { email: '' } } : no;
      case 'DELETE /device': this.devices.delete(bearer); return { status: 204 };
      case 'DELETE /account':
        if (!this.fresh) return { status: 403, answer: { error: 'sign_in_again' } };
        this.devices.clear();
        return { status: 204 };
      case 'POST /devices': {
        this.remove(body.id);
        const key = `key-${++this.made}`;
        this.devices.set(key, { id: body.id, kind: body.kind, name: body.name, seenAt: new Date().toISOString() });
        return { status: 201, answer: { key } };
      }
    }
    if (!asked.startsWith('DELETE /devices/')) return { status: 404, answer: {} };
    this.remove(decodeURIComponent(asked.slice('DELETE /devices/'.length)));
    return { status: 204 };
  }

  private remove(id: string) {
    for (const [key, device] of this.devices) if (device.id === id) this.devices.delete(key);
  }
}
