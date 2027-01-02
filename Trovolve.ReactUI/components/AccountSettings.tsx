import React, { useContext, useEffect, useEffectEvent, useId, useRef, useState } from 'react';
import { accountEndingTold, cancelBrowserSignIn, checkAccount, connectedByBrowser, connectInBrowser, deleteAccount, leaveFullAccount, makeAccountRoom, refreshAccount, removeAccountDevice, sendAccountCode, sendPasswordCode, setAccountPassword, signedInByBrowser, signInToAccount, signInWithPassword, signOutOfAccount, startBrowserSignIn, useAccount, useAccountDevices, useBrowserSignIn, usePlan } from '../lib/apiClient';
import { PhoneContext, useDevice } from '../lib/phone';
import { planLine, planTitle, theStore } from '../lib/plan';
import { lastSignInWay, rememberSignInWay, type AddressWay } from '../lib/signInWay';
import type { AccountBrowserDto, AccountDeviceDto, AccountDto, AccountProvider, AccountSignInDto } from '../types';
import { AppleLogo, GoogleLogo } from './AccountLogos';
import { ConfirmDialog } from './ConfirmDialog';
import { ConfirmSheet } from './phone/Sheet';
import type { ToastKind } from './Toaster';

interface Props {
  /** Says what happened, as every message is said. */
  notify(message: string, kind: ToastKind): void;
  /** A question is up over the window or the phone's screen, which leaves Escape to it. */
  onAsking(asking: boolean): void;
}

type Question = { readonly about: 'signOut' | 'delete' } | { readonly about: 'remove'; readonly device: AccountDeviceDto };

const said = (e: unknown) => (e instanceof Error ? e.message : String(e));
const KINDS: Record<AccountDeviceDto['kind'], string> = { phone: 'Phone', tablet: 'Tablet', computer: 'Computer' };
const seen = (at: string) => new Date(at).toLocaleDateString(undefined, { day: 'numeric', month: 'short', year: 'numeric' });

/** How the account's parts look: the classes of a computer's window, or of a phone's screen. */
interface Look {
  /** What this is, as it is named in a sentence: "computer", "iPhone", "tablet". */
  readonly device: string;
  /** Drawn on a phone or tablet, whose service opens Google's and Apple's pages by itself. */
  readonly phone: boolean;
  readonly field: string;
  /** The button a form is for, and the same when it deletes. */
  readonly main: string;
  readonly danger: string;
  /** A button beside or under it. */
  readonly quiet: string;
  /** Another way to go on, of several. */
  readonly other: string;
  /** What stands by itself, or at the end of a line or a row. */
  readonly single: string;
  /** What stands by itself and leads to deleting. */
  readonly remove: string;
  readonly inLine: string;
  readonly inRow: string;
  readonly actions: string;
  readonly providers: string;
  readonly heading: string;
  readonly list: string;
  readonly name: string;
  readonly small: string;
  readonly text: string;
}

