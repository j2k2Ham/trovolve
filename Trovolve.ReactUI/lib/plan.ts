import type { AccountDto, PlanDto, PlanKind, PlanOfferDto } from '../types';

/** The plans, in the order they are offered. */
export const PLAN_KINDS: readonly PlanKind[] = ['yearly', 'monthly', 'family', 'familyMonthly'];

/** What opened the Pro sheet, which says why it is there. */
export type ProReason = 'limit' | 'backups' | 'auto' | 'compress' | 'search' | 'fix' | 'vault' | 'location' | 'server' | 'organize' | 'trips' | 'none';

/** What Pro adds, as the Pro sheet lists it. */
export const PRO_FEATURES: readonly string[] = ['Unlimited removals and backups every day', 'Automatic backup to your computer', 'Video compression'];

/** What Pro adds, as the Pro sheet lists it when it opens for a cloud service or Connect to server. */
export const LOCATION_FEATURES: readonly string[] = ['Back up to Google Drive, OneDrive and Dropbox', 'Your own servers: S3, Azure, WebDAV and SFTP', 'Automatic backup', 'Unlimited removals every day'];

/** What a trial includes, as the Subscription page lists it. */
export const TRIAL_FEATURES: readonly string[] = [
  'Unlimited removals every day', 'Automatic backup and video compression', 'Search for what is in photos', 'Fix dates and places, and the hidden vault',
];

/** The Free and Pro comparison on the Subscription page: what each row is, then Free's and Pro's answer (true for a tick, null for none). */
export const COMPARISON: readonly (readonly [string, string | boolean | null, string | boolean])[] = [
  ['Full scan and Swipe to clean', true, true],
  ['Removals each day', '10', 'Unlimited'],
  ['Backups each day', '10', 'Unlimited'],
  ['Send photos to your computer', true, true],
  ['Cloud storage and your own servers', null, true],
  ['Automatic backup', null, true],
  ['Video compression', null, true],
  ['Search what is in photos', null, true],
  ['Fix dates and places', null, true],
  ['Hidden vault', null, true],
];

/** The Free and Pro comparison, with the free plan's own numbers of removals and backups each day. */
export const comparison = (plan: Pick<PlanDto, 'removalsPerDay' | 'backupsPerDay'>) => COMPARISON.map(([what, free, pro]) => [what,
  what === 'Removals each day' ? plan.removalsPerDay.toLocaleString() : what === 'Backups each day' ? plan.backupsPerDay.toLocaleString() : free, pro] as const);

/** A plan as offered: its name, the line under it, its price, a badge, what its button says, and its fine print. */
export interface OfferedPlan {
  readonly kind: PlanKind;
  readonly name: string;
  readonly sub: string;
  readonly price: string;
  readonly badge?: string;
  readonly button: string;
  readonly fine: string;
}

const NAMES: Record<PlanKind, string> = { yearly: 'Yearly', monthly: 'Monthly', family: 'Family yearly', familyMonthly: 'Family monthly' };

/** What a plan is called: "Yearly", "Family monthly". */
export const planName = (kind: PlanKind) => NAMES[kind];

/** Whether a plan is paid every month, not every year. */
export const paidMonthly = (kind: PlanKind | null) => kind === 'monthly' || kind === 'familyMonthly';

/** Whether a plan is Family, however it is paid for. */
export const isFamily = (kind: PlanKind) => kind === 'family' || kind === 'familyMonthly';

/** How often a plan is paid, after its price: "a month" or "a year". */
export const every = (kind: PlanKind) => (paidMonthly(kind) ? 'a month' : 'a year');

/** Whether the store has priced the plans, so that one can be bought; until then product.json's stand in. */
export const forSale = (plan: PlanDto) => plan.offers.length > 0;

/** How long before a trial ends or a plan renews its reminder comes, in words: "10 days", "1 day". */
export const daysBefore = (days: number) => `${days} ${days === 1 ? 'day' : 'days'}`;

