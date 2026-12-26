import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import React from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { PlaceContext } from '../../../components/phone/Screens';
import { SubscriptionScreen } from '../../../components/phone/Subscription';
import type { PlanDto } from '../../../types';
import { OFFERS, plan } from '../../fixtures';
import { frame, inFrame } from './frame';

const api = vi.hoisted(() => ({ useAccount: vi.fn(), buyPlan: vi.fn(), restorePurchases: vi.fn(), manageSubscription: vi.fn() }));
vi.mock('../../../lib/apiClient', async importOriginal => ({ ...(await importOriginal<typeof import('../../../lib/apiClient')>()), ...api }));

const calls = { onRemind: vi.fn(), notify: vi.fn(), onTerms: vi.fn(), onPrivacy: vi.fn(), onBack: vi.fn(), onBought: vi.fn() };

beforeEach(() => {
  Object.values(api).forEach(f => f.mockReset());
  Object.values(calls).forEach(f => f.mockReset());
  api.useAccount.mockReturnValue({});
  vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-11-12T10:00:00Z') });
});

function show(given: PlanDto, platform: 'ios' | 'android' = 'ios', remind = true) {
  return inFrame(<SubscriptionScreen plan={given} remind={remind} {...calls} />, frame(platform));
}
const page = () => screen.getByRole('dialog', { name: 'Subscription' });

const TRIAL = plan({ tier: 'trial', kind: 'yearly', started: '2026-11-10T12:00:00Z', until: '2026-11-17T12:00:00Z', leftToday: null });
const YEARLY = plan({ tier: 'pro', kind: 'yearly', started: '2025-11-17T12:00:00Z', until: '2027-11-17T12:00:00Z', leftToday: null });

