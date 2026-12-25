import React, { useEffect, useEffectEvent, useId, useRef, useState } from 'react';
import { cancelBrowserSignIn, connectedByBrowser, connectInBrowser, deleteAccount, refreshAccount, removeAccountDevice, sendAccountCode, sendPasswordCode, setAccountPassword, signedInByBrowser, signInToAccount, signInWithPassword, signOutOfAccount, startBrowserSignIn, useAccount, useAccountDevices, useBrowserSignIn } from '../lib/apiClient';
import type { AccountDeviceDto, AccountProvider, AccountSignInDto } from '../types';
import { AppleLogo, GoogleLogo } from './AccountLogos';
import { ConfirmDialog } from './ConfirmDialog';
import type { ToastKind } from './Toaster';

interface Props {
  /** Says what happened, as every message is said. */
  notify(message: string, kind: ToastKind): void;
  /** A question is up over the window, which leaves Escape to it. */
  onAsking(asking: boolean): void;
}

type Question = { readonly about: 'signOut' | 'delete' } | { readonly about: 'remove'; readonly device: AccountDeviceDto };

const said = (e: unknown) => (e instanceof Error ? e.message : String(e));
const field = 'h-11 w-full rounded-lg border border-line bg-s1 px-3 text-[15px] text-t1';
const KINDS: Record<AccountDeviceDto['kind'], string> = { phone: 'Phone', tablet: 'Tablet', computer: 'Computer' };
const seen = (at: string) => new Date(at).toLocaleDateString(undefined, { day: 'numeric', month: 'short', year: 'numeric' });

/** How a person signs in: with an emailed code, with their password, or by setting a password with a code emailed for it. */
type Way = 'code' | 'password' | 'set';

interface PasswordFieldProps {
  readonly label: string;
  /** What a password manager is to do: fill in the one it has, or offer one of its own. */
  readonly autoComplete: 'current-password' | 'new-password';
  readonly typed: React.RefObject<HTMLInputElement | null>;
  /** What it must hold, said under it. */
  readonly rule?: string;
}

/** A password as it is typed, hidden until its person asks to see it. */
function PasswordField({ label, autoComplete, typed, rule }: PasswordFieldProps) {
  const [shown, setShown] = useState(false);
  const id = useId();
  return (
    <div className="flex flex-col gap-1 text-[13px] text-t2">
      <label htmlFor={id}>{label}</label>
      <div className="flex gap-2">
        <input id={id} ref={typed} type={shown ? 'text' : 'password'} autoComplete={autoComplete} autoCapitalize="none" spellCheck={false} aria-describedby={rule && `${id}-rule`} className={field} />
        <button type="button" onClick={() => setShown(!shown)} aria-label={shown ? 'Hide password' : 'Show password'} className="pill-quiet h-11 shrink-0 px-4 text-[13px]">{shown ? 'Hide' : 'Show'}</button>
      </div>
      {rule && <p id={`${id}-rule`} className="text-[12.5px]">{rule}</p>}
    </div>
  );
}

const PROVIDERS = [{ provider: 'google', name: 'Google', Logo: GoogleLogo }, { provider: 'apple', name: 'Apple', Logo: AppleLogo }] as const;

/** Where the person went to sign in, and with whom. */
interface Away {
  readonly name: string;
  readonly url: string;
}

/** Opens a tab for the address begun with, if any, and gives that address. */
async function inATab(begin: () => Promise<string | null>): Promise<string | null> {
  // Opened as the button is pressed, or the browser would take it for a pop-up; sent on once its address is known.
  const tab = window.open('', '_blank');
  let url: string | null = null;
  try {
    url = await begin();
    if (tab && url) { tab.opener = null; tab.location.replace(url); }
    return url;
  } finally {
    if (!url) tab?.close();
  }
}

interface SigningInElsewhereProps {
  /** With whom: Google or Apple. */
  readonly name: string;
  /** Their page. */
  readonly url: string;
  /** The person is back: signed in, or why not. */
  onBack(problem: string | null): void;
  onCancel(): void;
}