const ON_A_COMPUTER: Look = {
  device: 'computer', phone: false,
  field: 'h-11 w-full rounded-lg border border-line bg-s1 px-3 text-[15px] text-t1',
  main: 'pill-brand h-10 px-5 text-[14px]', danger: 'pill-rose h-10 px-5 text-[14px]', quiet: 'pill-quiet h-10 px-4 text-[14px]', other: 'pill-quiet h-10 px-4 text-[14px]',
  single: 'pill-quiet h-9 self-start px-4 text-[13px]', remove: 'pill-quiet h-9 self-start px-4 text-[13px] text-rose-t', inLine: 'pill-quiet h-9 px-4 text-[13px]', inRow: 'pill-quiet h-8 shrink-0 px-3 text-[13px]',
  actions: 'flex flex-wrap gap-2.5', providers: 'mt-1 flex flex-wrap gap-2.5 border-t border-line pt-3.5',
  heading: 'text-[14px] font-medium', list: 'flex flex-col divide-y divide-line rounded-xl border border-line', name: 'text-[14.5px] font-medium', small: 'text-[12.5px] text-t2', text: 'text-[13px] text-t2',
};
const wide = 'flex h-[var(--btn-h)] w-full items-center justify-center rounded-full px-5 text-[length:var(--btn-fs)] font-[number:var(--btn-fw)] transition disabled:opacity-40';
const pill = 'h-9 shrink-0 rounded-full bg-btn2-bg px-4 text-[14px] font-semibold text-btn2-fg disabled:opacity-40';
const ON_A_PHONE: Omit<Look, 'device'> = {
  phone: true,
  field: 'h-12 w-full min-w-0 rounded-cell bg-cell px-4 text-[length:var(--fs-body)] text-t1',
  main: `${wide} bg-acc text-on-acc`, danger: `${wide} bg-danger text-on-danger`, quiet: `${wide} bg-btn2-bg text-btn2-fg`, other: 'h-11 w-full rounded-full px-5 text-[15px] font-semibold text-acc disabled:opacity-40',
  single: `${wide} bg-btn2-bg text-btn2-fg`, remove: `${wide} bg-cell text-danger-t`, inLine: pill, inRow: pill,
  actions: 'flex flex-col gap-2', providers: 'mt-1 flex flex-col gap-2 border-t border-sep pt-4',
  heading: 'px-1 text-[15px] font-semibold', list: 'flex flex-col divide-y divide-sep rounded-cell bg-cell', name: 'text-[16px]', small: 'text-[13px] text-t2', text: 'text-[14px] leading-[1.45] text-t2',
};

/**
 * Says once that this device was signed out of the account elsewhere, wherever the person is: the service learns it as it
 * asks for the plan or the devices, and says so until it is told that the person knows. It is asked as the person comes
 * back to Trovolve too, so that they need not wait for the next time.
 * @param device What this is, as a sentence names it: "computer", "iPhone", "tablet".
 */
export function useAccountEnding(device: string, notify: Props['notify']) {
  const account = useAccount().data, ended = account?.endedElsewhere ?? false, signedIn = !!account?.email;
  const told = useRef(false);
  const say = useEffectEvent(() => {
    notify(`This ${device} was signed out of your account. The account was deleted, its password was changed, or this ${device} was removed on another device.`, 'ok');
    // Should the service not hear it, it is said again after a reload, which does no harm.
    accountEndingTold().catch(e => notify(said(e), 'error'));
  });
  useEffect(() => {
    // Once only, though React runs an effect twice in development.
    if (ended && !told.current) say();
    told.current = ended;
  }, [ended]);
  useEffect(() => {
    if (!signedIn) return;
    // Nobody asked for it, so nothing is said when it fails: it is asked again in a while anyway.
    const back = () => { if (document.visibilityState === 'visible') void checkAccount().catch(() => undefined); };
    window.addEventListener('focus', back);
    document.addEventListener('visibilitychange', back);
    return () => {
      window.removeEventListener('focus', back);
      document.removeEventListener('visibilitychange', back);
    };
  }, [signedIn]);
}

/** How the account looks where it is drawn: in a phone's or tablet's frame, or in a computer's window. */
function useLook(): Look {
  const phone = useContext(PhoneContext) !== null, device = useDevice();
  return phone ? { ...ON_A_PHONE, device } : ON_A_COMPUTER;
}

interface AskProps {
  readonly title: string;
  readonly confirmLabel: string;
  /** What it does cannot be undone. */
  readonly danger?: boolean;
  readonly busy: boolean;
  /** What will happen, a sentence or two a line. */
  readonly lines: readonly React.ReactNode[];
  /** What the person should know besides. */
  readonly note?: string;
  onConfirm(): void;
  onCancel(): void;
}

/** A question, in a sheet on a phone and in a dialog on a computer. */
function Ask({ title, confirmLabel, danger = false, busy, lines, note, onConfirm, onCancel }: AskProps) {
  if (useLook().phone) {
    return <ConfirmSheet title={title} confirmLabel={confirmLabel} kind={danger ? 'danger' : 'primary'} busy={busy} lines={note ? [...lines, note] : lines} onConfirm={onConfirm} onCancel={onCancel} />;
  }
  return (
    <ConfirmDialog small={!danger} tone={danger ? 'rose' : 'brand'} busy={busy} title={title} confirmLabel={confirmLabel} note={note} onCancel={onCancel} onConfirm={onConfirm}>
      {lines.map((line, i) => <p key={i}>{line}</p>)}
    </ConfirmDialog>
  );
}

