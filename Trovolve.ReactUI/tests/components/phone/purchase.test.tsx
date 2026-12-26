import { useSyncExternalStore } from 'react';
import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { PlanProvider, usePlanSheet } from '../../../components/phone/ProSheet';
import { usePurchase } from '../../../components/phone/Purchase';
import type { AccountDto, PlanBuyResultDto, PlanDto } from '../../../types';
import { plan } from '../../fixtures';
import { frame, inFrame } from './frame';

// The account as the service keeps it, told to the page whenever it changes, as SWR would.
const store = vi.hoisted(() => {
  const listeners = new Set<() => void>();
  return { account: undefined as unknown, listeners, subscribe: (l: () => void) => { listeners.add(l); return () => listeners.delete(l); } };
});
const api = vi.hoisted(() => ({
  useAccount: vi.fn(), useAccountDevices: vi.fn(() => ({})), usePlan: vi.fn(), sendAccountCode: vi.fn(), signInToAccount: vi.fn(),
  buyPlan: vi.fn(), planNow: vi.fn(), restorePurchases: vi.fn(),
}));
vi.mock('../../../lib/apiClient', async importOriginal => ({ ...(await importOriginal<typeof import('../../../lib/apiClient')>()), ...api }));

const calls = { notify: vi.fn(), onBought: vi.fn(), onLater: vi.fn() };
const YEARLY = plan({ tier: 'pro', kind: 'yearly', leftToday: null });
const ended = (outcome: PlanBuyResultDto['outcome'], after: PlanDto = plan()): PlanBuyResultDto => ({ outcome, plan: after });

beforeEach(() => {
  vi.resetAllMocks();
  store.account = { available: true, email: null } satisfies AccountDto;
  api.useAccount.mockImplementation(() => ({ data: useSyncExternalStore(store.subscribe, () => store.account) }));
  api.useAccountDevices.mockReturnValue({});
  api.usePlan.mockReturnValue({ data: plan() });
  api.signInToAccount.mockImplementation(async (email: string) => { store.account = { available: true, email }; store.listeners.forEach(l => l()); return store.account; });
});

function Shop({ quiet = false, sold = plan() }: { readonly quiet?: boolean; readonly sold?: PlanDto }) {
  const purchase = usePurchase(quiet ? { notify: calls.notify } : calls);
  return (
    <>
      <button type="button" disabled={purchase.busy} onClick={() => purchase.buy(sold, 'monthly')}>Buy</button>
      <button type="button" onClick={purchase.restore}>Restore</button>
      <button type="button" onClick={purchase.signIn}>I have Pro</button>
      {purchase.screen}
    </>
  );
}

const press = (name: string) => userEvent.click(screen.getByRole('button', { name }));
const signInScreen = () => screen.queryByRole('dialog', { name: 'Account' });
async function signIn() {
  const page = within(signInScreen()!);
  await userEvent.type(page.getByLabelText('Email address'), 'jo@example.com');
  await userEvent.click(page.getByRole('button', { name: 'Email me a code' }));
  await userEvent.type(page.getByLabelText('Code'), '123456');
  await userEvent.click(page.getByRole('button', { name: 'Sign in' }));
}
const WAITING = 'Your plan is bought, but Trovolve could not reach your account to turn it on. It tries again by itself.';
const ANOTHERS = 'The plan bought with this Apple Account belongs to another Trovolve account. Sign out in Settings, then sign in to that one.';