describe('on the free plan', () => {
  it('says the removals left today, compares Free with Pro, and offers the four plans, the yearly one chosen', () => {
    show(plan());
    const p = page();
    expect(p).toHaveTextContent('Trovolve Free38 of 50free removals left today');
    expect(within(p).getByRole('progressbar', { name: 'Free removals left today' })).toHaveAttribute('aria-valuenow', '38');
    const rows = within(p).getAllByRole('row').map(r => r.textContent);
    expect(rows).toEqual([
      'What you getFreePro', 'Full scan and Swipe to cleanYesYes', 'Removals each day50Unlimited', 'Backups each day10Unlimited', 'Send photos to your computerYesYes', 'Cloud storage and your own servers–NoYes', 'Automatic backup–NoYes',
      'Video compression–NoYes', 'Search what is in photos–NoYes', 'Fix dates and places–NoYes', 'Hidden vault–NoYes',
    ]);
    const plans = within(within(p).getByRole('radiogroup', { name: 'Choose a plan' })).getAllByRole('radio');
    expect(plans.map(r => r.textContent)).toEqual([
      'YearlySave 16%7-day free trial, then $29.99 a year.$29.99', 'MonthlyBilled every month$2.99', 'Family yearlySave 16%Pro for up to 6 people, billed every year$39.99', 'Family monthlyPro for up to 6 people, billed every month$3.99',
    ]);
    expect(within(p).getByRole('button', { name: 'Start 7-day free trial' })).toBeInTheDocument();
    expect(p).toHaveTextContent('Free for 7 days, then $29.99 a year. We remind you 2 days before the trial ends. Cancel any time in Settings.');
    // Tied to the store's account; the computer is Pro through a phone paired with it, and comes from the web site (Jamie, 2026-11-20).
    expect(p).toHaveTextContent('One purchase covers Trovolve on every iPhone and iPad signed in to the same Apple Account, and on the computers you pair with them. Trovolve for Mac and PC is coming soon.');
  });

  it('chooses the first plan the store prices when it does not price the yearly one', () => {
    show(plan({ offers: OFFERS.filter(o => o.kind === 'monthly') }));
    expect(within(page()).getByRole('button', { name: 'Subscribe for $2.99 a month' })).toBeInTheDocument();
  });

  it('buys the plan chosen, saying how it went', async () => {
    vi.useRealTimers();
    api.buyPlan.mockResolvedValueOnce({ outcome: 'bought', plan: plan({ tier: 'family' }) });
    show(plan({ leftToday: null }));
    await userEvent.click(screen.getByRole('radio', { name: /^Family yearly/ }));
    await userEvent.click(screen.getByRole('button', { name: 'Start Family for $39.99 a year' }));
    expect(api.buyPlan).toHaveBeenCalledExactlyOnceWith('family');
    expect(calls.notify).toHaveBeenLastCalledWith('Trovolve Family is on.', 'ok');
    expect(calls.onBought).toHaveBeenCalledOnce();

    api.buyPlan.mockResolvedValueOnce({ outcome: 'pending', plan: plan() });
    await userEvent.click(screen.getByRole('button', { name: 'Start Family for $39.99 a year' }));
    expect(calls.notify).toHaveBeenLastCalledWith('The purchase is waiting for approval. Pro turns on once it is approved.', 'info');
    api.buyPlan.mockResolvedValueOnce({ outcome: 'cancelled', plan: plan() });
    await userEvent.click(screen.getByRole('button', { name: 'Start Family for $39.99 a year' }));
    api.buyPlan.mockRejectedValueOnce(new Error('Google Play could not be reached. Try again.'));
    await userEvent.click(screen.getByRole('button', { name: 'Start Family for $39.99 a year' }));
    expect(calls.notify).toHaveBeenLastCalledWith('Google Play could not be reached. Try again.', 'error');
    api.buyPlan.mockRejectedValueOnce('no answer');
    await userEvent.click(screen.getByRole('button', { name: 'Start Family for $39.99 a year' }));
    expect(calls.notify).toHaveBeenLastCalledWith('no answer', 'error');
    expect(calls.notify).toHaveBeenCalledTimes(4);
  });

  it("shows product.json's prices while the store has priced nothing, and says buying is not available yet", async () => {
    vi.useRealTimers();
    inFrame(<SubscriptionScreen plan={plan({ offers: [] })} remind reason="backups" {...calls} />, frame());
    expect(page()).toHaveTextContent('The free plan backs up 10 photos and videos a day. Pro backs up everything at once.');
    expect(within(page()).getAllByRole('radio').map(r => r.textContent?.slice(0, 7))).toEqual(['YearlyS', 'Monthly', 'Family ', 'Family ']);
    await userEvent.click(within(page()).getByRole('button', { name: 'Start 7-day free trial' }));
    expect(calls.notify).toHaveBeenLastCalledWith('Buying Pro is not available in this version of Trovolve yet.', 'info');
    expect(api.buyPlan).not.toHaveBeenCalled();
  });
});

