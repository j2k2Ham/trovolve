import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import React from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { hiddenEndedLine, usePlanEnding } from '../../../components/phone/PlanEnding';
import type { PlanDto, VaultDto } from '../../../types';
import { plan } from '../../fixtures';
import { frame, inFrame } from './frame';

const api = vi.hoisted(() => ({ useVault: vi.fn(), endVault: vi.fn(), planCancellationTold: vi.fn() }));
vi.mock('../../../lib/apiClient', async importOriginal => ({ ...(await importOriginal<typeof import('../../../lib/apiClient')>()), ...api }));

const calls = { notify: vi.fn(), onSubscription: vi.fn(), onHidden: vi.fn() };
let vault: VaultDto | undefined;
const held = (stage: VaultDto['stage'], count: number): VaultDto => ({ stage, count, notBackedUp: 0, computer: null, items: [], restore: null });
const DAY = 86_400_000;

beforeEach(() => {
  localStorage.clear();
  Object.values(calls).forEach(f => f.mockReset());
  api.endVault.mockReset().mockResolvedValue(null);
  api.planCancellationTold.mockReset().mockResolvedValue(undefined);
  vault = undefined;
  api.useVault.mockReset().mockImplementation(() => ({ data: vault }));
});

function Ending({ given, ready = true, launched = true }: { readonly given: PlanDto | undefined; readonly ready?: boolean; readonly launched?: boolean }) {
  return <>{usePlanEnding({ ready, launched, plan: given, ...calls })}</>;
}

const ending = (more: Partial<PlanDto> = {}) => plan({ tier: 'pro', kind: 'monthly', until: new Date(Date.now() + 3 * DAY + 60_000).toISOString(), renews: false, ...more });

describe('once Pro has ended', () => {
  it('turns Hidden off as Trovolve opens on the free plan, saying how many items are back', async () => {
    vault = held('locked', 3);
    api.endVault.mockResolvedValueOnce(3);
    render(<Ending given={plan()} />);
    await waitFor(() => expect(calls.notify).toHaveBeenCalledWith('Pro has ended, so Hidden is off. Its 3 items are back in your library.', 'ok'));
    expect(api.endVault).toHaveBeenCalledOnce();
  });

  it('says nothing when nothing changed, and what went wrong', async () => {
    vault = held('open', 0);
    const { rerender } = render(<Ending given={plan()} />);
    await waitFor(() => expect(api.endVault).toHaveBeenCalledOnce());
    expect(calls.notify).not.toHaveBeenCalled();
    api.endVault.mockRejectedValueOnce(new Error('Photos would not take IMG_1.JPG back.'));
    rerender(<Ending given={plan({ tier: 'pro' })} />);
    rerender(<Ending given={plan()} />);
    await waitFor(() => expect(calls.notify).toHaveBeenCalledWith('Photos would not take IMG_1.JPG back.', 'error'));
    api.endVault.mockRejectedValueOnce('gone');
    rerender(<Ending given={plan({ tier: 'pro' })} />);
    rerender(<Ending given={plan()} />);
    await waitFor(() => expect(calls.notify).toHaveBeenCalledWith('gone', 'error'));
  });

  it('leaves a vault alone while Pro stands, when it is off, and before it is known', () => {
    vault = held('open', 2);
    const { rerender } = render(<Ending given={plan({ tier: 'trial' })} />);
    vault = held('off', 0);
    rerender(<Ending given={plan()} />);
    vault = undefined;
    rerender(<Ending given={plan()} />);
    expect(api.endVault).not.toHaveBeenCalled();
  });

  it('says one item, and none', () => {
    expect([0, 1, 2400].map(hiddenEndedLine)).toEqual([
      'Pro has ended, so Hidden is off.', 'Pro has ended, so Hidden is off. Its 1 item is back in your library.', 'Pro has ended, so Hidden is off. Its 2,400 items are back in your library.',
    ]);
  });
});

