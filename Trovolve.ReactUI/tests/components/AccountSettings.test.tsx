import React, { StrictMode, useSyncExternalStore } from 'react';
import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { useAccountEnding } from '../../components/AccountSettings';
import { SettingsWindow } from '../../components/SettingsWindow';
import type { AccountAnswer, AccountDeletedDto, AccountBrowserDto, AccountDeviceDto, AccountDevicesDto, AccountDto, AccountSignInDto, PlanDto } from '../../types';
import { AccountGroup } from '../../components/phone/Account';
import { frame, inFrame } from './phone/frame';
import { deferred } from '../deferred';
import { plan } from '../fixtures';

// The account as the service keeps it, told to the page whenever it changes, as SWR would.
const store = vi.hoisted(() => {
  const listeners = new Set<() => void>();
  const at: { account: unknown; devices: unknown; browser: unknown; hasPassword: boolean; signIns: unknown[] } = { account: undefined, devices: {}, browser: undefined, hasPassword: false, signIns: [] };
  return { at, listeners, subscribe: (l: () => void) => { listeners.add(l); return () => listeners.delete(l); } };
});
const api = vi.hoisted(() => ({
  useAccount: vi.fn(), useAccountDevices: vi.fn(), refreshAccount: vi.fn(), accountEndingTold: vi.fn(), checkAccount: vi.fn(), sendAccountCode: vi.fn(), signInToAccount: vi.fn(),
  sendPasswordCode: vi.fn(), signInWithPassword: vi.fn(), setAccountPassword: vi.fn(),
  startBrowserSignIn: vi.fn(), cancelBrowserSignIn: vi.fn(), signedInByBrowser: vi.fn(), useBrowserSignIn: vi.fn(),
  connectInBrowser: vi.fn(), connectedByBrowser: vi.fn(),
  makeAccountRoom: vi.fn(), leaveFullAccount: vi.fn(),
  signOutOfAccount: vi.fn(), removeAccountDevice: vi.fn(), deleteAccount: vi.fn(), usePlan: vi.fn((): { data?: PlanDto } => ({})),
}));
vi.mock('../../lib/apiClient', async importOriginal => ({ ...(await importOriginal<typeof import('../../lib/apiClient')>()), ...api }));

const pc: AccountDeviceDto = { id: 'pc', kind: 'computer', name: 'Study PC', seenAt: '2026-12-24T10:00:00Z', thisOne: true };
/** What deleting the account comes to. */
const deletion = (state: AccountAnswer, appleLeft = false): AccountDeletedDto => ({ state, appleLeft });
const phone: AccountDeviceDto = { id: 'ph', kind: 'phone', name: "Jo's iPhone", seenAt: '2026-12-20T10:00:00Z', thisOne: false };
const begun: AccountBrowserDto = { state: 'waiting', url: 'https://sign-in.example/x', problem: null };
const signInAgain: AccountBrowserDto = { state: 'signInAgain', url: null, problem: null };
const notify = vi.fn();
const onClose = vi.fn();
const retry = vi.fn();

const accountIs = (email: string | null) => { store.at.account = { available: true, email } satisfies AccountDto; store.listeners.forEach(l => l()); };
const devicesAre = (state: AccountAnswer, ...devices: AccountDeviceDto[]) => { store.at.devices = { data: { state, hasPassword: state === 'signedOut' ? null : store.at.hasPassword, signIns: store.at.signIns as AccountSignInDto[], devices } satisfies AccountDevicesDto, mutate: retry }; store.listeners.forEach(l => l()); };
const signIn = (email: string, ...ways: (keyof AccountSignInDto)[]): AccountSignInDto => ({ email, password: ways.includes('password'), google: ways.includes('google'), apple: ways.includes('apple') });
const devices = () => within(screen.getByRole('list', { name: 'Signed in on' })).getAllByRole('listitem');
const button = (name: string) => screen.getByRole('button', { name });
const press = (name: string) => userEvent.click(button(name));
const settings = () => render(<SettingsWindow settings={{ eraseAskTwice: true, distanceUnit: 'miles', phonesSeen: false, removeLocationWhenSharing: true }} onChange={vi.fn()} notify={notify} onClose={onClose} />);

beforeEach(() => {
  vi.resetAllMocks();
  api.usePlan.mockReturnValue({});
  api.useAccount.mockImplementation(() => ({ data: useSyncExternalStore(store.subscribe, () => store.at.account) }));
  api.useAccountDevices.mockImplementation(() => useSyncExternalStore(store.subscribe, () => store.at.devices));
  for (const signIn of [api.signInToAccount, api.signInWithPassword, api.setAccountPassword]) signIn.mockImplementation(async (email: string) => { accountIs(email); return store.at.account; });
  api.useBrowserSignIn.mockImplementation(() => ({ data: useSyncExternalStore(store.subscribe, () => store.at.browser) }));
  api.startBrowserSignIn.mockImplementation(async () => { store.at.browser = undefined; return begun; });
  api.cancelBrowserSignIn.mockResolvedValue(undefined);
  store.at.hasPassword = false;
  store.at.signIns = [];
  store.at.account = { available: true, email: null };
  devicesAre('done', pc, phone);
});