describe('on a trial', () => {
  it('says the days left, the reminder and the renewal on a timeline, with the reminder on, and Manage in the store', async () => {
    show(TRIAL);
    const p = page();
    expect(p).toHaveTextContent('Trovolve Pro trial5 days leftThen $29.99 a year, unless you cancel');
    expect(within(p).getByRole('list', { name: 'Your trial' }).textContent).toBe('Nov 10Trial startedNov 15We remind youNov 17Renews at $29.99 a year');
    const remind = within(p).getByRole('switch', { name: 'Remind me 2 days before it ends A notification on Nov 15' });
    expect(remind).toBeChecked();
    vi.useRealTimers();
    await userEvent.click(remind);
    expect(calls.onRemind).toHaveBeenCalledExactlyOnceWith(false);
    expect(within(p).getByRole('region', { name: 'Your trial includes' })).toHaveTextContent(
      'Unlimited removals every dayAutomatic backup and video compressionSearch for what is in photosFix dates and places, and the hidden vault');
    await userEvent.click(within(p).getByRole('button', { name: 'Manage in App Store' }));
    expect(api.manageSubscription).toHaveBeenCalledOnce();
    expect(p).toHaveTextContent('To cancel, use Manage. You keep Pro until Nov 17.');
  });

  it('leaves out what the store has not said: the start, the end, the price', () => {
    show(plan({ tier: 'trial', kind: 'yearly', offers: [], store: 'Google Play' }), 'android', false);
    const p = page();
    expect(p).toHaveTextContent('Trovolve Pro trial');
    expect(within(p).queryByText(/days? left/)).not.toBeInTheDocument();
    expect(within(p).queryByRole('list', { name: 'Your trial' })).not.toBeInTheDocument();
    expect(within(p).getByRole('switch', { name: 'Remind me 2 days before it ends' })).not.toBeChecked();
    expect(within(p).getByRole('button', { name: 'Manage in Google Play' })).toBeInTheDocument();
    expect(p).toHaveTextContent('To cancel, use Manage.');
    expect(p).not.toHaveTextContent('You keep Pro until');
  });

  it('says 1 day on the last day, and a renewal with no price known, with no reminder whose day has passed', () => {
    show(plan({ tier: 'trial', kind: 'yearly', until: '2026-11-12T20:00:00Z', offers: [] }));
    expect(page()).toHaveTextContent('1 day left');
    expect(within(page()).getByRole('list', { name: 'Your trial' }).textContent).toBe('Nov 12Renews');
    expect(within(page()).getByRole('switch', { name: 'Remind me 2 days before it ends' })).toBeInTheDocument();
  });

  it('reminds as many days before the end as product.json says, and of nothing when that is before the trial began', () => {
    const { again } = show({ ...TRIAL, trialReminderDays: 1 });
    expect(within(page()).getByRole('list', { name: 'Your trial' }).textContent).toBe('Nov 10Trial startedNov 16We remind youNov 17Renews at $29.99 a year');
    expect(within(page()).getByRole('switch', { name: 'Remind me 1 day before it ends A notification on Nov 16' })).toBeInTheDocument();
    again(<SubscriptionScreen plan={{ ...TRIAL, trialReminderDays: 10 }} remind {...calls} />);
    expect(within(page()).getByRole('list', { name: 'Your trial' }).textContent).toBe('Nov 10Trial startedNov 17Renews at $29.99 a year');
    expect(within(page()).getByRole('switch', { name: 'Remind me 10 days before it ends' })).toBeInTheDocument();
  });
});

describe('cancelled', () => {
  it('says a trial ends, then the free plan, and reminds before it ends', () => {
    show({ ...TRIAL, renews: false });
    const p = page();
    expect(p).toHaveTextContent('Trovolve Pro trial5 days leftCancelled: then the free plan');
    expect(within(p).getByRole('list', { name: 'Your trial' }).textContent).toBe('Nov 10Trial startedNov 15We remind youNov 17Ends, then the free plan');
  });

  it('says a paid plan ends rather than renews, and reminds before it ends', () => {
    show(plan({ tier: 'pro', kind: 'monthly', until: '2026-12-01T12:00:00Z', leftToday: null, renews: false }));
    expect([...page().querySelectorAll('dl > div')].map(d => d.textContent)[0]).toBe('EndsDec 1, 2026');
    expect(within(page()).getByRole('switch', { name: 'Remind me 5 days before it ends A notification on Nov 26' })).toBeChecked();
  });
});

