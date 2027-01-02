import { describe, expect, it } from 'vitest';
import {
  comparison, contextLine, daysBefore, daysLeft, forSale, hiddenEndsLine, largest, limitLine, NOT_FOR_SALE, offeredPlans, overLimit, planDate, planDay, planEnding, planLine, planName, planTitle, priceOf, proHere, refusal, theStore,
} from '../../lib/plan';
import type { AccountDto } from '../../types';
import { OFFERS, plan } from '../fixtures';

describe('Pro on a computer', () => {
  it('comes with the account it is signed in to, so says how, by whether it is', () => {
    const account = { available: true, email: null } as AccountDto;
    expect(proHere(account)).toBe('To use Pro here, sign in under Settings, Account, or pair a phone or tablet that is signed in.');
    expect(proHere({ ...account, email: 'jo@example.com' })).toBe('Get it in Trovolve on a phone or tablet signed in to the same account, and this computer has it too.');
    expect(proHere({ ...account, available: false })).toBe('');
    expect(proHere()).toBe('');
    const pro = Object.assign(new Error('Part of Pro.'), { status: 402 });
    expect(refusal(pro, 'Part of Pro.', account)).toBe('Part of Pro. To use Pro here, sign in under Settings, Account, or pair a phone or tablet that is signed in.');
    expect(refusal(pro, 'Part of Pro.')).toBe('Part of Pro.');
    expect(refusal(new Error('The disk is full.'), 'The disk is full.', account)).toBe('The disk is full.');
  });
});

describe('the plans for sale', () => {
  it('are named, priced and worded as the design has them, every number from the store', () => {
    expect(offeredPlans(plan(), true)).toEqual([
      {
        kind: 'yearly', name: 'Yearly', sub: '7-day free trial, then $29.99 a year.', price: '$29.99', badge: 'Save 16%', button: 'Start 7-day free trial',
        fine: 'Free for 7 days, then $29.99 a year. We remind you 2 days before the trial ends. Cancel any time in Settings.',
      },
      { kind: 'monthly', name: 'Monthly', sub: 'Billed every month', price: '$2.99', button: 'Subscribe for $2.99 a month', fine: 'Renews every month. We remind you 5 days before it renews. Cancel any time in Settings.' },
      { kind: 'family', name: 'Family yearly', sub: 'Pro for up to 6 people, billed every year', price: '$39.99', badge: 'Save 16%', button: 'Start Family for $39.99 a year', fine: 'Renews every year. We remind you 10 days before it renews. Cancel any time in Settings.' },
      { kind: 'familyMonthly', name: 'Family monthly', sub: 'Pro for up to 6 people, billed every month', price: '$3.99', button: 'Start Family for $3.99 a month', fine: 'Renews every month. We remind you 5 days before it renews. Cancel any time in Settings.' },
    ]);
  });

  it('leave Family out where it is not offered, and any plan the store has not priced', () => {
    expect(offeredPlans(plan(), false).map(p => p.kind)).toEqual(['yearly', 'monthly']);
    expect(offeredPlans(plan({ offers: OFFERS.slice(1) }), true).map(p => p.kind)).toEqual(['monthly', 'family', 'familyMonthly']);
  });

  it("show product.json's prices until the store has priced any, and say then that nothing can be bought yet", () => {
    expect(offeredPlans(plan({ offers: [], listPrices: OFFERS.map(o => ({ ...o, price: `list ${o.price}` })) }), true).map(p => p.price)).toEqual(['list $29.99', 'list $2.99', 'list $39.99', 'list $3.99']);
    expect(offeredPlans(plan({ offers: [] }), false).map(p => p.kind)).toEqual(['yearly', 'monthly']);
    expect([forSale(plan()), forSale(plan({ offers: [] }))]).toEqual([true, false]);
    expect(NOT_FOR_SALE).toBe('Buying Pro is not available in this version of Trovolve yet.');
  });

  it('say no saving without a monthly price to compare with, in the same currency, or when there is none', () => {
    expect(offeredPlans(plan({ offers: [OFFERS[0]] }), false)[0].badge).toBeUndefined();
    expect(offeredPlans(plan({ offers: [OFFERS[0], { ...OFFERS[1], currency: 'EUR' }] }), false)[0].badge).toBeUndefined();
    expect(offeredPlans(plan({ offers: [{ ...OFFERS[0], amount: 40 }, OFFERS[1]] }), false)[0].badge).toBeUndefined();
    expect(offeredPlans(plan({ offers: [{ kind: 'yearly', price: '€24,99', amount: 24.99, currency: 'EUR' }] }), false)[0].sub).toBe('7-day free trial, then €24,99 a year.');
  });

  it("say how many days before a trial ends or a plan renews its reminder comes", () => {
    expect(offeredPlans(plan({ trialReminderDays: 1, monthlyReminderDays: 1, yearlyReminderDays: 3 }), true).map(p => p.fine)).toEqual([
      'Free for 7 days, then $29.99 a year. We remind you 1 day before the trial ends. Cancel any time in Settings.', 'Renews every month. We remind you 1 day before it renews. Cancel any time in Settings.',
      'Renews every year. We remind you 3 days before it renews. Cancel any time in Settings.', 'Renews every month. We remind you 1 day before it renews. Cancel any time in Settings.',
    ]);
    expect([daysBefore(10), daysBefore(1)]).toEqual(['10 days', '1 day']);
  });

  it('are called by their names', () => {
    expect((['yearly', 'monthly', 'family', 'familyMonthly'] as const).map(planName)).toEqual(['Yearly', 'Monthly', 'Family yearly', 'Family monthly']);
  });
});