/** How a person signs in: with an emailed code, with their password, or by setting a password with a code emailed for it. */
type Way = AddressWay | 'set';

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
  const look = useLook();
  const [shown, setShown] = useState(false);
  const id = useId();
  return (
    <div className={`flex flex-col gap-1 ${look.text}`}>
      <label htmlFor={id}>{label}</label>
      <div className="flex gap-2">
        <input id={id} ref={typed} type={shown ? 'text' : 'password'} autoComplete={autoComplete} autoCapitalize="none" spellCheck={false} aria-describedby={rule && `${id}-rule`} className={look.field} />
        <button type="button" onClick={() => setShown(!shown)} aria-label={shown ? 'Hide password' : 'Show password'} className={look.phone ? `${pill} !h-12` : 'pill-quiet h-11 shrink-0 px-4 text-[13px]'}>{shown ? 'Hide' : 'Show'}</button>
      </div>
      {rule && <p id={`${id}-rule`} className={look.small}>{rule}</p>}
    </div>
  );
}

const PROVIDERS = [{ provider: 'google', name: 'Google', Logo: GoogleLogo }, { provider: 'apple', name: 'Apple', Logo: AppleLogo }] as const;

/** Where the person went to sign in, and with whom. */
interface Away {
  readonly name: string;
  /** Their page, to open again; null on a phone, whose service opens it. */
  readonly url: string | null;
}

/** Opens a tab for the page begun with, if there is one to go to. */
async function inATab(begin: () => Promise<AccountBrowserDto>): Promise<AccountBrowserDto> {
  // Opened as the button is pressed, or the browser would take it for a pop-up; sent on once its address is known.
  const tab = window.open('', '_blank');
  let url: string | null = null;
  try {
    const begun = await begin();
    url = begun.url;
    if (tab && url) { tab.opener = null; tab.location.replace(url); }
    return begun;
  } finally {
    if (!url) tab?.close();
  }
}

interface SigningInElsewhereProps extends Away {
  /** The person is back: signed in, or why not. */
  onBack(problem: string | null): void;
  /** The person closed the phone's page, which needs no word. */
  onClosed(): void;
  onCancel(): void;
}