/** What is said when a plan is chosen to buy while the store has none for sale. */
export const NOT_FOR_SALE = 'Buying Pro is not available in this version of Trovolve yet.';

/** What a plan says of its prices, and of how many days before a trial ends or a plan renews its reminder comes. */
export type PlanPrices = Pick<PlanDto, 'offers' | 'listPrices' | 'trialReminderDays' | 'monthlyReminderDays' | 'yearlyReminderDays'>;

/**
 * The plans for sale, each with the store's own price and the words the design gives it. How much a yearly plan saves is
 * worked out from its price and the monthly one's. A plan the store has not priced is left out, and Family is offered only
 * where asked for. While the store has priced none, the prices in product.json stand in (`listPrices`), as before
 * Trovolve's products are in it: nothing can be bought at them. The fine print says when each is reminded of.
 */
export function offeredPlans(plan: PlanPrices, withFamily: boolean): OfferedPlan[] {
  const offers = plan.offers.length > 0 ? plan.offers : plan.listPrices;
  const of = (kind: PlanKind) => offers.find(o => o.kind === kind);
  const saving = (yearly: PlanOfferDto, monthly: PlanOfferDto | undefined) => {
    const saves = monthly && monthly.currency === yearly.currency ? Math.round((1 - yearly.amount / (monthly.amount * 12)) * 100) : 0;
    return saves > 0 ? `Save ${saves}%` : undefined;
  };
  const plans: OfferedPlan[] = [];
  for (const kind of PLAN_KINDS) {
    const offer = of(kind);
    if (!offer || (isFamily(kind) && !withFamily)) continue;
    const price = offer.price, name = NAMES[kind];
    const renews = `Renews every ${paidMonthly(kind) ? 'month' : 'year'}. We remind you ${daysBefore(paidMonthly(kind) ? plan.monthlyReminderDays : plan.yearlyReminderDays)} before it renews. Cancel any time in Settings.`;
    if (kind === 'yearly') {
      plans.push({
        kind, name, sub: `7-day free trial, then ${price} a year.`, price, badge: saving(offer, of('monthly')), button: 'Start 7-day free trial',
        fine: `Free for 7 days, then ${price} a year. We remind you ${daysBefore(plan.trialReminderDays)} before the trial ends. Cancel any time in Settings.`,
      });
    } else if (kind === 'monthly') {
      plans.push({ kind, name, sub: 'Billed every month', price, button: `Subscribe for ${price} a month`, fine: renews });
    } else {
      plans.push({
        kind, name, sub: `Pro for up to 6 people, billed every ${paidMonthly(kind) ? 'month' : 'year'}`, price, badge: kind === 'family' ? saving(offer, of('familyMonthly')) : undefined,
        button: `Start Family for ${price} ${every(kind)}`, fine: renews,
      });
    }
  }
  return plans;
}

/** What the Pro sheet is opened with. */
export interface ProAsk {
  readonly reason: ProReason;
  /** For the limit: how many were chosen, and what they are called ("items", "duplicates"). */
  readonly count?: number;
  readonly label?: string;
}