/** While the person signs in with Google or Apple in another tab. That tab may be closed there without a word, so this always offers it again. */
function SigningInElsewhere({ name, url, onBack, onCancel }: SigningInElsewhereProps) {
  const at = useBrowserSignIn().data;
  const back = useEffectEvent(onBack);
  const over = at !== undefined && at.state !== 'waiting';
  const problem = at?.problem ?? null;
  useEffect(() => { if (over) back(problem); }, [over, problem]);
  return (
    <div className="flex flex-col gap-2.5">
      <p role="status" className="text-[13px] text-t2">Sign in with {name} in the tab that opened, then come back here. If no tab opened, or you closed it, <a href={url} target="_blank" rel="noopener noreferrer" className="font-medium text-t1 underline">open {name}&rsquo;s page</a>.</p>
      <div><button type="button" onClick={onCancel} className="pill-quiet h-10 px-4 text-[14px]">Cancel</button></div>
    </div>
  );
}

interface SignInFormProps {
  /** The account's own address when signing in again, which cannot be another. */
  readonly known?: string;
  /** The way it starts with. */
  readonly first: Way;
  /** The person may take another way: how the account signs in is not known. */
  readonly either: boolean;
  /** What the button that signs in says, and does. */
  readonly label: 'Sign in' | 'Delete account' | 'Connect Google' | 'Connect Apple';
  /** Once signed in, and whether that set a password. */
  onSignedIn(email: string, passwordSet: boolean): Promise<void> | void;
  onCancel?(): void;
  notify(message: string, kind: ToastKind): void;
}