/** While the person signs in with Google or Apple in another tab, or on the phone's own page for it. A tab may be closed there without a word, so this always offers it again. */
function SigningInElsewhere({ name, url, onBack, onClosed, onCancel }: SigningInElsewhereProps) {
  const look = useLook();
  const at = useBrowserSignIn().data;
  const state = at?.state ?? 'waiting', problem = at?.problem ?? null;
  const over = useEffectEvent(() => (state === 'closed' ? onClosed() : onBack(problem)));
  useEffect(() => { if (state !== 'waiting') over(); }, [state, problem]);
  return (
    <div className="flex flex-col gap-2.5">
      <p role="status" className={look.text}>
        {url === null ? `Sign in with ${name} on the page that opened.`
          : <>Sign in with {name} in the tab that opened, then come back here. If no tab opened, or you closed it, <a href={url} target="_blank" rel="noopener noreferrer" className="font-medium text-t1 underline">open {name}&rsquo;s page</a>.</>}
      </p>
      <div><button type="button" onClick={onCancel} className={look.quiet}>Cancel</button></div>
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
  /** Once signed in, and whether that set a password; not when the account has no room for this device, which it then says itself. */
  onSignedIn(email: string, passwordSet: boolean): Promise<void> | void;
  onCancel?(): void;
  notify(message: string, kind: ToastKind): void;
}

/** Signing in: with Google or Apple in the browser, or the address, then its password, or the code that was sent to it, with a password to set where one was asked for. */
function SignInForm({ known, first, either, label, onSignedIn, onCancel, notify }: SignInFormProps) {
  const look = useLook();
  const [way, setWay] = useState(first);
  const [email, setEmail] = useState(known ?? '');
  const [sent, setSent] = useState(false);
  const [busy, setBusy] = useState(false);
  const [away, setAway] = useState<Away>();
  const code = useRef<HTMLInputElement>(null);
  const password = useRef<HTMLInputElement>(null);
  const setting = way === 'set';
  // The service never says whether an address has a password, or anybody could ask who has an account: only its email does.
  const mayHavePassword = either && !setting;

  async function doing(work: () => Promise<void>) {
    setBusy(true);
    try { await work(); } catch (e) { notify(said(e), 'error'); } finally { setBusy(false); }
  }
  const send = () => doing(async () => { await (setting ? sendPasswordCode : sendAccountCode)(email); setSent(true); });
  const signIn = () => doing(async () => {
    const account = way === 'password' ? await signInWithPassword(email, password.current!.value)
      : setting ? await setAccountPassword(email, code.current!.value, password.current!.value)
        : await signInToAccount(email, code.current!.value);
    // An account whose password was just set is sent no more codes.
    rememberSignInWay(way === 'code' ? 'code' : 'password');
    await signedIn(account, setting);
  });
  const signedIn = async ({ email: now }: AccountDto, passwordSet: boolean) => { if (now) await onSignedIn(now, passwordSet); };

  const goTo = (provider: AccountProvider, name: string) => doing(async () => {
    const begin = () => startBrowserSignIn(provider);
    setAway({ name, url: (await (look.phone ? begin() : inATab(begin))).url });
  });
  const back = (problem: string | null) => {
    setAway(undefined);
    if (problem === null) void doing(async () => signedIn(await signedInByBrowser(), false));
    else notify(problem, 'error');
  };

  const main = label === 'Delete account' ? look.danger : look.main;
  const { quiet, other } = look;
  const cancel = onCancel && <button type="button" onClick={onCancel} className={quiet}>Cancel</button>;
  const address = <strong className="font-semibold text-t1 [overflow-wrap:anywhere]">{email.trim()}</strong>;
  const addressField = known === undefined
    && <label className={`flex flex-col gap-1 ${look.text}`}>Email address<input type="email" autoComplete="email" value={email} onChange={e => setEmail(e.target.value)} className={look.field} /></label>;

  // Deleting and connecting ask for more than a browser that may already be signed in to Google or Apple by itself.
  const browser = !setting && label === 'Sign in' && (
    <div role="group" aria-label="Other ways to sign in" className={look.providers}>
      {PROVIDERS.map(({ provider, name, Logo }) => (
        <button key={provider} type="button" disabled={busy} onClick={() => void goTo(provider, name)} className={`${quiet} ${look.phone ? '' : 'inline-flex items-center'} gap-2`}><Logo />Continue with {name}</button>
      ))}
    </div>
  );

  if (away) {
    return <SigningInElsewhere {...away} onBack={back} onClosed={() => setAway(undefined)} onCancel={() => { setAway(undefined); void doing(cancelBrowserSignIn); }} />;
  }
  if (way === 'password') {
    return (
      <form noValidate className="flex flex-col gap-2.5" onSubmit={e => { e.preventDefault(); void signIn(); }}>
        {addressField || <p className={look.text}>Type the password of {address}.</p>}
        <PasswordField label="Password" autoComplete="current-password" typed={password} />
        <div className={look.actions}>
          <button type="submit" disabled={busy} className={main}>{label}</button>
          <button type="button" disabled={busy} onClick={() => setWay('set')} className={other}>Forgot password</button>
          {known === undefined && <button type="button" disabled={busy} onClick={() => setWay('set')} className={other}>Create an account</button>}
          {either && <button type="button" disabled={busy} onClick={() => setWay('code')} className={other}>Use an emailed code</button>}
          {cancel}
        </div>
        {browser}
      </form>
    );
  }
  if (!sent) {
    return (
      <form noValidate className="flex flex-col gap-2.5" onSubmit={e => { e.preventDefault(); void send(); }}>
        {addressField || <p className={look.text}>We email a code to {address}.</p>}
        {setting && <p className={look.text}>With the code, you set a password. From then on you sign in with the password, not with emailed codes, and every other device signed in to your account is signed out.</p>}
        <div className={look.actions}>
          <button type="submit" disabled={busy} className={look.main}>Email me a code</button>
          {either && <button type="button" disabled={busy} onClick={() => setWay('password')} className={other}>{setting ? 'Back' : 'Use a password'}</button>}
          {cancel}
        </div>
        {browser}
      </form>
    );
  }
  return (
    <form noValidate className="flex flex-col gap-2.5" onSubmit={e => { e.preventDefault(); void signIn(); }}>
      <p role="status" className={look.text}>Check {address} for an email from Trovolve. The code in it works once, for 5 minutes. If none has come after a minute, look in your junk mail, or ask for another code.{mayHavePassword && ' If your account has a password, the email says so: sign in with that instead.'}</p>
      <label className={`flex flex-col gap-1 ${look.text}`}>
        Code
        {/* The person is on the way back from their email with the code, so the field takes the keyboard at once. */}
        {/* eslint-disable-next-line jsx-a11y/no-autofocus */}
        <input ref={code} autoFocus inputMode="numeric" autoComplete="one-time-code" maxLength={12} className={`${look.field} font-mono tracking-[0.2em]`} />
      </label>
      {setting && (
        <>
          {/* Tells a password manager whose password this is. */}
          <input type="text" autoComplete="username" value={email.trim()} readOnly hidden />
          <PasswordField label="New password" autoComplete="new-password" typed={password} rule="At least 10 characters, with a capital letter, a number and a special character such as ! or ?." />
        </>
      )}
      <div className={look.actions}>
        <button type="submit" disabled={busy} className={main}>{setting && label === 'Sign in' ? 'Set password' : label}</button>
        <button type="button" disabled={busy} onClick={() => void send().then(() => { code.current!.value = ''; code.current!.focus(); })} className={other}>Email another code</button>
        {mayHavePassword && <button type="button" disabled={busy} onClick={() => { setSent(false); setWay('password'); }} className={other}>Use a password</button>}
        {cancel || <button type="button" onClick={() => setSent(false)} className={other}>Use another address</button>}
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
  const look = useLook();
  const heading = useId();
  const [busy, setBusy] = useState(false);
  const [away, setAway] = useState<Away>();
  // Which was pressed, while the person signs in here again first.
  const [proving, setProving] = useState<(typeof PROVIDERS)[number]>();

  async function connect(to: (typeof PROVIDERS)[number]) {
    setBusy(true);
    try {
      const begin = () => connectInBrowser(to.provider);
      const { state, url } = await (look.phone ? begin() : inATab(begin));
      const again = state === 'signInAgain';
      setProving(again ? to : undefined);
      setAway(again ? undefined : { name: to.name, url });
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
    return <SigningInElsewhere {...away} onBack={back} onClosed={() => setAway(undefined)} onCancel={() => { setAway(undefined); void cancelBrowserSignIn().catch(e => notify(said(e), 'error')); }} />;
  }
  if (proving) {
    return (
      <div className="flex flex-col gap-2">
        <p className={look.text}>Before {proving.name} is connected, sign in once more, so that nobody else {look.phone ? `holding this ${look.device}` : 'at this computer'} can add a way into your account.</p>
        <SignInForm known={known} first={hasPassword ? 'password' : 'code'} either={hasPassword === undefined} label={`Connect ${proving.name}`} onSignedIn={() => connect(proving)} onCancel={() => setProving(undefined)} notify={notify} />
      </div>
    );
  }
  if (!signIns) return null;
  return (
    <div className="flex flex-col gap-2">
      <h3 id={heading} className={look.heading}>Google and Apple</h3>
      <ul aria-labelledby={heading} className={look.list}>
        {PROVIDERS.map(to => {
          const addresses = signIns.filter(s => s[to.provider]).map(s => s.email);
          return (
            <li key={to.provider} className="flex min-h-[54px] items-center gap-3 px-4 py-2">
              <to.Logo />
              <span className="flex min-w-0 flex-1 flex-col">
                <span className={look.name}>{to.name}</span>
                <span className={`${look.small} [overflow-wrap:anywhere]`}>{addresses.length > 0 ? `Connected · ${addresses.join(', ')}` : 'Not connected'}</span>
              </span>
              {addresses.length === 0 && <button type="button" disabled={busy} onClick={() => void connect(to)} className={look.inRow}>Connect {to.name}</button>}
            </li>
          );
        })}
      </ul>
      <p className={look.small}>Once connected, it opens this account even if its email address is another. If it has a Trovolve account of its own, the two become one, and the devices signed in to that one are signed out.</p>
    </div>
  );
}

/** The devices the account is signed in on, each but this one with Remove. */
function Devices({ known, onRemove, onSignedOut, notify }: { readonly known: string; onRemove(device: AccountDeviceDto): void; onSignedOut(): void; notify(message: string, kind: ToastKind): void }) {
  const look = useLook();
  const { data, error, mutate } = useAccountDevices(true);
  const [again, setAgain] = useState(false);
  const heading = useId();
  // Asking for the devices may be how this one learns that it was signed out elsewhere; useAccountEnding then says so.
  const signedOut = useEffectEvent(onSignedOut);
  const state = data?.state;
  useEffect(() => { if (state === 'signedOut') signedOut(); }, [state]);

  let body: React.ReactNode;
  if (error) {
    body = (
      <div className="flex flex-wrap items-center gap-3">
        <p className={`min-w-0 flex-1 ${look.text}`}>{said(error)}</p>
        <button type="button" onClick={() => void mutate()} className={look.inLine}>Try again</button>
      </div>
    );
  } else if (data?.state === 'signInAgain') {
    body = again
      ? <SignInForm known={known} first={data.hasPassword ? 'password' : 'code'} either={false} label="Sign in" onSignedIn={() => setAgain(false)} onCancel={() => setAgain(false)} notify={notify} />
      : (
        <div className="flex flex-wrap items-center gap-3">
          <p className={`min-w-0 flex-1 ${look.text}`}>It is more than a week since you signed in here. Sign in again to see your devices.</p>
          <button type="button" onClick={() => setAgain(true)} className={look.inLine}>Sign in again</button>
        </div>
      );
  } else if (data?.state !== 'done') {
    body = <p role="status" className={look.text}>Finding your devices…</p>;
  } else {
    body = (
      <ul aria-labelledby={heading} className={look.list}>
        {data.devices.map(d => (
          <li key={d.id} className="flex min-h-[54px] items-center gap-3 px-4 py-2">
            <span className="flex min-w-0 flex-1 flex-col">
              <span className={`${look.name} [overflow-wrap:anywhere]`}>{d.name}</span>
              <span className={look.small}>{KINDS[d.kind]} · {d.thisOne ? `This ${look.device}` : `Last used ${seen(d.seenAt)}`}</span>
            </span>
            {!d.thisOne && <button type="button" aria-label={`Remove ${d.name}`} onClick={() => onRemove(d)} className={look.inRow}>Remove</button>}
          </li>
        ))}
      </ul>
    );
  }
  return <div className="flex flex-col gap-2"><h3 id={heading} className={look.heading}>Signed in on</h3>{body}</div>;
}

/** The account is signed in on as many phones and tablets as it may be: the person, who has proved who they are, chooses which is signed out for this one, or leaves it. */
function NoRoom({ devices, notify }: { readonly devices: readonly AccountDeviceDto[]; notify(message: string, kind: ToastKind): void }) {
  const look = useLook();
  const heading = useId();
  const [busy, setBusy] = useState(false);
  async function doing(work: () => Promise<void>) {
    setBusy(true);
    // Whatever went wrong, the service knows whether the choice is still to be made.
    try { await work(); } catch (e) { notify(said(e), 'error'); await refreshAccount(); } finally { setBusy(false); }
  }
  const instead = (d: AccountDeviceDto) => doing(async () => {
    const { email } = await makeAccountRoom(d.id);
    if (email) notify(`Signed out ${d.name}. Signed in as ${email}.`, 'ok');
  });
  return (
    <div className="flex flex-col gap-2.5">
      <h3 id={heading} className={look.heading}>Choose what to sign out</h3>
      <p className={look.text}>Your account is signed in on {devices.length} phones and tablets, the most it can be. Sign one of them out, and this {look.device} is signed in instead. Nothing on it is deleted.</p>
      <ul aria-labelledby={heading} className={look.list}>
        {devices.map(d => (
          <li key={d.id} className="flex min-h-[54px] items-center gap-3 px-4 py-2">
            <span className="flex min-w-0 flex-1 flex-col">
              <span className={`${look.name} [overflow-wrap:anywhere]`}>{d.name}</span>
              <span className={look.small}>{KINDS[d.kind]} · Last used {seen(d.seenAt)}</span>
            </span>
            <button type="button" disabled={busy} aria-label={`Sign out ${d.name}`} onClick={() => void instead(d)} className={look.inRow}>Sign out</button>
          </li>
        ))}
      </ul>
      <div><button type="button" disabled={busy} onClick={() => void doing(leaveFullAccount)} className={look.quiet}>Cancel</button></div>
    </div>
  );
}

/** Account, in a computer's Settings and on a phone's Account screen: signing in with an emailed code, a password, Google or Apple, connecting those two, the devices signed in, signing out and deleting the account. Nothing where there are no accounts. */
export function AccountSettings({ notify, onAsking }: Props) {
  const look = useLook();
  const account = useAccount().data;
  const plan = usePlan().data;
  const opened = useAccountDevices(Boolean(account?.email)).data;
  const hasPassword = opened?.hasPassword ?? undefined;
  const [question, setQuestion] = useState<Question>();
  const [busy, setBusy] = useState(false);
  // Deleting was confirmed, and waits for the person to sign in again.
  const [deleting, setDeleting] = useState(false);
  const [settingPassword, setSettingPassword] = useState(false);
  if (!account?.available) return null;
  const { email } = account;
  // One a paired phone gave this computer is not the account's.
  const own = plan && !plan.sharedBy ? plan : undefined;
  const pro = own !== undefined && own.tier !== 'free';

  function ask(next?: Question) {
    setQuestion(next);
    onAsking(next !== undefined);
  }

  async function carryOut(work: () => Promise<void>) {
    setBusy(true);
    try { await work(); } catch (e) { notify(said(e), 'error'); } finally { setBusy(false); ask(); }
  }
  async function signOut() {
    const told = await signOutOfAccount();
    notify(told ? 'Signed out.' : `Signed out here. Trovolve could not reach your account, which lists this ${look.device} until you remove it there.`, 'ok');
  }
  async function remove(device: AccountDeviceDto) {
    if (await removeAccountDevice(device.id) === 'done') notify(`Signed out ${device.name}.`, 'ok');
  }
  async function deleteIt() {
    const { state, appleLeft } = await deleteAccount();
    setDeleting(state === 'signInAgain');
    if (state === 'done') {
      // The password went with the account, and a new one starts with a code.
      rememberSignInWay('code');
      notify(`Your Trovolve account was deleted.${appleLeft ? ' Apple still lists Trovolve among the apps you sign in to. To remove it, open Settings on your iPhone or iPad, tap your name, then Sign in with Apple.' : ''}`, 'ok');
    }
    if (state === 'signedOut') await refreshAccount();
  }

  let body: React.ReactNode;
  if (account.full) body = <NoRoom devices={account.full} notify={notify} />;
  else if (!email) {
    body = (
      <>
        <p className={look.text}>The free plan needs no account. Every other plan does, so that it can follow you to your other devices. If you have no account, signing in makes one; you must be at least 13.</p>
        <SignInForm first={lastSignInWay()} either label="Sign in" notify={notify} onSignedIn={(now, passwordSet) => notify(`${passwordSet ? 'Password set. ' : ''}Signed in as ${now}.`, 'ok')} />
      </>
    );
  } else {
    // The password may be another connected sign-in's: it goes with that address, and the account is sent no codes.
    const withPassword = (opened?.signIns ?? []).filter(s => s.password).map(s => s.email);
    const known = withPassword.length === 0 || withPassword.includes(email) ? email : withPassword[0];
    body = (
      <>
        <div className="flex flex-wrap items-center gap-3">
          <p className={`min-w-0 flex-1 text-t2 ${look.phone ? 'text-[15px]' : 'text-[14px]'}`}>Signed in as <strong className="font-semibold text-t1 [overflow-wrap:anywhere]">{email}</strong></p>
          <button type="button" onClick={() => ask({ about: 'signOut' })} className={look.inLine}>Sign out…</button>
        </div>
        {own && (
          <div className="flex flex-col gap-0.5">
            <p className={look.name}>{planTitle(own)}</p>
            <p className={look.small}>{pro ? `${planLine(own, new Date())}${own.boughtIn ? ` · bought in ${theStore(own.boughtIn)}` : ''}` : 'This account has no plan. Plans are bought in Trovolve on a phone or tablet.'}</p>
          </div>
        )}
        <Devices known={known} onRemove={device => ask({ about: 'remove', device })} onSignedOut={() => void refreshAccount()} notify={notify} />
        <Connections signIns={hasPassword === undefined ? undefined : opened?.signIns} known={known} hasPassword={hasPassword} notify={notify} />
        {hasPassword !== undefined && (settingPassword
          ? (
            <SignInForm known={known} first="set" either={false} label="Sign in" onCancel={() => setSettingPassword(false)} notify={notify}
              onSignedIn={() => { setSettingPassword(false); notify('Password set. Every other device was signed out.', 'ok'); }} />
          )
          : <button type="button" onClick={() => setSettingPassword(true)} className={look.single}>{hasPassword ? 'Change password…' : 'Add a password…'}</button>)}
        {deleting
          ? (
            <div className="flex flex-col gap-2">
              <p className={look.text}>Before your account is deleted, sign in once more, so that nobody else {look.phone ? `holding this ${look.device}` : 'at this computer'} can delete it.</p>
              <SignInForm known={known} first={hasPassword ? 'password' : 'code'} either={hasPassword === undefined} label="Delete account" onSignedIn={deleteIt} onCancel={() => setDeleting(false)} notify={notify} />
            </div>
          )
          : <button type="button" onClick={() => ask({ about: 'delete' })} className={look.remove}>Delete account…</button>}
      </>
    );
  }

  return (
    <div className={`flex flex-col ${look.phone ? 'gap-5' : 'gap-3'}`}>
      {/* A phone's screen has its own title. */}
      {!look.phone && <div className="label-caps">Account</div>}
      {body}
      {question?.about === 'signOut' && (
        <Ask title={`Sign out on this ${look.device}?`} confirmLabel="Sign out" busy={busy} onCancel={() => ask()} onConfirm={() => void carryOut(signOut)}
          lines={[
            ...(pro ? [`${planTitle(own)} stops on this ${look.device} until you sign in again.`] : []),
            `Your photos, backups and settings stay as they are${pro && look.phone ? ', and so does what is in Hidden' : ''}. Sign in again whenever you like, as you did before.`,
          ]} />
      )}
      {question?.about === 'remove' && (
        <Ask title={`Sign out ${question.device.name}?`} confirmLabel="Sign out" busy={busy} onCancel={() => ask()} onConfirm={() => void carryOut(() => remove(question.device))}
          lines={[`That ${question.device.kind} is signed out of your account. Nothing on it is deleted.`]} />
      )}
      {question?.about === 'delete' && (
        <Ask danger title="Delete your Trovolve account?" confirmLabel="Delete account" busy={busy} onCancel={() => ask()} onConfirm={() => void carryOut(deleteIt)}
          lines={[<>The account of <strong className="font-semibold text-t1 [overflow-wrap:anywhere]">{email}</strong> is deleted for good, and every device is signed out.</>, 'Your photos and backups are not touched.']}
          note="A subscription is not cancelled by this. Cancel it in the App Store or Google Play, where you bought it." />
      )}
    </div>
  );
}