describe('on Pro or Family', () => {
  it('says the plan, when it renews, its price, where it is billed and what it covers, with the current plan marked', async () => {
    vi.useRealTimers();
    show(YEARLY);
    const p = page();
    expect(p).toHaveTextContent('Trovolve ProYearly planActive');
    expect([...p.querySelectorAll('dl > div')].map(d => d.textContent)).toEqual(['RenewsNov 17, 2027', 'Price$29.99 a year', 'Billed throughApp Store', 'CoversPhone, tablet and computer']);
    const plans = within(within(p).getByRole('radiogroup', { name: 'Change plan' })).getAllByRole('radio');
    expect(plans.map(r => r.textContent)).toEqual([
      'YearlyCurrent7-day free trial, then $29.99 a year.$29.99', 'MonthlyBilled every month$2.99', 'Family yearlyPro for up to 6 people, billed every year$39.99', 'Family monthlyPro for up to 6 people, billed every month$3.99',
    ]);
    expect(p).toHaveTextContent('Cancel any time in App Store. You keep Pro until the end of the period you paid for.');
    await userEvent.click(within(p).getByRole('button', { name: 'Manage in App Store' }));
    expect(api.manageSubscription).toHaveBeenCalledOnce();

    await userEvent.click(plans[1]);
    expect(p).toHaveTextContent('The change is handled by App Store. Unused time on your current plan is credited.');
    api.buyPlan.mockResolvedValueOnce({ outcome: 'bought', plan: plan({ tier: 'pro', kind: 'monthly' }) });
    await userEvent.click(within(p).getByRole('button', { name: 'Switch to Monthly for $2.99' }));
    expect(api.buyPlan).toHaveBeenCalledExactlyOnceWith('monthly');
    expect(calls.notify).toHaveBeenLastCalledWith('You are now on the Monthly plan.', 'ok');
  });

  it('says a monthly plan its price a month', () => {
    const { again } = show(plan({ tier: 'pro', kind: 'yearly', leftToday: null }));
    again(<SubscriptionScreen plan={plan({ tier: 'pro', kind: 'monthly', until: '2026-12-01T12:00:00Z' })} remind {...calls} />);
    expect([...page().querySelectorAll('dl > div')].map(d => d.textContent)).toEqual(['RenewsDec 1, 2026', 'Price$2.99 a month', 'Billed throughApp Store', 'CoversPhone, tablet and computer']);
  });

  it('reminds as many days before it renews as product.json says, turned off by its switch, and says no day once it has passed', async () => {
    const monthly = plan({ tier: 'pro', kind: 'monthly', until: '2026-12-01T12:00:00Z', leftToday: null });
    const { again } = show(monthly);
    const remind = within(page()).getByRole('switch', { name: 'Remind me 5 days before it renews A notification on Nov 26' });
    expect(remind).toBeChecked();
    vi.useRealTimers();
    await userEvent.click(remind);
    expect(calls.onRemind).toHaveBeenCalledExactlyOnceWith(false);
    again(<SubscriptionScreen plan={{ ...monthly, until: '2026-01-01T12:00:00Z', monthlyReminderDays: 1 }} remind={false} {...calls} />);
    expect(within(page()).getByRole('switch', { name: 'Remind me 1 day before it renews' })).not.toBeChecked();
    // A yearly plan, or Family, by the days a yearly plan is given.
    again(<SubscriptionScreen plan={{ ...monthly, kind: 'family', tier: 'family', until: '2027-11-17T12:00:00Z' }} remind {...calls} />);
    expect(within(page()).getByRole('switch', { name: 'Remind me 10 days before it renews A notification on Nov 7' })).toBeChecked();
  });

  it('names Family for what it covers, and a plan with no kind or price as best it can', () => {
    const { again } = show(plan({ tier: 'family', kind: 'family', until: '2027-11-17T12:00:00Z', store: 'Google Play' }), 'android');
    expect(page()).toHaveTextContent('Trovolve FamilyFamily yearly planActive');
    expect([...page().querySelectorAll('dl > div')].map(d => d.textContent)).toEqual(['RenewsNov 17, 2027', 'Price$39.99 a year', 'Billed throughGoogle Play', 'CoversUp to 6 people']);
    expect(within(page()).getByRole('radio', { name: /^Family yearlyCurrent/ })).toHaveAttribute('aria-checked', 'true');
    // Family paid every month: its own price and reminder; one the store did not name is taken for the yearly one.
    again(<SubscriptionScreen key="monthly" plan={plan({ tier: 'family', kind: 'familyMonthly', until: '2026-12-17T12:00:00Z' })} remind {...calls} />);
    expect([...page().querySelectorAll('dl > div')].map(d => d.textContent)).toEqual(['RenewsDec 17, 2026', 'Price$3.99 a month', 'Billed throughApp Store', 'CoversUp to 6 people']);
    expect(within(page()).getByRole('radio', { name: /^Family monthlyCurrent/ })).toHaveAttribute('aria-checked', 'true');
    expect(within(page()).getByRole('switch', { name: 'Remind me 5 days before it renews A notification on Dec 12' })).toBeChecked();
    again(<SubscriptionScreen key="family" plan={plan({ tier: 'family', kind: null })} remind {...calls} />);
    expect(page()).toHaveTextContent('Family yearly plan');
    again(<SubscriptionScreen key="unnamed" plan={plan({ tier: 'pro', kind: null, offers: [], store: 'Google Play' })} remind {...calls} />, frame('android'));
    expect(page()).toHaveTextContent('Yearly plan');
    expect([...page().querySelectorAll('dl > div')].map(d => d.textContent)).toEqual(['Billed throughGoogle Play', 'CoversPhone, tablet and computer']);
    expect(within(page()).getByRole('button', { name: 'Manage in Google Play' })).toBeInTheDocument();
  });
});