/** Signing in: with Google or Apple in the browser, or the address, then its password, or the code that was sent to it, with a password to set where one was asked for. */
function SignInForm({ known, first, either, label, onSignedIn, onCancel, notify }: SignInFormProps) {
  const [way, setWay] = useState(first);
  const [email, setEmail] = useState(known ?? '');
  const [sent, setSent] = useState(false);
  const [busy, setBusy] = useState(false);
  const [away, setAway] = useState<Away>();
  const code = useRef<HTMLInputElement>(null);
  const password = useRef<HTMLInputElement>(null);
  const setting = way === 'set';

  async function doing(work: () => Promise<void>) {
    setBusy(true);
    try { await work(); } catch (e) { notify(said(e), 'error'); } finally { setBusy(false); }
  }
  const send = () => doing(async () => { await (setting ? sendPasswordCode : sendAccountCode)(email); setSent(true); });
  const signIn = () => doing(async () => {
    const account = way === 'password' ? await signInWithPassword(email, password.current!.value)
      : setting ? await setAccountPassword(email, code.current!.value, password.current!.value)
        : await signInToAccount(email, code.current!.value);
    await onSignedIn(account.email!, setting);
  });

  const goTo = (provider: AccountProvider, name: string) => doing(async () => setAway({ name, url: (await inATab(() => startBrowserSignIn(provider)))! }));
  const back = (problem: string | null) => {
    setAway(undefined);
    if (problem === null) void doing(async () => onSignedIn((await signedInByBrowser()).email!, false));
    else notify(problem, 'error');
  };

  const main = `${label === 'Delete account' ? 'pill-rose' : 'pill-brand'} h-10 px-5 text-[14px]`;
  const quiet = 'pill-quiet h-10 px-4 text-[14px]';
  const cancel = onCancel && <button type="button" onClick={onCancel} className={quiet}>Cancel</button>;
  const address = <strong className="font-semibold text-t1 [overflow-wrap:anywhere]">{email.trim()}</strong>;
  const addressField = known === undefined
    && <label className="flex flex-col gap-1 text-[13px] text-t2">Email address<input type="email" autoComplete="email" value={email} onChange={e => setEmail(e.target.value)} className={field} /></label>;

  // Deleting and connecting ask for more than a browser that may already be signed in to Google or Apple by itself.
  const browser = !setting && label === 'Sign in' && (
    <div role="group" aria-label="Other ways to sign in" className="mt-1 flex flex-wrap gap-2.5 border-t border-line pt-3.5">
      {PROVIDERS.map(({ provider, name, Logo }) => (
        <button key={provider} type="button" disabled={busy} onClick={() => void goTo(provider, name)} className={`${quiet} inline-flex items-center gap-2`}><Logo />Continue with {name}</button>
      ))}
    </div>
  );

  if (away) {
    return <SigningInElsewhere {...away} onBack={back} onCancel={() => { setAway(undefined); void doing(cancelBrowserSignIn); }} />;
  }
  if (way === 'password') {
    return (
      <form noValidate className="flex flex-col gap-2.5" onSubmit={e => { e.preventDefault(); void signIn(); }}>
        {addressField || <p className="text-[13px] text-t2">Type the password of {address}.</p>}
        <PasswordField label="Password" autoComplete="current-password" typed={password} />
        <div className="flex flex-wrap gap-2.5">
          <button type="submit" disabled={busy} className={main}>{label}</button>
          <button type="button" disabled={busy} onClick={() => setWay('set')} className={quiet}>Forgot password</button>
          {known === undefined && <button type="button" disabled={busy} onClick={() => setWay('set')} className={quiet}>Create an account</button>}
          {either && <button type="button" disabled={busy} onClick={() => setWay('code')} className={quiet}>Use an emailed code</button>}
          {cancel}
        </div>
        {browser}
      </form>
    );
  }
  if (!sent) {
    return (
      <form noValidate className="flex flex-col gap-2.5" onSubmit={e => { e.preventDefault(); void send(); }}>
        {addressField || <p className="text-[13px] text-t2">We email a code to {address}.</p>}
        {setting && <p className="text-[13px] text-t2">With the code, you set a password. From then on you sign in with the password, not with emailed codes, and every other device signed in to your account is signed out.</p>}
        <div className="flex flex-wrap gap-2.5">
          <button type="submit" disabled={busy} className="pill-brand h-10 px-5 text-[14px]">Email me a code</button>
          {either && <button type="button" disabled={busy} onClick={() => setWay('password')} className={quiet}>{setting ? 'Back' : 'Use a password'}</button>}
          {cancel}
        </div>
        {browser}
      </form>
    );
  }
  return (
    <form noValidate className="flex flex-col gap-2.5" onSubmit={e => { e.preventDefault(); void signIn(); }}>
      <p role="status" className="text-[13px] text-t2">Check {address} for an email from Trovolve. The code in it works once, for 5 minutes.</p>
      <label className="flex flex-col gap-1 text-[13px] text-t2">
        Code
        {/* The person is on the way back from their email with the code, so the field takes the keyboard at once. */}
        {/* eslint-disable-next-line jsx-a11y/no-autofocus */}
        <input ref={code} autoFocus inputMode="numeric" autoComplete="one-time-code" maxLength={12} className={`${field} font-mono tracking-[0.2em]`} />
      </label>
      {setting && (
        <>
          {/* Tells a password manager whose password this is. */}
          <input type="text" autoComplete="username" value={email.trim()} readOnly hidden />
          <PasswordField label="New password" autoComplete="new-password" typed={password} rule="At least 10 characters, with a capital letter, a number and a special character such as ! or ?." />
        </>
      )}
      <div className="flex flex-wrap gap-2.5">
        <button type="submit" disabled={busy} className={main}>{setting && label === 'Sign in' ? 'Set password' : label}</button>
        <button type="button" disabled={busy} onClick={() => void send().then(() => { code.current!.value = ''; code.current!.focus(); })} className={quiet}>Email another code</button>
        {cancel || <button type="button" onClick={() => setSent(false)} className={quiet}>Use another address</button>}
      </div>
    </form>
  );
}

