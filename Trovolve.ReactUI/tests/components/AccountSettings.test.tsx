import { useSyncExternalStore } from 'react';
import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { SettingsWindow } from '../../components/SettingsWindow';
import type { AccountAnswer, AccountDeviceDto, AccountDevicesDto, AccountDto, AccountSignInDto } from '../../types';
import { deferred } from '../deferred';

// The account as the service keeps it, told to the page whenever it changes, as SWR would.
const store = vi.hoisted(() => {
  const listeners = new Set<() => void>();
  const at: { account: unknown; devices: unknown; browser: unknown; hasPassword: boolean; signIns: unknown[] } = { account: undefined, devices: {}, browser: undefined, hasPassword: false, signIns: [] };
  return { at, listeners, subscribe: (l: () => void) => { listeners.add(l); return () => listeners.delete(l); } };
});
const api = vi.hoisted(() => ({
  useAccount: vi.fn(), useAccountDevices: vi.fn(), refreshAccount: vi.fn(), sendAccountCode: vi.fn(), signInToAccount: vi.fn(),
  sendPasswordCode: vi.fn(), signInWithPassword: vi.fn(), setAccountPassword: vi.fn(),
  startBrowserSignIn: vi.fn(), cancelBrowserSignIn: vi.fn(), signedInByBrowser: vi.fn(), useBrowserSignIn: vi.fn(),
  connectInBrowser: vi.fn(), connectedByBrowser: vi.fn(),
  signOutOfAccount: vi.fn(), removeAccountDevice: vi.fn(), deleteAccount: vi.fn(), usePlan: vi.fn(() => ({})),
}));
vi.mock('../../lib/apiClient', async importOriginal => ({ ...(await importOriginal<typeof import('../../lib/apiClient')>()), ...api }));

const pc: AccountDeviceDto = { id: 'pc', kind: 'computer', name: 'Study PC', seenAt: '2026-12-24T10:00:00Z', thisOne: true };
const phone: AccountDeviceDto = { id: 'ph', kind: 'phone', name: "Jo's iPhone", seenAt: '2026-12-20T10:00:00Z', thisOne: false };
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
  api.startBrowserSignIn.mockImplementation(async () => { store.at.browser = undefined; return 'https://sign-in.example/x'; });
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
    expect(screen.getByRole('status')).toHaveTextContent('Check jo@example.com for an email from Trovolve. The code in it works once, for 5 minutes.');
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
      api.deleteAccount.mockResolvedValue('signInAgain');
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
    api.deleteAccount.mockResolvedValueOnce('signInAgain').mockResolvedValue('done');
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
    api.deleteAccount.mockResolvedValue('signInAgain');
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
    beforeEach(() => { store.at.browser = undefined; api.connectInBrowser.mockImplementation(async () => { store.at.browser = undefined; return 'https://sign-in.example/x'; }); });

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
      api.connectInBrowser.mockResolvedValueOnce(null);
      await press('Connect Google');
      expect(opened.close).toHaveBeenCalledOnce();
      expect(screen.getByText(/Before Google is connected, sign in once more/)).toBeInTheDocument();
      expect(screen.getByText(/Type the password of/)).toHaveTextContent('work@example.com');
      expect(screen.queryByRole('button', { name: /^Continue with/ })).toBeNull();
      await press('Cancel');

      api.connectInBrowser.mockResolvedValueOnce(null);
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
      api.connectInBrowser.mockResolvedValue(null);
      await press('Connect Apple');
      expect(screen.getByText(/We email a code to/)).toHaveTextContent('jo@example.com');
      await press('Cancel');
      act(() => { store.at.hasPassword = true; signedIn(signIn('work@example.com', 'password'), signIn('jo@example.com', 'password')); });
      await press('Connect Apple');
      expect(screen.getByText(/Type the password of/)).toHaveTextContent('jo@example.com');
    });
  });

  it('says when this computer was signed out from another device', () => {
    accountIs('jo@example.com');
    devicesAre('signedOut');
    api.refreshAccount.mockImplementation(async () => accountIs(null));
    settings();
    expect(notify).toHaveBeenCalledExactlyOnceWith('This computer was signed out of your account from another device.', 'ok');
    expect(button('Email me a code')).toBeInTheDocument();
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
    api.deleteAccount.mockResolvedValue('signInAgain');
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
    api.deleteAccount.mockImplementation(async () => { accountIs(null); return 'done'; });
    await userEvent.type(screen.getByLabelText('Code'), '123456');
    await press('Delete account');
    await waitFor(() => expect(notify).toHaveBeenLastCalledWith('Your Trovolve account was deleted.', 'ok'));
    expect(button('Email me a code')).toBeInTheDocument();
  });

  it('says so when the account to delete is one this computer was signed out of', async () => {
    accountIs('jo@example.com');
    api.deleteAccount.mockResolvedValue('signedOut');
    settings();
    await press('Delete account…');
    await press('Delete account');
    expect(notify).toHaveBeenCalledWith('This computer was signed out of your account from another device.', 'ok');
    expect(api.refreshAccount).toHaveBeenCalledOnce();
  });
});