/** The line at the top of the Pro sheet that says why it opened; none when it was opened for its own sake. */
export function contextLine(ask: ProAsk, plan: Pick<PlanDto, 'leftToday' | 'removalsPerDay' | 'backupsPerDay'>): string | undefined {
  switch (ask.reason) {
    case 'limit': {
      const left = plan.leftToday ?? 0;
      const count = ask.count ?? 0;
      // "1 duplicate", "2 duplicates": the label is given for many.
      const what = count === 1 ? (ask.label ?? 'items').replace(/s$/, '') : ask.label ?? 'items';
      return left > 0
        ? `You chose ${count.toLocaleString()} ${what}. The free plan deletes ${plan.removalsPerDay.toLocaleString()} items a day, and you have ${left.toLocaleString()} left today.`
        : `You have used today's ${plan.removalsPerDay.toLocaleString()} free removals. More are available tomorrow.`;
    }
    case 'backups': return `The free plan backs up ${plan.backupsPerDay.toLocaleString()} photos and videos a day. Pro backs up everything at once.`;
    case 'auto': return 'Automatic backup is part of Pro. Sending photos yourself stays free.';
    case 'compress': return 'Video compression is part of Pro.';
    case 'search': return 'Searching for what is in photos is part of Pro. Searching by date and place stays free.';
    case 'fix': return 'Fixing dates, places and file names is part of Pro.';
    case 'vault': return 'The hidden vault is part of Pro.';
    case 'location': return 'Backing up to cloud storage and your own servers is part of Pro. The free plan backs up to your computer.';
    case 'server': return 'Connecting your own server, like Amazon S3, Azure or a home NAS, is part of Pro.';
    case 'organize': return 'Organizing by place and date is part of Pro. Choosing photos yourself in Library and moving them stays free.';
    case 'trips': return 'Trip folders on your computer are part of Pro. Seeing your trips stays free.';
    default: return undefined;
  }
}

/** Whether removing `count` more would go past what the free plan has left today. Pro, or a plan not known yet, has no limit here: the service holds to it whatever the page says. */
export function overLimit(plan: PlanDto | undefined, count: number): boolean {
  return plan?.leftToday != null && count > plan.leftToday;
}

/** "Free plan: 38 removals left today.", for under a button that removes; none on Pro. */
export function limitLine(plan: PlanDto | undefined): string | undefined {
  if (plan?.leftToday == null) return undefined;
  return `Free plan: ${plan.leftToday.toLocaleString()} removal${plan.leftToday === 1 ? '' : 's'} left today.`;
}

/** "Nov 17, 2027". */
export const planDate = (iso: string) => new Date(iso).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });

/** "Nov 17", within the year. */
export const planDay = (iso: string) => new Date(iso).toLocaleDateString('en-US', { month: 'short', day: 'numeric' });

/** Whole days from `now` until `iso`, as the design counts them (5 left on the third day of seven), and 1 on the last day while any time is left. */
export function daysLeft(iso: string, now: Date): number {
  const ms = new Date(iso).getTime() - now.getTime();
  return ms > 0 ? Math.max(1, Math.floor(ms / 86_400_000)) : 0;
}

/** A trial or plan cancelled, ending without renewing: when, how many days are left, and whether its reminder's days have come. */
export interface PlanEnding {
  /** When Pro ends (ISO 8601). */
  readonly until: string;
  /** Whole days left, as `daysLeft` counts them. */
  readonly days: number;
  /** Within as many days of the end as the plan's reminder comes (product.json). */
  readonly soon: boolean;
  /** "Your free trial", "Trovolve Pro" or "Trovolve Family": what ends. */
  readonly what: string;
}

/** How a cancelled trial or plan ends, or null while it renews, or on the free plan. */
export function planEnding(plan: PlanDto | undefined, now: Date): PlanEnding | null {
  if (!plan || plan.tier === 'free' || plan.renews || !plan.until) return null;
  const days = daysLeft(plan.until, now);
  const within = plan.tier === 'trial' ? plan.trialReminderDays : paidMonthly(plan.kind) ? plan.monthlyReminderDays : plan.yearlyReminderDays;
  const what = plan.tier === 'trial' ? 'Your free trial' : plan.tier === 'family' ? 'Trovolve Family' : 'Trovolve Pro';
  return { until: plan.until, days, soon: days <= within, what };
}

/** What is said once a trial or subscription is cancelled: that it is, and until when it lasts all the same (Jamie, 2026-12-26). */
export const cancelledLine = (plan: Pick<PlanDto, 'tier'>, until: string) => `Your ${plan.tier === 'trial' ? 'free trial' : 'subscription'} is cancelled. You will continue to have access until ${new Date(until).toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' })}.`;