describe('Account in Settings', () => {
  it('is not there before the service has said, nor where there are no accounts', () => {
    store.at.account = undefined;
    const { rerender } = settings();
    expect(screen.queryByText('Account')).toBeNull();
    act(() => { store.at.account = { available: false, email: null }; store.listeners.forEach(l => l()); });
    rerender(<div />);
    settings();
    expect(screen.queryByText('Account')).toBeNull();
  });

  it('signs in with an emailed code', async () => {
    settings();
    await userEvent.type(screen.getByLabelText('Email address'), 'jo@example.com');
    await press('Email me a code');
    expect(api.sendAccountCode).toHaveBeenCalledWith('jo@example.com');
    expect(screen.getByRole('status')).toHaveTextContent('Check jo@example.com for an email from Trovolve. The code in it works once, for 5 minutes. If none has come after a minute, look in your junk mail, or ask for another code. If your account has a password, the email says so: sign in with that instead.');
    expect(screen.getByLabelText('Code')).toHaveFocus();
    await userEvent.type(screen.getByLabelText('Code'), '123456{Enter}');
    expect(api.signInToAccount).toHaveBeenCalledWith('jo@example.com', '123456');
    await waitFor(() => expect(notify).toHaveBeenCalledWith('Signed in as jo@example.com.', 'ok'));
    expect(screen.getByText('jo@example.com')).toBeInTheDocument();
  });

  it('says what went wrong, sends another code, and goes back to another address', async () => {
    api.sendAccountCode.mockRejectedValueOnce(new Error('Type a whole email address, such as name@example.com.'));
    settings();
    await userEvent.type(screen.getByLabelText('Email address'), 'jo');
    await press('Email me a code');
    expect(notify).toHaveBeenCalledWith('Type a whole email address, such as name@example.com.', 'error');
    await press('Email me a code');
    api.signInToAccount.mockRejectedValueOnce('That is not the code.');
    await userEvent.type(screen.getByLabelText('Code'), '111111');
    await press('Sign in');
    expect(notify).toHaveBeenLastCalledWith('That is not the code.', 'error');
    await press('Email another code');
    expect(api.sendAccountCode).toHaveBeenCalledTimes(3);
    await waitFor(() => expect(screen.getByLabelText('Code')).toHaveValue(''));
    await press('Use another address');
    expect(screen.getByLabelText('Email address')).toHaveValue('jo');
  });

  it('signs in with a password, hidden until asked for', async () => {
    settings();
    await userEvent.type(screen.getByLabelText('Email address'), 'jo@example.com');
    await press('Use a password');
    expect(screen.getByLabelText('Email address')).toHaveValue('jo@example.com');
    await userEvent.type(screen.getByLabelText('Password'), 'long enough');
    expect(screen.getByLabelText('Password')).toHaveAttribute('type', 'password');
    await press('Show password');
    expect(screen.getByLabelText('Password')).toHaveAttribute('type', 'text');
    await press('Hide password');
    expect(screen.getByLabelText('Password')).toHaveAttribute('type', 'password');
    await press('Sign in');
    expect(api.signInWithPassword).toHaveBeenCalledWith('jo@example.com', 'long enough');
    await waitFor(() => expect(notify).toHaveBeenCalledWith('Signed in as jo@example.com.', 'ok'));
  });

  const startsWithPassword = () => screen.queryByLabelText('Password') !== null;
  /** As if the person had signed out: the form is drawn afresh. */
  const signedOut = () => act(() => accountIs(null));

  it('starts with the password where one was last used, for a password manager to fill in, and with a code where that was', async () => {
    settings();
    expect(startsWithPassword()).toBe(false);
    await press('Use a password');
    await userEvent.type(screen.getByLabelText('Email address'), 'jo@example.com');
    api.signInWithPassword.mockRejectedValueOnce(new Error('That password does not go with that email address.'));
    await press('Sign in');
    // One that did not work is not remembered.
    expect(localStorage.getItem('trovolve-sign-in-way')).toBeNull();
    await userEvent.type(screen.getByLabelText('Password'), 'long enough');
    await press('Sign in');
    await screen.findByText('Signed in as', { exact: false });
    signedOut();
    expect(startsWithPassword()).toBe(true);
    expect(screen.getByLabelText('Email address')).toHaveValue('');
    expect(localStorage.getItem('trovolve-sign-in-way')).toBe('password');

    await press('Use an emailed code');
    await userEvent.type(screen.getByLabelText('Email address'), 'sam@example.com');
    await press('Email me a code');
    await userEvent.type(screen.getByLabelText('Code'), '123456{Enter}');
    await screen.findByText('Signed in as', { exact: false });
    signedOut();
    expect(startsWithPassword()).toBe(false);
  });

  it('starts with the password once one was set, and with a code again once the account was deleted', async () => {
    api.deleteAccount.mockResolvedValue(deletion('done'));
    settings();
    await press('Use a password');
    await press('Create an account');
    await userEvent.type(screen.getByLabelText('Email address'), 'jo@example.com');
    await press('Email me a code');
    // The code is for the password being set, so there is none to sign in with yet.
    expect(screen.getByRole('status')).not.toHaveTextContent('has a password');
    expect(screen.queryByRole('button', { name: 'Use a password' })).toBeNull();
    await userEvent.type(screen.getByLabelText('Code'), '123456');
    await userEvent.type(screen.getByLabelText('New password'), 'long enough');
    await press('Set password');
    await screen.findByText('Signed in as', { exact: false });
    signedOut();
    expect(startsWithPassword()).toBe(true);

    act(() => accountIs('jo@example.com'));
    await press('Delete account…');
    await press('Delete account');
    await waitFor(() => expect(notify).toHaveBeenLastCalledWith('Your Trovolve account was deleted.', 'ok'));
    signedOut();
    expect(startsWithPassword()).toBe(false);
  });

  it('goes from waiting for a code to the password, keeping the address, and back', async () => {
    settings();
    await userEvent.type(screen.getByLabelText('Email address'), 'jo@example.com');
    await press('Email me a code');
    await press('Use a password');
    expect(screen.getByLabelText('Email address')).toHaveValue('jo@example.com');
    expect(startsWithPassword()).toBe(true);
    await press('Use an emailed code');
    expect(button('Email me a code')).toBeInTheDocument();
  });

  describe('with Google or Apple, in the browser', () => {
    const tab = () => ({ opener: window as unknown, location: { replace: vi.fn() }, close: vi.fn() });
    const opening = (opened: ReturnType<typeof tab> | null) => vi.spyOn(window, 'open').mockReturnValue(opened as unknown as Window);
    const browserIs = (state: 'waiting' | 'done' | 'failed', problem: string | null = null) =>
      act(async () => { store.at.browser = { state, url: null, problem }; store.listeners.forEach(l => l()); });

    it.each([['Google', 'google'], ['Apple', 'apple']])('signs in with %s in a tab of its own', async (name, provider) => {
      const opened = tab();
      const open = opening(opened);
      settings();
      await press(`Continue with ${name}`);
      expect(open).toHaveBeenCalledExactlyOnceWith('', '_blank');
      expect(api.startBrowserSignIn).toHaveBeenCalledWith(provider);
      // The page it goes to has no way back to this one.
      expect(opened.opener).toBeNull();
      expect(opened.location.replace).toHaveBeenCalledWith('https://sign-in.example/x');
      expect(screen.getByRole('status')).toHaveTextContent(`Sign in with ${name} in the tab that opened, then come back here.`);
      await browserIs('waiting');
      api.signedInByBrowser.mockImplementation(async () => { accountIs('jo@example.com'); return store.at.account; });
      await browserIs('done');
      await waitFor(() => expect(notify).toHaveBeenCalledExactlyOnceWith('Signed in as jo@example.com.', 'ok'));
    });

    it('offers the page itself where no tab could be opened, and can be given up', async () => {
      opening(null);
      settings();
      await press('Use a password');
      await press('Continue with Apple');
      expect(screen.getByRole('link', { name: 'open Apple’s page' })).toHaveAttribute('href', 'https://sign-in.example/x');
      await press('Cancel');
      expect(api.cancelBrowserSignIn).toHaveBeenCalledOnce();
      expect(screen.getByLabelText('Password')).toBeInTheDocument();
      expect(notify).not.toHaveBeenCalled();
    });

    it('says why it could not begin, and puts the empty tab away', async () => {
      const opened = tab();
      opening(opened);
      api.startBrowserSignIn.mockRejectedValue(new Error('Trovolve could not reach your account.'));
      settings();
      await press('Continue with Google');
      expect(opened.close).toHaveBeenCalledOnce();
      opening(null);
      await press('Continue with Google');
      expect(notify).toHaveBeenCalledTimes(2);
      expect(notify).toHaveBeenLastCalledWith('Trovolve could not reach your account.', 'error');
      expect(button('Continue with Google')).toBeEnabled();
    });

    it('says why the browser came back signed out, and offers every way again', async () => {
      opening(tab());
      settings();
      await press('Continue with Google');
      await browserIs('failed', 'Google did not sign you in. Try again, or sign in another way.');
      expect(notify).toHaveBeenCalledExactlyOnceWith('Google did not sign you in. Try again, or sign in another way.', 'error');
      expect(button('Email me a code')).toBeInTheDocument();
    });

    it('signs in again to see the devices, but deletes only with a code or the password, and sets a password with neither', async () => {
      opening(tab());
      accountIs('jo@example.com');
      devicesAre('signInAgain');
      api.deleteAccount.mockResolvedValue(deletion('signInAgain'));
      settings();
      await press('Delete account…');
      await press('Delete account');
      expect(screen.queryByRole('button', { name: /^Continue with/ })).toBeNull();
      await press('Cancel');
      await press('Sign in again');
      await press('Continue with Google');
      api.signedInByBrowser.mockImplementation(async () => { devicesAre('done', pc); return store.at.account; });
      await browserIs('done');
      await screen.findByText('Study PC');
      await press('Add a password…');
      expect(screen.queryByRole('button', { name: /^Continue with/ })).toBeNull();
    });
  });

  it.each(['Create an account', 'Forgot password'])('sets a password with an emailed code (%s)', async way => {
    settings();
    await press('Use a password');
    await press(way);
    await press('Back');
    await press('Use an emailed code');
    await press('Use a password');
    await press(way);
    expect(screen.getByText(/From then on you sign in with the password, not with emailed codes, and every other device signed in to your account is signed out/)).toBeInTheDocument();
    await userEvent.type(screen.getByLabelText('Email address'), 'jo@example.com');
    await press('Email me a code');
    expect(api.sendPasswordCode).toHaveBeenCalledWith('jo@example.com');
    expect(api.sendAccountCode).not.toHaveBeenCalled();
    await userEvent.type(screen.getByLabelText('Code'), '123456');
    await userEvent.type(screen.getByLabelText('New password'), 'long enough');
    expect(screen.getByLabelText('New password')).toHaveAccessibleDescription('At least 10 characters, with a capital letter, a number and a special character such as ! or ?.');
    await press('Set password');
    expect(api.setAccountPassword).toHaveBeenCalledWith('jo@example.com', '123456', 'long enough');
    await waitFor(() => expect(notify).toHaveBeenCalledWith('Password set. Signed in as jo@example.com.', 'ok'));
  });

  it.each([[false, 'Add a password…'], [true, 'Change password…']])('sets the password of the account signed in to (has one: %s)', async (has, name) => {
    store.at.hasPassword = has;
    accountIs('jo@example.com');
    devicesAre('done', pc, phone);
    settings();
    await press(name);
    await press('Cancel');
    await press(name);
    // The account's own address, which cannot be another.
    expect(screen.queryByLabelText('Email address')).toBeNull();
    await press('Email me a code');
    await userEvent.type(screen.getByLabelText('Code'), '123456');
    await userEvent.type(screen.getByLabelText('New password'), 'long enough');
    await press('Set password');
    expect(api.setAccountPassword).toHaveBeenCalledWith('jo@example.com', '123456', 'long enough');
    await waitFor(() => expect(notify).toHaveBeenCalledWith('Password set. Every other device was signed out.', 'ok'));
    expect(button(name)).toBeInTheDocument();
  });

  it('asks an account with a password for it, not for a code, to sign in again and to delete', async () => {
    store.at.hasPassword = true;
    accountIs('jo@example.com');
    devicesAre('signInAgain');
    api.deleteAccount.mockResolvedValueOnce(deletion('signInAgain')).mockResolvedValue(deletion('done'));
    settings();
    await press('Sign in again');
    expect(screen.getByText(/Type the password of/)).toHaveTextContent('Type the password of jo@example.com.');
    for (const other of ['Use an emailed code', 'Create an account']) expect(screen.queryByRole('button', { name: other })).toBeNull();
    await userEvent.type(screen.getByLabelText('Password'), 'long enough');
    await press('Sign in');
    expect(api.signInWithPassword).toHaveBeenCalledWith('jo@example.com', 'long enough');

    await press('Delete account…');
    await press('Delete account');
    await press('Forgot password');
    await press('Email me a code');
    await userEvent.type(screen.getByLabelText('Code'), '123456');
    await userEvent.type(screen.getByLabelText('New password'), 'long enough');
    await press('Delete account');
    await waitFor(() => expect(notify).toHaveBeenLastCalledWith('Your Trovolve account was deleted.', 'ok'));
  });

  it('offers either way when it could not learn which the account uses', async () => {
    accountIs('jo@example.com');
    store.at.devices = { error: new Error('Trovolve could not reach your account.'), mutate: retry };
    api.deleteAccount.mockResolvedValue(deletion('signInAgain'));
    settings();
    expect(screen.queryByRole('button', { name: /password…$/ })).toBeNull();
    await press('Delete account…');
    await press('Delete account');
    await press('Use a password');
    expect(button('Use an emailed code')).toBeInTheDocument();
  });

  it('lists the devices, and signs another out after a question that has Escape to itself', async () => {
    accountIs('jo@example.com');
    settings();
    const [mine, other] = devices();
    expect(mine).toHaveTextContent('Study PCComputer · This computer');
    expect(within(mine).queryByRole('button')).toBeNull();
    expect(other).toHaveTextContent(/Jo's iPhonePhone · Last used .*2026/);

    await press("Remove Jo's iPhone");
    await userEvent.keyboard('{Escape}');
    expect(screen.queryByRole('alertdialog')).toBeNull();
    expect(onClose).not.toHaveBeenCalled();

    api.removeAccountDevice.mockImplementation(async () => { devicesAre('done', pc); return 'done'; });
    await press("Remove Jo's iPhone");
    expect(screen.getByRole('alertdialog', { name: "Sign out Jo's iPhone?" })).toHaveTextContent('That phone is signed out of your account. Nothing on it is deleted.');
    await userEvent.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Sign out' }));
    expect(api.removeAccountDevice).toHaveBeenCalledWith('ph');
    expect(notify).toHaveBeenCalledWith("Signed out Jo's iPhone.", 'ok');
    expect(devices()).toHaveLength(1);
    await userEvent.keyboard('{Escape}');
    expect(onClose).toHaveBeenCalledOnce();
  });

  it('asks to sign in again when a device cannot be removed without it', async () => {
    accountIs('jo@example.com');
    settings();
    api.removeAccountDevice.mockImplementation(async () => { devicesAre('signInAgain'); return 'signInAgain'; });
    await press("Remove Jo's iPhone");
    await userEvent.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Sign out' }));
    expect(notify).not.toHaveBeenCalled();
    await press('Sign in again');
    await press('Cancel');
    await press('Sign in again');
    // The account's own address, which cannot be another.
    expect(screen.queryByLabelText('Email address')).toBeNull();
    await press('Email me a code');
    expect(api.sendAccountCode).toHaveBeenCalledWith('jo@example.com');
    api.signInToAccount.mockImplementation(async () => { devicesAre('done', pc); return store.at.account; });
    await userEvent.type(screen.getByLabelText('Code'), '123456{Enter}');
    expect(await screen.findByText('Study PC')).toBeInTheDocument();
  });

  it('says so while the devices are looked for, and why when they cannot be had', async () => {
    accountIs('jo@example.com');
    store.at.devices = {};
    settings();
    expect(screen.getByRole('status')).toHaveTextContent('Finding your devices…');
    act(() => { store.at.devices = { error: new Error('Trovolve could not reach your account.'), mutate: retry }; store.listeners.forEach(l => l()); });
    expect(screen.getByText('Trovolve could not reach your account.')).toBeInTheDocument();
    await press('Try again');
    expect(retry).toHaveBeenCalledOnce();
  });

  describe('connecting Google and Apple', () => {
    const tab = () => ({ opener: window as unknown, location: { replace: vi.fn() }, close: vi.fn() });
    const opening = (opened: ReturnType<typeof tab> | null) => vi.spyOn(window, 'open').mockReturnValue(opened as unknown as Window);
    const browserIs = (state: 'done' | 'failed', problem: string | null = null) =>
      act(async () => { store.at.browser = { state, url: null, problem }; store.listeners.forEach(l => l()); });
    const row = (name: string) => within(screen.getByRole('list', { name: 'Google and Apple' })).getByText(name).closest('li')!;
    const signedIn = (...signIns: AccountSignInDto[]) => { store.at.signIns = signIns; accountIs('jo@example.com'); devicesAre('done', pc); };
    beforeEach(() => { store.at.browser = undefined; api.connectInBrowser.mockImplementation(async () => { store.at.browser = undefined; return begun; }); });

    it('says which are connected, with whichever address, and offers the others', async () => {
      const opened = tab();
      opening(opened);
      signedIn(signIn('jo@example.com', 'apple'), signIn('jo2@example.com', 'apple'));
      settings();
      expect(row('Apple')).toHaveTextContent('Connected · jo@example.com, jo2@example.com');
      expect(within(row('Apple')).queryByRole('button')).toBeNull();
      expect(row('Google')).toHaveTextContent('Not connected');
      await press('Connect Google');
      expect(api.connectInBrowser).toHaveBeenCalledWith('google');
      expect(opened.location.replace).toHaveBeenCalledWith('https://sign-in.example/x');
      expect(screen.getByText(/Sign in with Google in the tab that opened/)).toBeInTheDocument();
      await browserIs('done');
      expect(notify).toHaveBeenCalledExactlyOnceWith('Google connected. It now opens this account too.', 'ok');
      expect(api.connectedByBrowser).toHaveBeenCalledOnce();
      expect(row('Google')).toBeInTheDocument();
    });

    it('says why nothing was connected, or could not begin, or be given up', async () => {
      opening(null);
      signedIn(signIn('jo@example.com'));
      settings();
      await press('Connect Apple');
      await browserIs('failed', 'Apple did not sign you in, so nothing was connected. Try again.');
      expect(notify).toHaveBeenCalledExactlyOnceWith('Apple did not sign you in, so nothing was connected. Try again.', 'error');
      expect(api.connectedByBrowser).not.toHaveBeenCalled();

      api.connectInBrowser.mockRejectedValueOnce(new Error('Trovolve could not reach your account.'));
      await press('Connect Apple');
      expect(notify).toHaveBeenLastCalledWith('Trovolve could not reach your account.', 'error');

      await press('Connect Apple');
      api.cancelBrowserSignIn.mockRejectedValueOnce(new Error('The program has stopped.'));
      await press('Cancel');
      await waitFor(() => expect(notify).toHaveBeenLastCalledWith('The program has stopped.', 'error'));
      expect(row('Apple')).toBeInTheDocument();
    });

    it('asks for a code or the password first when the person signed in a while ago, never for Google or Apple', async () => {
      const opened = tab();
      opening(opened);
      // The password goes with the other address, which this computer is not signed in with.
      store.at.hasPassword = true;
      signedIn(signIn('jo@example.com'), signIn('work@example.com', 'password'));
      settings();
      api.connectInBrowser.mockResolvedValueOnce(signInAgain);
      await press('Connect Google');
      expect(opened.close).toHaveBeenCalledOnce();
      expect(screen.getByText(/Before Google is connected, sign in once more/)).toBeInTheDocument();
      expect(screen.getByText(/Type the password of/)).toHaveTextContent('work@example.com');
      expect(screen.queryByRole('button', { name: /^Continue with/ })).toBeNull();
      await press('Cancel');

      api.connectInBrowser.mockResolvedValueOnce(signInAgain);
      await press('Connect Google');
      // Signing in again forgets what was known of the account for a moment, as the page does.
      api.signInWithPassword.mockImplementation(async (email: string) => { store.at.devices = {}; accountIs(email); return store.at.account; });
      await userEvent.type(screen.getByLabelText('Password'), 'long enough');
      await press('Connect Google');
      expect(api.signInWithPassword).toHaveBeenCalledWith('work@example.com', 'long enough');
      expect(await screen.findByText(/Sign in with Google in the tab that opened/)).toBeInTheDocument();
      await press('Cancel');
      expect(screen.queryByRole('list', { name: 'Google and Apple' })).toBeNull();
    });

    it('asks for a code where the account has no password, and for the password of the address signed in with where that has one', async () => {
      opening(null);
      signedIn(signIn('jo@example.com'));
      settings();
      api.connectInBrowser.mockResolvedValue(signInAgain);
      await press('Connect Apple');
      expect(screen.getByText(/We email a code to/)).toHaveTextContent('jo@example.com');
      await press('Cancel');
      act(() => { store.at.hasPassword = true; signedIn(signIn('work@example.com', 'password'), signIn('jo@example.com', 'password')); });
      await press('Connect Apple');
      expect(screen.getByText(/Type the password of/)).toHaveTextContent('jo@example.com');
    });
  });

  it('asks for signing in once this computer is found to be signed out', () => {
    accountIs('jo@example.com');
    devicesAre('signedOut');
    api.refreshAccount.mockImplementation(async () => accountIs(null));
    settings();
    expect(api.refreshAccount).toHaveBeenCalledOnce();
    expect(button('Email me a code')).toBeInTheDocument();
  });

  it('says once that this device was signed out elsewhere, wherever the person is', async () => {
    const Page = () => { useAccountEnding('computer', notify); return null; };
    const endedIs = (endedElsewhere?: boolean) => act(() => { store.at.account = { available: true, email: null, endedElsewhere }; store.listeners.forEach(l => l()); });
    endedIs();
    api.accountEndingTold.mockRejectedValueOnce(new Error('Out of reach.')).mockResolvedValue(undefined);
    render(<StrictMode><Page /></StrictMode>);
    expect(notify).not.toHaveBeenCalled();
    endedIs(true);
    expect(notify).toHaveBeenCalledExactlyOnceWith('This computer was signed out of your account. The account was deleted, its password was changed, or this computer was removed on another device.', 'ok');
    await waitFor(() => expect(notify).toHaveBeenLastCalledWith('Out of reach.', 'error'));
    endedIs();
    endedIs(true);
    expect(notify).toHaveBeenLastCalledWith('This computer was signed out of your account. The account was deleted, its password was changed, or this computer was removed on another device.', 'ok');
    expect(api.accountEndingTold).toHaveBeenCalledTimes(2);
  });

  it('has the account looked at as the person comes back to Trovolve, only while signed in, and says nothing when it fails', async () => {
    const Page = () => { useAccountEnding('iPhone', notify); return null; };
    const seen = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('visible');
    api.checkAccount.mockRejectedValueOnce(new Error('Out of reach.')).mockResolvedValue(undefined);
    const page = render(<Page />);
    const back = async () => { await act(async () => { document.dispatchEvent(new Event('visibilitychange')); }); };
    await back();
    expect(api.checkAccount).not.toHaveBeenCalled();
    act(() => accountIs('jo@example.com'));
    await back();
    expect(api.checkAccount).toHaveBeenCalledOnce();
    seen.mockReturnValue('hidden');
    await back();
    expect(api.checkAccount).toHaveBeenCalledOnce();
    seen.mockReturnValue('visible');
    act(() => { window.dispatchEvent(new Event('focus')); });
    expect(api.checkAccount).toHaveBeenCalledTimes(2);
    page.unmount();
    await back();
    expect(api.checkAccount).toHaveBeenCalledTimes(2);
    expect(notify).not.toHaveBeenCalled();
    seen.mockRestore();
  });

  it('says it once when the page opens to it, though React runs an effect twice in development', () => {
    const Page = () => { useAccountEnding('iPhone', notify); return null; };
    act(() => { store.at.account = { available: true, email: null, endedElsewhere: true }; });
    api.accountEndingTold.mockResolvedValue(undefined);
    render(<StrictMode><Page /></StrictMode>);
    expect(notify).toHaveBeenCalledExactlyOnceWith('This iPhone was signed out of your account. The account was deleted, its password was changed, or this iPhone was removed on another device.', 'ok');
  });

  it.each([
    [true, 'Signed out.'],
    [false, 'Signed out here. Trovolve could not reach your account, which lists this computer until you remove it there.'],
  ])('signs out after a question (server told: %s)', async (told, words) => {
    accountIs('jo@example.com');
    const answer = deferred<boolean>();
    api.signOutOfAccount.mockReturnValue(answer.promise);
    settings();
    await press('Sign out…');
    await press('Sign out');
    expect(button('Working…')).toBeDisabled();
    await act(async () => { accountIs(null); answer.resolve(told); });
    expect(notify).toHaveBeenCalledWith(words, 'ok');
    expect(screen.queryByRole('alertdialog')).toBeNull();
    expect(button('Email me a code')).toBeInTheDocument();
  });

  it('says the account\'s plan and where it was bought, and that signing out stops it here', async () => {
    accountIs('jo@example.com');
    api.usePlan.mockReturnValue({ data: plan({ tier: 'pro', kind: 'yearly', store: 'App Store', leftToday: null }) });
    const { unmount } = settings();
    expect(screen.getByText('Trovolve Pro').parentElement).toHaveTextContent('Trovolve ProYearly plan · bought in the App Store');
    await press('Sign out…');
    expect(screen.getByRole('alertdialog')).toHaveTextContent('Trovolve Pro stops on this computer until you sign in again.');
    expect(screen.getByRole('alertdialog')).not.toHaveTextContent('Hidden');
    unmount();

    // Given, bought by nobody; and none at all.
    api.usePlan.mockReturnValue({ data: plan({ tier: 'pro', boughtIn: null }) });
    const given = settings();
    expect(screen.getByText('Trovolve Pro').parentElement).toHaveTextContent(/^Trovolve ProWith your Trovolve account$/);
    given.unmount();
    api.usePlan.mockReturnValue({ data: plan() });
    const free = settings();
    expect(screen.getByText('Trovolve Free').parentElement).toHaveTextContent('This account has no plan. Plans are bought in Trovolve on a phone or tablet.');
    free.unmount();
    // A phone's plan, which this computer has by being paired with it, is not said to be the account's.
    api.usePlan.mockReturnValue({ data: plan({ tier: 'pro', sharedBy: "Jo's iPhone" }) });
    settings();
    expect(screen.queryByText('Trovolve Pro')).toBeNull();
  });

  it('says why when signing out fails, and stays signed in', async () => {
    accountIs('jo@example.com');
    api.signOutOfAccount.mockRejectedValue(new Error('This device would not forget your sign-in. Try again.'));
    settings();
    await press('Sign out…');
    await press('Sign out');
    expect(notify).toHaveBeenCalledWith('This device would not forget your sign-in. Try again.', 'error');
    await press('Sign out…');
    await press('Cancel');
    expect(screen.queryByRole('alertdialog')).toBeNull();
  });

  it('deletes the account after a question, signing in once more first when it must', async () => {
    accountIs('jo@example.com');
    api.deleteAccount.mockResolvedValue(deletion('signInAgain'));
    settings();
    await press('Delete account…');
    const question = screen.getByRole('alertdialog', { name: 'Delete your Trovolve account?' });
    expect(question).toHaveTextContent('The account of jo@example.com is deleted for good, and every device is signed out.');
    expect(question).toHaveTextContent('A subscription is not cancelled by this.');
    await press('Cancel');
    expect(api.deleteAccount).not.toHaveBeenCalled();
    await press('Delete account…');
    await press('Delete account');
    expect(screen.getByText(/sign in once more/)).toBeInTheDocument();
    await press('Cancel');
    await press('Delete account…');
    await press('Delete account');

    await press('Email me a code');
    api.deleteAccount.mockImplementation(async () => { accountIs(null); return deletion('done', true); });
    await userEvent.type(screen.getByLabelText('Code'), '123456');
    await press('Delete account');
    await waitFor(() => expect(notify).toHaveBeenLastCalledWith('Your Trovolve account was deleted. Apple still lists Trovolve among the apps you sign in to. To remove it, open Settings on your iPhone or iPad, tap your name, then Sign in with Apple.', 'ok'));
    expect(button('Email me a code')).toBeInTheDocument();
  });

  it('asks again how things stand when the account to delete is one this computer was signed out of', async () => {
    accountIs('jo@example.com');
    api.deleteAccount.mockResolvedValue(deletion('signedOut'));
    settings();
    await press('Delete account…');
    await press('Delete account');
    expect(api.refreshAccount).toHaveBeenCalledOnce();
  });
});

describe('Account on a phone or tablet', () => {
  const ipad: AccountDeviceDto = { id: 'pad', kind: 'tablet', name: "Jo's iPad", seenAt: '2026-12-21T10:00:00Z', thisOne: false };
  const mine: AccountDeviceDto = { id: 'me', kind: 'phone', name: 'iPhone', seenAt: '2026-12-24T10:00:00Z', thisOne: true };
  const fullIs = (...full: AccountDeviceDto[]) => { store.at.account = { available: true, email: null, full } satisfies AccountDto; store.listeners.forEach(l => l()); };
  const browserIs = (state: AccountBrowserDto['state'], problem: string | null = null) =>
    act(async () => { store.at.browser = { state, url: null, problem }; store.listeners.forEach(l => l()); });
  const open = async (given = frame()) => {
    const view = inFrame(<AccountGroup notify={notify} />, given);
    await userEvent.click(screen.getByRole('button', { name: /^Trovolve account/ }));
    return view;
  };
  beforeEach(() => {
    const onPhone = async () => { store.at.browser = undefined; return { ...begun, url: null }; };
    api.startBrowserSignIn.mockImplementation(onPhone);
    api.connectInBrowser.mockImplementation(onPhone);
  });

  it('has no row in Settings without accounts, and says who is signed in', () => {
    store.at.account = undefined;
    inFrame(<AccountGroup notify={notify} />);
    expect(screen.queryByText(/Trovolve account/)).toBeNull();
    act(() => accountIs(null));
    expect(screen.getByRole('button', { name: 'Trovolve account Not signed in' })).toBeInTheDocument();
    act(() => accountIs('jo@example.com'));
    expect(screen.getByRole('button', { name: 'Trovolve account jo@example.com' })).toBeInTheDocument();
  });

  it('signs in on the page the phone opens, never in a tab, and goes back without a word when that is closed', async () => {
    const tab = vi.spyOn(window, 'open');
    await open();
    await press('Use a password');
    await press('Show password');
    expect(screen.getByLabelText('Password')).toHaveAttribute('type', 'text');
    await press('Continue with Google');
    expect(tab).not.toHaveBeenCalled();
    expect(screen.getByRole('status')).toHaveTextContent('Sign in with Google on the page that opened.');
    expect(screen.queryByRole('link')).toBeNull();
    await browserIs('waiting');
    await browserIs('closed');
    expect(notify).not.toHaveBeenCalled();
    expect(api.cancelBrowserSignIn).not.toHaveBeenCalled();

    await press('Continue with Apple');
    api.signedInByBrowser.mockImplementation(async () => { accountIs('jo@example.com'); return store.at.account; });
    await browserIs('done');
    await waitFor(() => expect(notify).toHaveBeenCalledExactlyOnceWith('Signed in as jo@example.com.', 'ok'));
  });

  it('connects Google on the page the phone opens, once the person has signed in again', async () => {
    accountIs('jo@example.com');
    store.at.signIns = [signIn('jo@example.com')];
    devicesAre('done', mine);
    api.connectInBrowser.mockResolvedValueOnce(signInAgain);
    await open();
    await press('Connect Google');
    expect(screen.getByText('Before Google is connected, sign in once more, so that nobody else holding this iPhone can add a way into your account.')).toBeInTheDocument();
    await press('Cancel');
    await press('Connect Google');
    await browserIs('closed');
    expect(button('Connect Google')).toBeInTheDocument();
    await press('Connect Google');
    await browserIs('done');
    expect(notify).toHaveBeenCalledExactlyOnceWith('Google connected. It now opens this account too.', 'ok');
  });

  it('asks its questions in a sheet that has Escape to itself, and Back closes the screen', async () => {
    accountIs('jo@example.com');
    devicesAre('done', mine, ipad);
    api.usePlan.mockReturnValue({ data: plan({ tier: 'pro', kind: 'yearly' }) });
    await open();
    expect(devices()[0]).toHaveTextContent('iPhonePhone · This iPhone');
    await press("Remove Jo's iPad");
    expect(screen.getByRole('dialog', { name: "Sign out Jo's iPad?" })).toHaveTextContent('That tablet is signed out of your account. Nothing on it is deleted.');
    await userEvent.keyboard('{Escape}');
    expect(screen.queryByRole('dialog', { name: /^Sign out/ })).toBeNull();
    expect(screen.getByRole('dialog', { name: 'Account' })).toBeInTheDocument();
    await press('Sign out…');
    expect(screen.getByRole('dialog', { name: 'Sign out on this iPhone?' })).toHaveTextContent('Trovolve Pro stops on this iPhone until you sign in again.Your photos, backups and settings stay as they are, and so does what is in Hidden.');
    api.signOutOfAccount.mockImplementation(async () => { accountIs(null); return false; });
    await userEvent.click(within(screen.getByRole('dialog', { name: 'Sign out on this iPhone?' })).getByRole('button', { name: 'Sign out' }));
    expect(notify).toHaveBeenCalledWith('Signed out here. Trovolve could not reach your account, which lists this iPhone until you remove it there.', 'ok');
    await press('Back');
    await waitFor(() => expect(screen.queryByRole('dialog', { name: 'Account' })).toBeNull());
  });

  it('deletes the account after a question that says what is not cancelled, on an Android tablet in its own words', async () => {
    accountIs('jo@example.com');
    devicesAre('done', { ...mine, kind: 'tablet', name: 'Pixel Tablet' });
    api.deleteAccount.mockResolvedValueOnce(deletion('signInAgain')).mockResolvedValue(deletion('signedOut'));
    await open(frame('android', { form: 'tablet', tablet: true }));
    const confirm = async () => {
      await press('Delete account…');
      const asked = screen.getByRole('dialog', { name: 'Delete your Trovolve account?' });
      expect(asked).toHaveTextContent('A subscription is not cancelled by this. Cancel it in the App Store or Google Play, where you bought it.');
      await userEvent.click(within(asked).getByRole('button', { name: 'Delete account' }));
    };
    await confirm();
    expect(screen.getByText('Before your account is deleted, sign in once more, so that nobody else holding this tablet can delete it.')).toBeInTheDocument();
    await press('Cancel');
    await confirm();
    expect(api.refreshAccount).toHaveBeenCalledOnce();
  });

  describe('with no room for it', () => {
    beforeEach(() => api.signInToAccount.mockImplementation(async () => { fullIs(phone, ipad); return store.at.account; }));
    const full = async () => {
      await open();
      await userEvent.type(screen.getByLabelText('Email address'), 'jo@example.com');
      await press('Email me a code');
      await userEvent.type(screen.getByLabelText('Code'), '123456{Enter}');
      return screen.findByRole('list', { name: 'Choose what to sign out' });
    };

    it('signs in once the person has chosen which other is signed out', async () => {
      const list = await full();
      expect(notify).not.toHaveBeenCalled();
      expect(screen.getByText('Your account is signed in on 2 phones and tablets, the most it can be. Sign one of them out, and this iPhone is signed in instead. Nothing on it is deleted.')).toBeInTheDocument();
      expect(within(list).getAllByRole('listitem')[1]).toHaveTextContent(/Jo's iPadTablet · Last used .*2026/);
      // Another took the place meanwhile: the choice is asked for again.
      api.makeAccountRoom.mockImplementationOnce(async () => { fullIs(phone); return store.at.account; });
      await press("Sign out Jo's iPad");
      expect(api.makeAccountRoom).toHaveBeenCalledWith('pad');
      expect(notify).not.toHaveBeenCalled();
      api.makeAccountRoom.mockImplementation(async () => { accountIs('jo@example.com'); return store.at.account; });
      await press("Sign out Jo's iPhone");
      expect(notify).toHaveBeenCalledExactlyOnceWith("Signed out Jo's iPhone. Signed in as jo@example.com.", 'ok');
    });

    it('says why it could not, asking the service whether the choice still stands, and can be left', async () => {
      await full();
      api.makeAccountRoom.mockRejectedValue(new Error('Trovolve could not reach your account.'));
      await press("Sign out Jo's iPad");
      expect(notify).toHaveBeenCalledExactlyOnceWith('Trovolve could not reach your account.', 'error');
      expect(api.refreshAccount).toHaveBeenCalledOnce();
      api.leaveFullAccount.mockImplementation(async () => accountIs(null));
      await press('Cancel');
      expect(screen.getByLabelText('Email address')).toBeInTheDocument();
    });
  });
});