interface ConnectionsProps {
  /** Every sign-in that opens the account; not known until its server has said. */
  readonly signIns?: readonly AccountSignInDto[];
  /** The address the person proves themselves with. */
  readonly known: string;
  readonly hasPassword?: boolean;
  notify(message: string, kind: ToastKind): void;
}

/** Whether a Google and an Apple Account open this account, each with Connect until one does. */
function Connections({ signIns, known, hasPassword, notify }: ConnectionsProps) {
  const heading = useId();
  const [busy, setBusy] = useState(false);
  const [away, setAway] = useState<Away>();
  // Which was pressed, while the person signs in here again first.
  const [proving, setProving] = useState<(typeof PROVIDERS)[number]>();

  async function connect(to: (typeof PROVIDERS)[number]) {
    setBusy(true);
    try {
      const url = await inATab(() => connectInBrowser(to.provider));
      setProving(url ? undefined : to);
      setAway(url ? { name: to.name, url } : undefined);
    } catch (e) { notify(said(e), 'error'); } finally { setBusy(false); }
  }
  function back(problem: string | null) {
    if (problem === null) {
      notify(`${away!.name} connected. It now opens this account too.`, 'ok');
      void connectedByBrowser();
    } else notify(problem, 'error');
    setAway(undefined);
  }

  if (away) {
    return <SigningInElsewhere {...away} onBack={back} onCancel={() => { setAway(undefined); void cancelBrowserSignIn().catch(e => notify(said(e), 'error')); }} />;
  }
  if (proving) {
    return (
      <div className="flex flex-col gap-2">
        <p className="text-[13px] text-t2">Before {proving.name} is connected, sign in once more, so that nobody else at this computer can add a way into your account.</p>
        <SignInForm known={known} first={hasPassword ? 'password' : 'code'} either={hasPassword === undefined} label={`Connect ${proving.name}`} onSignedIn={() => connect(proving)} onCancel={() => setProving(undefined)} notify={notify} />
      </div>
    );
  }
  if (!signIns) return null;
  return (
    <div className="flex flex-col gap-2">
      <h3 id={heading} className="text-[14px] font-medium">Google and Apple</h3>
      <ul aria-labelledby={heading} className="flex flex-col divide-y divide-line rounded-xl border border-line">
        {PROVIDERS.map(to => {
          const addresses = signIns.filter(s => s[to.provider]).map(s => s.email);
          return (
            <li key={to.provider} className="flex min-h-[54px] items-center gap-3 px-4 py-2">
              <to.Logo />
              <span className="flex min-w-0 flex-1 flex-col">
                <span className="text-[14.5px] font-medium">{to.name}</span>
                <span className="text-[12.5px] text-t2 [overflow-wrap:anywhere]">{addresses.length > 0 ? `Connected · ${addresses.join(', ')}` : 'Not connected'}</span>
              </span>
              {addresses.length === 0 && <button type="button" disabled={busy} onClick={() => void connect(to)} className="pill-quiet h-8 shrink-0 px-3 text-[13px]">Connect {to.name}</button>}
            </li>
          );
        })}
      </ul>
      <p className="text-[12.5px] text-t2">Once connected, it opens this account even if its email address is another. If it has a Trovolve account of its own, the two become one, and the devices signed in to that one are signed out.</p>
    </div>
  );
}