describe('the Pro sheet', () => {
  it('says why it opened, for each way in', () => {
    const p = plan();
    expect(contextLine({ reason: 'limit', count: 5998, label: 'items' }, p)).toBe('You chose 5,998 items. The free plan deletes 50 items a day, and you have 38 left today.');
    expect(contextLine({ reason: 'limit' }, p)).toBe('You chose 0 items. The free plan deletes 50 items a day, and you have 38 left today.');
    expect(contextLine({ reason: 'limit', count: 1, label: 'similar shots' }, plan({ leftToday: 0 }))).toBe("You have used today's 50 free removals. More are available tomorrow.");
    expect(contextLine({ reason: 'limit', count: 1 }, p)).toBe('You chose 1 item. The free plan deletes 50 items a day, and you have 38 left today.');
    expect(contextLine({ reason: 'limit', count: 1, label: 'duplicates' }, p)).toBe('You chose 1 duplicate. The free plan deletes 50 items a day, and you have 38 left today.');
    expect(contextLine({ reason: 'limit', count: 3, label: 'duplicates' }, plan({ leftToday: 0 }))).toBe("You have used today's 50 free removals. More are available tomorrow.");
    expect(contextLine({ reason: 'limit', count: 3 }, plan({ leftToday: null }))).toBe("You have used today's 50 free removals. More are available tomorrow.");
    expect(contextLine({ reason: 'backups' }, p)).toBe('The free plan backs up 10 photos and videos a day. Pro backs up everything at once.');
    expect(contextLine({ reason: 'auto' }, p)).toBe('Automatic backup is part of Pro. Sending photos yourself stays free.');
    expect(contextLine({ reason: 'compress' }, p)).toBe('Video compression is part of Pro.');
    expect(contextLine({ reason: 'organize' }, p)).toBe('Organizing by place and date is part of Pro. Choosing photos yourself in Library and moving them stays free.');
    expect(contextLine({ reason: 'trips' }, p)).toBe('Trip folders on your computer are part of Pro. Seeing your trips stays free.');
    expect(contextLine({ reason: 'search' }, p)).toBe('Searching for what is in photos is part of Pro. Searching by date and place stays free.');
    expect(contextLine({ reason: 'fix' }, p)).toBe('Fixing dates, places and file names is part of Pro.');
    expect(contextLine({ reason: 'vault' }, p)).toBe('The hidden vault is part of Pro.');
    expect(contextLine({ reason: 'none' }, p)).toBeUndefined();
  });
});

describe('the daily limit', () => {
  it('stops a removal of more than are left, never on Pro or before the plan is known', () => {
    expect(overLimit(plan(), 38)).toBe(false);
    expect(overLimit(plan(), 39)).toBe(true);
    expect(overLimit(plan({ leftToday: null }), 10_000)).toBe(false);
    expect(overLimit(undefined, 10_000)).toBe(false);
  });

  it('is said beside a button that removes, on the free plan only', () => {
    expect(limitLine(plan())).toBe('Free plan: 38 removals left today.');
    expect(limitLine(plan({ leftToday: 1 }))).toBe('Free plan: 1 removal left today.');
    expect(limitLine(plan({ leftToday: null }))).toBeUndefined();
    expect(limitLine(undefined)).toBeUndefined();
  });

  it('takes the largest first, in their own order, or all of them when there are no more', () => {
    const files = [{ id: 'a', sizeBytes: 5 }, { id: 'b', sizeBytes: 50 }, { id: 'c', sizeBytes: 9 }, { id: 'd', sizeBytes: 30 }];
    expect(largest(files, 2).map(f => f.id)).toEqual(['b', 'd']);
    expect(largest(files, 4)).toEqual(files);
    expect(largest(files, 9)).not.toBe(files);
  });

  it("is shown in the comparison with the free plan's own number", () => {
    expect(comparison({ removalsPerDay: 25, backupsPerDay: 12 })[1]).toEqual(['Removals each day', '25', 'Unlimited']);
    expect(comparison({ removalsPerDay: 25, backupsPerDay: 12 })[2]).toEqual(['Backups each day', '12', 'Unlimited']);
    expect(comparison({ removalsPerDay: 10, backupsPerDay: 10 }).map(r => r[0])).toEqual([
      'Full scan and Swipe to clean', 'Removals each day', 'Backups each day', 'Send photos to your computer', 'Cloud storage and your own servers', 'Automatic backup', 'Video compression', 'Search what is in photos', 'Fix dates and places', 'Hidden vault',
    ]);
  });
});