describe('buying a plan', () => {
  it('has somebody not signed in sign in first, then carries on buying by itself', async () => {
    api.buyPlan.mockResolvedValueOnce(ended('signIn')).mockResolvedValueOnce(ended('bought', YEARLY));
    api.planNow.mockResolvedValue(plan());
    inFrame(<Shop />);
    await press('Buy');
    expect(signInScreen()).toHaveTextContent('A plan belongs to your Trovolve account, so that it can follow you to your other devices. Sign in, and buying carries on.');
    await signIn();
    await waitFor(() => expect(calls.onBought).toHaveBeenCalledOnce());
    expect(api.buyPlan.mock.calls).toEqual([['monthly'], ['monthly']]);
    expect(calls.notify).toHaveBeenLastCalledWith('Trovolve Pro is on.', 'ok');
    expect(signInScreen()).toBeNull();
  });

  it('sells nothing to somebody whose account has a plan already, which is on once they are signed in', async () => {
    api.buyPlan.mockResolvedValueOnce(ended('signIn'));
    api.planNow.mockResolvedValue(YEARLY);
    inFrame(<Shop />);
    await press('Buy');
    await signIn();
    await waitFor(() => expect(calls.onBought).toHaveBeenCalledOnce());
    expect(calls.notify).toHaveBeenLastCalledWith('Signed in. Trovolve Pro is on.', 'ok');
    expect(api.buyPlan).toHaveBeenCalledOnce();
  });

  it('buys nothing when the person comes back without signing in', async () => {
    api.buyPlan.mockResolvedValueOnce(ended('signIn'));
    inFrame(<Shop />);
    await press('Buy');
    await press('Back');
    await waitFor(() => expect(signInScreen()).toBeNull());
    expect(api.buyPlan).toHaveBeenCalledOnce();
    expect(api.planNow).not.toHaveBeenCalled();
  });

  it.each([
    ['waiting', WAITING, 'info', 1],
    ['pending', 'The purchase is waiting for approval. Pro turns on once it is approved.', 'info', 1],
    ['otherAccount', ANOTHERS, 'error', 0],
  ] as const)('says how it ended: %s', async (outcome, words, kind, later) => {
    api.buyPlan.mockResolvedValue(ended(outcome));
    const { again } = inFrame(<Shop />);
    await press('Buy');
    expect(calls.notify).toHaveBeenCalledExactlyOnceWith(words, kind);
    expect(calls.onLater).toHaveBeenCalledTimes(later);
    expect(calls.onBought).not.toHaveBeenCalled();
    // A screen with nothing to carry on with.
    again(<Shop quiet />);
    await press('Buy');
    expect(calls.notify).toHaveBeenCalledTimes(2);
  });

  it('takes the Pro sheet away while signing in, and has it back for somebody who did not', async () => {
    api.buyPlan.mockResolvedValue(ended('signIn'));
    function Phone() {
      const { gate, sheet } = usePlanSheet(calls.notify, vi.fn());
      return <PlanProvider value={gate}><button type="button" onClick={() => gate.offer('vault')}>Hidden</button>{sheet}</PlanProvider>;
    }
    inFrame(<Phone />, frame('android', { form: 'tablet', tablet: true }));
    await press('Hidden');
    await press('Start 7-day free trial');
    expect(screen.queryByRole('dialog', { name: 'Trovolve Pro' })).toBeNull();
    await userEvent.keyboard('{Escape}');
    await waitFor(() => expect(screen.getByRole('dialog', { name: 'Trovolve Pro' })).toBeInTheDocument());
  });
});

describe('a plan bought before', () => {
  it('is looked for in the store, and turned on once the person has signed in', async () => {
    api.restorePurchases.mockResolvedValue(plan({ waits: 'signIn' }));
    api.planNow.mockResolvedValue(YEARLY);
    inFrame(<Shop quiet />);
    await press('Restore');
    expect(signInScreen()).toHaveTextContent('Sign in to your Trovolve account to have its plan on this iPhone.');
    await signIn();
    await waitFor(() => expect(calls.notify).toHaveBeenLastCalledWith('Signed in. Trovolve Pro is on.', 'ok'));
  });

  it.each([['otherAccount', ANOTHERS, 'error'], ['account', WAITING, 'info']] as const)('says why it is not on: %s', async (waits, words, kind) => {
    api.restorePurchases.mockResolvedValue(plan({ waits }));
    inFrame(<Shop />);
    await press('Restore');
    expect(calls.notify).toHaveBeenCalledExactlyOnceWith(words, kind);
  });

  it('is said not to be there when the account signed in to has none, and why when that cannot be asked', async () => {
    api.planNow.mockResolvedValueOnce(plan()).mockRejectedValueOnce(new Error('Trovolve stopped answering.'));
    inFrame(<Shop />, frame('android'));
    await press('I have Pro');
    expect(signInScreen()).toHaveTextContent('to have its plan on this phone.');
    await signIn();
    await waitFor(() => expect(calls.notify).toHaveBeenLastCalledWith('Signed in. This account has no plan yet.', 'info'));
    act(() => { store.account = { available: true, email: null }; store.listeners.forEach(l => l()); });
    await press('I have Pro');
    await signIn();
    await waitFor(() => expect(calls.notify).toHaveBeenLastCalledWith('Trovolve stopped answering.', 'error'));
  });
});