describe('every state', () => {
  it('restores purchases, saying what was found in the platform words', async () => {
    vi.useRealTimers();
    api.restorePurchases.mockResolvedValueOnce(plan());
    const { again } = show(plan());
    await userEvent.click(screen.getByRole('button', { name: 'Restore purchases' }));
    expect(calls.notify).toHaveBeenLastCalledWith('Checked the App Store. No earlier purchases found for this Apple Account.', 'info');
    api.restorePurchases.mockResolvedValueOnce(plan({ tier: 'pro' }));
    await userEvent.click(screen.getByRole('button', { name: 'Restore purchases' }));
    expect(calls.notify).toHaveBeenLastCalledWith('Purchases restored. Pro is on.', 'ok');
    again(<SubscriptionScreen plan={plan({ store: 'Google Play' })} remind {...calls} />, frame('android'));
    api.restorePurchases.mockResolvedValueOnce(plan());
    await userEvent.click(screen.getByRole('button', { name: 'Restore purchases' }));
    expect(calls.notify).toHaveBeenLastCalledWith('Checked Google Play. No earlier purchases found for this Google account.', 'info');
    expect(page()).toHaveTextContent('on every phone and tablet signed in to the same Google account, and on the computers you pair with them.');
  });

  it('says why the store\'s own page could not be opened', async () => {
    vi.useRealTimers();
    api.manageSubscription.mockRejectedValueOnce(new Error('The App Store did not open.')).mockRejectedValueOnce('no answer');
    show(YEARLY);
    await userEvent.click(screen.getByRole('button', { name: 'Manage in App Store' }));
    expect(calls.notify).toHaveBeenLastCalledWith('The App Store did not open.', 'error');
    await userEvent.click(screen.getByRole('button', { name: 'Manage in App Store' }));
    expect(calls.notify).toHaveBeenLastCalledWith('no answer', 'error');
  });

  it('offers signing in to somebody not signed in, and covers every device of the account', async () => {
    vi.useRealTimers();
    api.useAccount.mockReturnValue({ data: { available: true, email: null } });
    const { again } = show(plan());
    expect(page()).toHaveTextContent('One purchase covers Trovolve on every phone, tablet and computer signed in to your Trovolve account, and on the computers you pair with them.');
    await userEvent.click(within(page()).getByRole('button', { name: 'Sign in' }));
    expect(screen.getByRole('dialog', { name: 'Account' })).toHaveTextContent('Sign in to your Trovolve account to have its plan on this iPhone.');
    // Escape is the sign-in screen's alone.
    await userEvent.keyboard('{Escape}');
    expect(calls.onBack).not.toHaveBeenCalled();
    api.useAccount.mockReturnValue({ data: { available: true, email: 'jo@example.com' } });
    again(<SubscriptionScreen key="in" plan={plan()} remind {...calls} />);
    expect(within(page()).queryByRole('button', { name: 'Sign in' })).toBeNull();
  });

  it.each([
    ['signIn', 'You have bought a plan, but this iPhone is not signed in to your Trovolve account. Sign in, and the plan is on.'],
    ['otherAccount', 'The plan bought with this Apple Account belongs to another Trovolve account. To use it, sign out in Settings, then sign in to that account.'],
    ['account', 'You have bought a plan, but Trovolve could not reach your account to turn it on. It tries again by itself.'],
  ] as const)('says why a plan paid for is not on: %s', async (waits, words) => {
    vi.useRealTimers();
    show(plan({ waits }));
    expect(page()).toHaveTextContent(words);
    const button = within(page()).queryByRole('button', { name: 'Sign in' });
    expect(button !== null).toBe(waits === 'signIn');
    if (button) await userEvent.click(button);
    expect(screen.queryByRole('dialog', { name: 'Account' }) !== null).toBe(waits === 'signIn');
  });

  it('sends the person to the store a plan was bought in when that is not this phone\'s, and offers nothing to change here', () => {
    const { again } = show({ ...YEARLY, boughtIn: 'Google Play' });
    expect([...page().querySelectorAll('dl > div')].map(d => d.textContent)).toEqual(['RenewsNov 17, 2027', 'Billed throughGoogle Play', 'CoversPhone, tablet and computer']);
    expect(page()).toHaveTextContent('Bought in Google Play. Change or cancel it there, on a device signed in to that store.');
    expect(within(page()).queryByRole('radiogroup')).toBeNull();
    expect(within(page()).queryByRole('button', { name: /Manage|Switch/ })).toBeNull();
    again(<SubscriptionScreen key="trial" plan={{ ...TRIAL, store: 'Google Play', boughtIn: 'App Store' }} remind {...calls} />, frame('android'));
    expect(page()).toHaveTextContent('Bought in the App Store. Change or cancel it there, on a device signed in to that store.');
  });

  it('says a plan no store sold comes with the account', () => {
    show(plan({ tier: 'pro', kind: null, boughtIn: null, leftToday: null }));
    expect(page()).toHaveTextContent('Trovolve ProWith your Trovolve accountActive');
    expect([...page().querySelectorAll('dl > div')].map(d => d.textContent)).toEqual(['CoversPhone, tablet and computer']);
    expect(within(page()).queryByRole('switch')).toBeNull();
    expect(page()).not.toHaveTextContent('Bought in');
  });

  it('opens the terms and the privacy policy, and goes back to Settings by its button or Escape', async () => {
    vi.useRealTimers();
    show(YEARLY);
    await userEvent.click(screen.getByRole('button', { name: 'Terms' }));
    await userEvent.click(screen.getByRole('button', { name: 'Privacy policy' }));
    expect(calls.onTerms).toHaveBeenCalledOnce();
    expect(calls.onPrivacy).toHaveBeenCalledOnce();
    await userEvent.keyboard('a');
    expect(calls.onBack).not.toHaveBeenCalled();
    await userEvent.click(screen.getByRole('button', { name: 'Back' }));
    await userEvent.keyboard('{Escape}');
    expect(calls.onBack).toHaveBeenCalledTimes(2);
  });
});