/** What Hidden does when Pro ends, holding `count` items: "Hidden then turns off, and its 12 items go back to your library." */
export const hiddenEndsLine = (count: number) => (count === 0
  ? 'Hidden then turns off.'
  : `Hidden then turns off, and its ${count === 1 ? '1 item goes' : `${count.toLocaleString()} items go`} back to your library.`);

/** The plan's title: "Trovolve Free", "Trovolve Pro trial", "Trovolve Pro" or "Trovolve Family". */
export function planTitle(plan: PlanDto): string {
  if (plan.tier === 'family') return 'Trovolve Family';
  if (plan.tier === 'trial') return 'Trovolve Pro trial';
  return plan.tier === 'pro' ? 'Trovolve Pro' : 'Trovolve Free';
}

/** The price of a plan as the store gives it, if it does. */
export const priceOf = (plan: PlanDto, kind: PlanKind) => plan.offers.find(o => o.kind === kind)?.price;

/** Whether a plan came with the account rather than from a store. */
export const isGiven = (plan: PlanDto) => plan.tier !== 'free' && !plan.boughtIn;

/** Whether a plan can be changed or cancelled here: it was bought in this phone's own store. */
export const isOurs = (plan: PlanDto) => plan.boughtIn !== null && plan.boughtIn === plan.store;

/**
 * The line under the plan's title in Settings: removals left on Free; days left and what follows on a trial; the plan
 * and when it renews on Pro or Family, or that it comes with the account when no store sold it.
 */
export function planLine(plan: PlanDto, now: Date): string {
  if (plan.waits === 'signIn') return 'Bought. Sign in to turn it on.';
  if (plan.tier === 'free') return `${(plan.leftToday ?? 0).toLocaleString()} of ${plan.removalsPerDay.toLocaleString()} free removals left today`;
  const parts: string[] = [];
  if (plan.tier === 'trial') {
    if (plan.until) {
      const days = daysLeft(plan.until, now);
      parts.push(`${days} ${days === 1 ? 'day' : 'days'} left`);
    }
    const yearly = priceOf(plan, 'yearly');
    if (!plan.renews) parts.push('then the free plan');
    else if (yearly) parts.push(`then ${yearly} a year`);
  } else {
    parts.push(plan.tier === 'family' ? 'Up to 6 people' : isGiven(plan) ? 'With your Trovolve account' : `${planName(plan.kind ?? 'yearly')} plan`);
    if (plan.until) parts.push(`${plan.renews ? 'renews' : 'ends'} ${planDate(plan.until)}`);
  }
  return parts.join(' · ');
}

/** How a computer comes to have Pro, for where it says that something needs it; nothing in a build without accounts, whose computers cannot. */
export const proHere = (account?: AccountDto) => (!account?.available ? ''
  : account.email ? 'Get it in Trovolve on a phone or tablet signed in to the same account, and this computer has it too.'
  : 'To use Pro here, sign in under Settings, Account, or pair a phone or tablet that is signed in.');

/** What a computer says of a refusal: in the service's words, and, where it is for want of Pro (402), how to have it here. */
export const refusal = (e: unknown, said: string, account?: AccountDto) => ((e as { status?: number }).status === 402 ? `${said} ${proHere(account)}`.trimEnd() : said);

/** The `count` largest of `files`, in their own order; all of them when there are no more than that. */
export function largest<T extends { readonly sizeBytes: number }>(files: readonly T[], count: number): T[] {
  if (count >= files.length) return [...files];
  const keep = new Set([...files].sort((a, b) => b.sizeBytes - a.sizeBytes).slice(0, count));
  return files.filter(f => keep.has(f));
}

/** A store named in a sentence: "the App Store", or "Google Play", which takes no "the". */
export const theStore = (store: string) => (store === 'App Store' ? 'the App Store' : store);