describe('while a cancelled plan ends', () => {
  it('says at launch when it ends, what the free plan allows and that Hidden turns off, once a day, with Keep Pro and Open Hidden', async () => {
    vault = held('locked', 12);
    const { again } = inFrame(<Ending given={ending()} />, frame('ios'));
    const sheet = screen.getByRole('dialog', { name: 'Trovolve Pro ends in 3 days' });
    expect(sheet).toHaveTextContent('Then you are on the free plan: 50 removals and 10 backups a day.');
    expect(sheet).toHaveTextContent('Hidden then turns off, and its 12 items go back to your library. They are then no longer locked. To choose what happens to each, unhide or delete them before then.');
    await userEvent.click(within(sheet).getByRole('button', { name: 'Open Hidden' }));
    expect(calls.onHidden).toHaveBeenCalledOnce();
    expect(screen.queryByRole('dialog', { name: /ends in/ })).not.toBeInTheDocument();
    again(<Ending given={ending({ kind: 'yearly' })} />);
    expect(screen.queryByRole('dialog', { name: /ends in/ })).not.toBeInTheDocument();
    // The next day it is said again.
    localStorage.setItem('trovolve-plan-ending-shown', 'a day before');
    again(<Ending key="next day" given={ending()} />);
    await userEvent.click(within(screen.getByRole('dialog', { name: 'Trovolve Pro ends in 3 days' })).getByRole('button', { name: 'Keep Pro' }));
    expect(calls.onSubscription).toHaveBeenCalledOnce();
    expect(localStorage.getItem('trovolve-plan-ending-shown')).toBe(new Date().toDateString());
  });

  it("says a trial's end with nothing hidden, and Not now puts it away for the day", async () => {
    vault = held('off', 0);
    inFrame(<Ending given={ending({ tier: 'trial', kind: 'yearly', until: new Date(Date.now() + DAY + 60_000).toISOString() })} />, frame('android'));
    const sheet = screen.getByRole('dialog', { name: 'Your free trial ends in 1 day' });
    expect(sheet).not.toHaveTextContent('Hidden');
    expect(within(sheet).queryByRole('button', { name: 'Open Hidden' })).not.toBeInTheDocument();
    await userEvent.click(within(sheet).getByRole('button', { name: 'Not now' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(calls.onSubscription).not.toHaveBeenCalled();
  });

  it('says nothing before the reminder days, while it renews, before the page is ready, or with no plan', () => {
    vault = held('open', 2);
    const { again } = inFrame(<Ending given={ending({ until: new Date(Date.now() + 20 * DAY).toISOString() })} />);
    again(<Ending given={ending({ renews: true })} />);
    again(<Ending given={ending()} ready={false} />);
    again(<Ending given={undefined} />);
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });
});

describe('once a plan is cancelled', () => {
  const END = new Date(2099, 0, 4, 12).toISOString();
  const CANCELLED = 'Your subscription is cancelled. You will continue to have access until January 4, 2099.';
  const cancelled = (more: Partial<PlanDto> = {}) => ending({ until: END, tellCancelled: true, ...more });

  it('says so once, with what becomes of Hidden, once the launch has gone and what Hidden holds is known', () => {
    const { rerender } = render(<Ending given={cancelled()} />);
    vault = held('locked', 12);
    rerender(<Ending given={cancelled()} launched={false} />);
    expect(calls.notify).not.toHaveBeenCalled();
    rerender(<Ending given={cancelled()} />);
    rerender(<Ending given={cancelled()} ready={false} />);
    rerender(<Ending given={cancelled()} />);
    expect(calls.notify.mock.calls).toEqual([[`${CANCELLED} Hidden then turns off, and its 12 items go back to your library.`, 'info']]);
    expect(api.planCancellationTold).toHaveBeenCalledOnce();
  });

  it('says it again only after the plan renewed and was cancelled once more', () => {
    vault = held('off', 0);
    const { rerender } = render(<React.StrictMode><Ending given={cancelled()} /></React.StrictMode>);
    rerender(<React.StrictMode><Ending given={cancelled({ tellCancelled: false })} /></React.StrictMode>);
    expect(calls.notify.mock.calls).toEqual([[CANCELLED, 'info']]);
    rerender(<React.StrictMode><Ending given={cancelled()} /></React.StrictMode>);
    expect(calls.notify).toHaveBeenCalledTimes(2);
  });

  it('calls a trial a trial, does not wait for a Hidden that cannot be asked, and says when the service did not hear', async () => {
    api.useVault.mockReturnValue({ data: undefined, error: new Error('no') });
    api.planCancellationTold.mockRejectedValueOnce(new Error('The service did not answer.'));
    const { unmount } = render(<Ending given={cancelled({ tier: 'trial', kind: 'yearly' })} />);
    expect(calls.notify).toHaveBeenCalledWith('Your free trial is cancelled. You will continue to have access until January 4, 2099.', 'info');
    await waitFor(() => expect(calls.notify).toHaveBeenCalledWith('The service did not answer.', 'error'));
    unmount();
    api.planCancellationTold.mockRejectedValueOnce('gone');
    render(<Ending given={cancelled()} />);
    await waitFor(() => expect(calls.notify).toHaveBeenCalledWith('gone', 'error'));
  });

  it('is said by the message at launch where that is due, and not in a message beside it', async () => {
    vault = held('locked', 2);
    inFrame(<Ending given={ending({ tellCancelled: true })} />, frame('ios'));
    const sheet = screen.getByRole('dialog', { name: 'Trovolve Pro ends in 3 days' });
    expect(sheet).toHaveTextContent(/Your subscription is cancelled\. You will continue to have access until \w+ \d+, \d{4}\./);
    expect(api.planCancellationTold).not.toHaveBeenCalled();
    await userEvent.click(within(sheet).getByRole('button', { name: 'Not now' }));
    expect(api.planCancellationTold).toHaveBeenCalledOnce();
    expect(calls.notify).not.toHaveBeenCalled();
  });
});
