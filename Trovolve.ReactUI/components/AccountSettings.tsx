import React, { useEffect, useEffectEvent, useId, useRef, useState } from 'react';
import { deleteAccount, refreshAccount, removeAccountDevice, sendAccountCode, signInToAccount, signOutOfAccount, useAccount, useAccountDevices } from '../lib/apiClient';
import type { AccountDeviceDto } from '../types';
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

interface CodeFormProps {
  /** The account's own address when signing in again, which cannot be another. */
  readonly known?: string;
  /** What the button under the code says, and does. */
  readonly label: string;
  /** Once signed in with the code. */
  onSignedIn(email: string): Promise<void> | void;
  onCancel?(): void;
  notify(message: string, kind: ToastKind): void;
}

/** Signing in with an emailed code: the address, then the code that was sent to it. */
function CodeForm({ known, label, onSignedIn, onCancel, notify }: CodeFormProps) {
  const [email, setEmail] = useState(known ?? '');
  const [sent, setSent] = useState(false);
  const [busy, setBusy] = useState(false);
  const typed = useRef<HTMLInputElement>(null);

  async function doing(work: () => Promise<void>) {
    setBusy(true);
    try { await work(); } catch (e) { notify(said(e), 'error'); } finally { setBusy(false); }
  }
  const send = () => doing(async () => { await sendAccountCode(email); setSent(true); });
  const signIn = () => doing(async () => { await onSignedIn((await signInToAccount(email, typed.current!.value)).email!); });

  if (!sent) {
    return (
      <form noValidate className="flex flex-col gap-2.5" onSubmit={e => { e.preventDefault(); void send(); }}>
        {known === undefined
          ? <label className="flex flex-col gap-1 text-[13px] text-t2">Email address<input type="email" autoComplete="email" value={email} onChange={e => setEmail(e.target.value)} className={field} /></label>
          : <p className="text-[13px] text-t2">We email a code to <strong className="font-semibold text-t1 [overflow-wrap:anywhere]">{known}</strong>.</p>}
        <div className="flex flex-wrap gap-2.5">
          <button type="submit" disabled={busy} className="pill-brand h-10 px-5 text-[14px]">Email me a code</button>
          {onCancel && <button type="button" onClick={onCancel} className="pill-quiet h-10 px-4 text-[14px]">Cancel</button>}
        </div>
      </form>
    );
  }
  return (
    <form noValidate className="flex flex-col gap-2.5" onSubmit={e => { e.preventDefault(); void signIn(); }}>
      <p role="status" className="text-[13px] text-t2">Check <strong className="font-semibold text-t1 [overflow-wrap:anywhere]">{email.trim()}</strong> for an email from Trovolve. The code in it works once, for 5 minutes.</p>
      <label className="flex flex-col gap-1 text-[13px] text-t2">
        Code
        {/* The person is on the way back from their email with the code, so the field takes the keyboard at once. */}
        {/* eslint-disable-next-line jsx-a11y/no-autofocus */}
        <input ref={typed} autoFocus inputMode="numeric" autoComplete="one-time-code" maxLength={12} className={`${field} font-mono tracking-[0.2em]`} />
      </label>
      <div className="flex flex-wrap gap-2.5">
        <button type="submit" disabled={busy} className={`${label === 'Sign in' ? 'pill-brand' : 'pill-rose'} h-10 px-5 text-[14px]`}>{label}</button>
        <button type="button" disabled={busy} onClick={() => void send().then(() => { typed.current!.value = ''; typed.current!.focus(); })} className="pill-quiet h-10 px-4 text-[14px]">Email another code</button>
        {onCancel
          ? <button type="button" onClick={onCancel} className="pill-quiet h-10 px-4 text-[14px]">Cancel</button>
          : <button type="button" onClick={() => setSent(false)} className="pill-quiet h-10 px-4 text-[14px]">Use another address</button>}
      </div>
    </form>
  );
}

/** The devices the account is signed in on, each but this one with Remove. */
function Devices({ email, onRemove, onSignedOut, notify }: { readonly email: string; onRemove(device: AccountDeviceDto): void; onSignedOut(): void; notify(message: string, kind: ToastKind): void }) {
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
      ? <CodeForm known={email} label="Sign in" onSignedIn={() => setAgain(false)} onCancel={() => setAgain(false)} notify={notify} />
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

/** Account, in Settings on a computer: signing in with an emailed code, the devices signed in, signing out and deleting the account. Nothing where there are no accounts. */
export function AccountSettings({ notify, onAsking }: Props) {
  const account = useAccount().data;
  const [question, setQuestion] = useState<Question>();
  const [busy, setBusy] = useState(false);
  // Deleting was confirmed, and waits for the person to sign in again.
  const [deleting, setDeleting] = useState(false);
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
        <CodeForm label="Sign in" notify={notify} onSignedIn={now => notify(`Signed in as ${now}.`, 'ok')} />
      </>
    );
  } else {
    body = (
      <>
        <div className="flex flex-wrap items-center gap-3">
          <p className="min-w-0 flex-1 text-[14px] text-t2">Signed in as <strong className="font-semibold text-t1 [overflow-wrap:anywhere]">{email}</strong></p>
          <button type="button" onClick={() => ask({ about: 'signOut' })} className="pill-quiet h-9 px-4 text-[13px]">Sign out…</button>
        </div>
        <Devices email={email} onRemove={device => ask({ about: 'remove', device })} onSignedOut={signedOutElsewhere} notify={notify} />
        {deleting
          ? (
            <div className="flex flex-col gap-2">
              <p className="text-[13px] text-t2">Before your account is deleted, sign in once more, so that nobody else at this computer can delete it.</p>
              <CodeForm known={email} label="Delete account" onSignedIn={deleteIt} onCancel={() => setDeleting(false)} notify={notify} />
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
          <p>Your photos, backups and settings stay as they are. To sign in again, you need a new code.</p>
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