/** The devices the account is signed in on, each but this one with Remove. */
function Devices({ known, onRemove, onSignedOut, notify }: { readonly known: string; onRemove(device: AccountDeviceDto): void; onSignedOut(): void; notify(message: string, kind: ToastKind): void }) {
  const { data, error, mutate } = useAccountDevices(true);
  const [again, setAgain] = useState(false);
  const heading = useId();
  // Asking for the devices is how this one learns that it was signed out from another.
  const signedOut = useEffectEvent(onSignedOut);
  const state = data?.state;
  useEffect(() => { if (state === 'signedOut') signedOut(); }, [state]);

  let body: React.ReactNode;
  if (error) {
    body = (
      <div className="flex flex-wrap items-center gap-3">
        <p className="min-w-0 flex-1 text-[13px] text-t2">{said(error)}</p>
        <button type="button" onClick={() => void mutate()} className="pill-quiet h-9 px-4 text-[13px]">Try again</button>
      </div>
    );
  } else if (data?.state === 'signInAgain') {
    body = again
      ? <SignInForm known={known} first={data.hasPassword ? 'password' : 'code'} either={false} label="Sign in" onSignedIn={() => setAgain(false)} onCancel={() => setAgain(false)} notify={notify} />
      : (
        <div className="flex flex-wrap items-center gap-3">
          <p className="min-w-0 flex-1 text-[13px] text-t2">It is more than a week since you signed in here. Sign in again to see your devices.</p>
          <button type="button" onClick={() => setAgain(true)} className="pill-quiet h-9 px-4 text-[13px]">Sign in again</button>
        </div>
      );
  } else if (data?.state !== 'done') {
    body = <p role="status" className="text-[13px] text-t2">Finding your devices…</p>;
  } else {
    body = (
      <ul aria-labelledby={heading} className="flex flex-col divide-y divide-line rounded-xl border border-line">
        {data.devices.map(d => (
          <li key={d.id} className="flex min-h-[54px] items-center gap-3 px-4 py-2">
            <span className="flex min-w-0 flex-1 flex-col">
              <span className="text-[14.5px] font-medium [overflow-wrap:anywhere]">{d.name}</span>
              <span className="text-[12.5px] text-t2">{KINDS[d.kind]} · {d.thisOne ? 'This computer' : `Last used ${seen(d.seenAt)}`}</span>
            </span>
            {!d.thisOne && <button type="button" aria-label={`Remove ${d.name}`} onClick={() => onRemove(d)} className="pill-quiet h-8 shrink-0 px-3 text-[13px]">Remove</button>}
          </li>
        ))}
      </ul>
    );
  }
  return <div className="flex flex-col gap-2"><h3 id={heading} className="text-[14px] font-medium">Signed in on</h3>{body}</div>;
}