describe('beside Settings on a tablet (T5)', () => {
  const beside = (given: PlanDto) => inFrame(<PlaceContext.Provider value><SubscriptionScreen plan={given} remind {...calls} /></PlaceContext.Provider>, frame('ios', { tablet: true }));

  it('on the free plan sets Free beside Pro and the plans side by side, the button and the links under the plans, with no way back', async () => {
    beside(plan());
    const p = screen.getByRole('region', { name: 'Subscription' });
    expect(within(p).queryByRole('button', { name: 'Back' })).not.toBeInTheDocument();
    const side = within(p).getByRole('radiogroup', { name: 'Choose a plan' }).closest('.grid')!;
    expect(side.firstElementChild!.tagName).toBe('TABLE');
    await userEvent.click(within(p).getByRole('radio', { name: /^Monthly/ }));
    expect(within(p).getByRole('button', { name: 'Subscribe for $2.99 a month' })).toBeInTheDocument();
    expect(within(p).getByRole('button', { name: 'Restore purchases' })).toBeInTheDocument();
  });

  it('on Pro is the phone\'s page, its foot at the pane\'s foot, with no way back', () => {
    beside(YEARLY);
    const p = screen.getByRole('region', { name: 'Subscription' });
    expect(within(p).queryByRole('button', { name: 'Back' })).not.toBeInTheDocument();
    expect(within(p).getByRole('button', { name: 'Manage in App Store' }).parentElement).toHaveClass('border-t');
  });
});