describe('the plan in Settings', () => {
  const now = new Date('2026-11-12T10:00:00Z');

  it('is titled by its tier', () => {
    expect([plan(), plan({ tier: 'trial' }), plan({ tier: 'pro' }), plan({ tier: 'family' })].map(planTitle))
      .toEqual(['Trovolve Free', 'Trovolve Pro trial', 'Trovolve Pro', 'Trovolve Family']);
  });

  it('says the removals left, the days of a trial and its price, or the plan and when it renews', () => {
    expect(planLine(plan(), now)).toBe('38 of 50 free removals left today');
    expect(planLine(plan({ leftToday: null }), now)).toBe('0 of 50 free removals left today');
    expect(planLine(plan({ waits: 'signIn' }), now)).toBe('Bought. Sign in to turn it on.');
    expect(planLine(plan({ tier: 'pro', kind: null, boughtIn: null }), now)).toBe('With your Trovolve account');
    expect(planLine(plan({ tier: 'trial', kind: 'yearly', until: '2026-11-17T12:00:00Z' }), now)).toBe('5 days left · then $29.99 a year');
    expect(planLine(plan({ tier: 'trial', kind: 'yearly', until: '2026-11-13T09:00:00Z', offers: [] }), now)).toBe('1 day left');
    expect(planLine(plan({ tier: 'trial', kind: 'yearly' }), now)).toBe('then $29.99 a year');
    expect(planLine(plan({ tier: 'pro', kind: 'yearly', until: '2027-11-17T12:00:00Z' }), now)).toBe('Yearly plan · renews Nov 17, 2027');
    expect(planLine(plan({ tier: 'pro', kind: null }), now)).toBe('Yearly plan');
    expect(planLine(plan({ tier: 'family', kind: 'family', until: '2027-11-17T12:00:00Z' }), now)).toBe('Up to 6 people · renews Nov 17, 2027');
  });

  it('says a cancelled trial or plan ends, rather than what follows it', () => {
    expect(planLine(plan({ tier: 'trial', kind: 'yearly', until: '2026-11-17T12:00:00Z', renews: false }), now)).toBe('5 days left · then the free plan');
    expect(planLine(plan({ tier: 'pro', kind: 'monthly', until: '2026-12-01T12:00:00Z', renews: false }), now)).toBe('Monthly plan · ends Dec 1, 2026');
  });

  it('says how a cancelled plan ends, and whether its reminder days have come, by its kind', () => {
    expect(planEnding(undefined, now)).toBeNull();
    expect(planEnding(plan({ renews: false, until: '2026-11-13T12:00:00Z' }), now)).toBeNull();
    expect(planEnding(plan({ tier: 'pro', kind: 'monthly', until: '2026-11-13T12:00:00Z' }), now)).toBeNull();
    expect(planEnding(plan({ tier: 'pro', kind: 'monthly', renews: false }), now)).toBeNull();
    expect(planEnding(plan({ tier: 'trial', kind: 'yearly', until: '2026-11-14T10:00:00Z', renews: false }), now))
      .toEqual({ until: '2026-11-14T10:00:00Z', days: 2, soon: true, what: 'Your free trial' });
    expect(planEnding(plan({ tier: 'trial', kind: 'yearly', until: '2026-11-15T10:00:00Z', renews: false }), now)?.soon).toBe(false);
    expect(planEnding(plan({ tier: 'pro', kind: 'monthly', until: '2026-11-17T10:00:00Z', renews: false }), now)).toMatchObject({ days: 5, soon: true, what: 'Trovolve Pro' });
    expect(planEnding(plan({ tier: 'pro', kind: 'yearly', until: '2026-11-22T10:00:00Z', renews: false }), now)).toMatchObject({ days: 10, soon: true });
    expect(planEnding(plan({ tier: 'family', kind: 'family', until: '2026-11-23T10:00:00Z', renews: false }), now)).toMatchObject({ soon: false, what: 'Trovolve Family' });
  });

  it("says what Hidden does when Pro ends by how many it holds", () => {
    expect([0, 1, 1200].map(hiddenEndsLine)).toEqual([
      'Hidden then turns off.', 'Hidden then turns off, and its 1 item goes back to your library.', 'Hidden then turns off, and its 1,200 items go back to your library.',
    ]);
  });

  it('writes dates and counts days as the design does', () => {
    expect(planDate('2027-11-17T12:00:00Z')).toBe('Nov 17, 2027');
    expect(planDay('2027-11-17T12:00:00Z')).toBe('Nov 17');
    expect(daysLeft('2026-11-12T10:00:01Z', now)).toBe(1);
    expect(daysLeft('2026-11-14T09:00:00Z', now)).toBe(1);
    expect(daysLeft('2026-11-14T10:00:00Z', now)).toBe(2);
    expect(daysLeft('2026-11-12T10:00:00Z', now)).toBe(0);
    expect(daysLeft('2026-11-11T10:00:00Z', now)).toBe(0);
    expect(priceOf(plan(), 'monthly')).toBe('$2.99');
    expect(priceOf(plan({ offers: [] }), 'monthly')).toBeUndefined();
    expect([theStore('App Store'), theStore('Google Play')]).toEqual(['the App Store', 'Google Play']);
  });
});