/** Account, in Settings on a computer: signing in with an emailed code, a password, Google or Apple, connecting those two, the devices signed in, signing out and deleting the account. Nothing where there are no accounts. */
export function AccountSettings({ notify, onAsking }: Props) {
  const account = useAccount().data;
  const opened = useAccountDevices(Boolean(account?.email)).data;
  const hasPassword = opened?.hasPassword ?? undefined;
  const [question, setQuestion] = useState<Question>();
  const [busy, setBusy] = useState(false);
  // Deleting was confirmed, and waits for the person to sign in again.
  const [deleting, setDeleting] = useState(false);
  const [settingPassword, setSettingPassword] = useState(false);
  if (!account?.available) return null;
  const { email } = account;

  function ask(next?: Question) {
    setQuestion(next);
    onAsking(next !== undefined);
  }

  async function carryOut(work: () => Promise<void>) {
    setBusy(true);
    try { await work(); } catch (e) { notify(said(e), 'error'); } finally { setBusy(false); ask(); }
  }
  function signedOutElsewhere() {
    notify('This computer was signed out of your account from another device.', 'ok');
    void refreshAccount();
  }
  async function signOut() {
    const told = await signOutOfAccount();
    notify(told ? 'Signed out.' : 'Signed out here. Trovolve could not reach your account, which lists this computer until you remove it there.', 'ok');
  }
  async function remove(device: AccountDeviceDto) {
    if (await removeAccountDevice(device.id) === 'done') notify(`Signed out ${device.name}.`, 'ok');
  }
  async function deleteIt() {
    const state = await deleteAccount();
    setDeleting(state === 'signInAgain');
    if (state === 'done') notify('Your Trovolve account was deleted.', 'ok');
    if (state === 'signedOut') signedOutElsewhere();
  }

  let body: React.ReactNode;
  if (!email) {
    body = (
      <>
        <p className="text-[13px] text-t2">The free plan needs no account. Every other plan does, so that it can follow you to your other devices. If you have no account, signing in makes one; you must be at least 13.</p>
        <SignInForm first="code" either label="Sign in" notify={notify} onSignedIn={(now, passwordSet) => notify(`${passwordSet ? 'Password set. ' : ''}Signed in as ${now}.`, 'ok')} />
      </>
    );
  } else {
    // The password may be another connected sign-in's: it goes with that address, and the account is sent no codes.
    const withPassword = (opened?.signIns ?? []).filter(s => s.password).map(s => s.email);
    const known = withPassword.length === 0 || withPassword.includes(email) ? email : withPassword[0];
    body = (
      <>
        <div className="flex flex-wrap items-center gap-3">
          <p className="min-w-0 flex-1 text-[14px] text-t2">Signed in as <strong className="font-semibold text-t1 [overflow-wrap:anywhere]">{email}</strong></p>
          <button type="button" onClick={() => ask({ about: 'signOut' })} className="pill-quiet h-9 px-4 text-[13px]">Sign out…</button>
        </div>
        <Devices known={known} onRemove={device => ask({ about: 'remove', device })} onSignedOut={signedOutElsewhere} notify={notify} />
        <Connections signIns={hasPassword === undefined ? undefined : opened?.signIns} known={known} hasPassword={hasPassword} notify={notify} />
        {hasPassword !== undefined && (settingPassword
          ? (
            <SignInForm known={known} first="set" either={false} label="Sign in" onCancel={() => setSettingPassword(false)} notify={notify}
              onSignedIn={() => { setSettingPassword(false); notify('Password set. Every other device was signed out.', 'ok'); }} />
          )
          : <button type="button" onClick={() => setSettingPassword(true)} className="pill-quiet h-9 self-start px-4 text-[13px]">{hasPassword ? 'Change password…' : 'Add a password…'}</button>)}
        {deleting
          ? (
            <div className="flex flex-col gap-2">
              <p className="text-[13px] text-t2">Before your account is deleted, sign in once more, so that nobody else at this computer can delete it.</p>
              <SignInForm known={known} first={hasPassword ? 'password' : 'code'} either={hasPassword === undefined} label="Delete account" onSignedIn={deleteIt} onCancel={() => setDeleting(false)} notify={notify} />
            </div>
          )
          : <button type="button" onClick={() => ask({ about: 'delete' })} className="pill-quiet h-9 self-start px-4 text-[13px] text-rose-t">Delete account…</button>}
      </>
    );
  }

  return (
    <div className="flex flex-col gap-3">
      <div className="label-caps">Account</div>
      {body}
      {question?.about === 'signOut' && (
        <ConfirmDialog small tone="brand" busy={busy} title="Sign out on this computer?" confirmLabel="Sign out" onCancel={() => ask()} onConfirm={() => void carryOut(signOut)}>
          <p>Your photos, backups and settings stay as they are. Sign in again whenever you like, as you did before.</p>
        </ConfirmDialog>
      )}
      {question?.about === 'remove' && (
        <ConfirmDialog small tone="brand" busy={busy} title={`Sign out ${question.device.name}?`} confirmLabel="Sign out" onCancel={() => ask()} onConfirm={() => void carryOut(() => remove(question.device))}>
          <p>That {question.device.kind} is signed out of your account. Nothing on it is deleted.</p>
        </ConfirmDialog>
      )}
      {question?.about === 'delete' && (
        <ConfirmDialog busy={busy} title="Delete your Trovolve account?" confirmLabel="Delete account" onCancel={() => ask()} onConfirm={() => void carryOut(deleteIt)}
          note="A subscription is not cancelled by this. Cancel it in the App Store or Google Play, where you bought it.">
          <p>The account of <strong className="font-semibold text-t1 [overflow-wrap:anywhere]">{email}</strong> is deleted for good, and every device is signed out.</p>
          <p>Your photos and backups are not touched.</p>
        </ConfirmDialog>
      )}
    </div>
  );
}
