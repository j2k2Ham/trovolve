import React, { useState } from 'react';
import { appIconUrl, manageSubscription, useAbout, useAccount } from '../../lib/apiClient';
import { comparison, contextLine, daysBefore, daysLeft, every, isGiven, isOurs, offeredPlans, paidMonthly, planDate, planDay, planName, priceOf, theStore, TRIAL_FEATURES, type OfferedPlan } from '../../lib/plan';
import { deviceWord, downloadLine, usePhone } from '../../lib/phone';
import type { PlanDto, PlanKind } from '../../types';
import type { ProReason } from '../../lib/plan';
import type { ToastKind } from '../Toaster';
import { ListGroup, PhoneButton, PhoneSwitch } from './Controls';
import { CheckIcon, TickIcon } from './Icons';
import { PlanCard } from './ProSheet';
import { usePurchase } from './Purchase';
import { LayerScreen, PushedHeader, useInPlace } from './Screens';

interface Props {
  readonly plan: PlanDto;
  /** The plan's reminder is on: before a trial ends, or before a paid plan renews, as many days before as product.json says. */
  readonly remind: boolean;
  onRemind(on: boolean): void;
  notify(message: string, kind: ToastKind): void;
  /** Why it was opened, when for a Pro feature, said at its top. */
  readonly reason?: ProReason;
  /** Carries on with what it was opened for, once Pro is bought. */
  onBought?(): void;
  onTerms(): void;
  onPrivacy(): void;
  onBack(): void;
}

// What was bought on Pro or Family; a plan the store did not name is taken for the yearly one, as Settings says it.
const kindOf = (plan: PlanDto): PlanKind => plan.kind ?? (plan.tier === 'family' ? 'family' : 'yearly');

// Why a plan paid for in this phone's store is not on.
function waitsLine(waits: NonNullable<PlanDto['waits']>, storeAccount: string, device: string) {
  switch (waits) {
    case 'signIn': return `You have bought a plan, but this ${device} is not signed in to your Trovolve account. Sign in, and the plan is on.`;
    case 'otherAccount': return `The plan bought with this ${storeAccount} belongs to another Trovolve account. To use it, sign out in Settings, then sign in to that account.`;
    case 'account': return 'You have bought a plan, but Trovolve could not reach your account to turn it on. It tries again by itself.';
  }
}

const said = (e: unknown) => (e instanceof Error ? e.message : String(e));

/**
 * The Subscription page, from the plan at the top of Settings. On the free plan: the removals left today, Free beside
 * Pro, and the plans to choose from. On a trial: the days left, when the reminder comes and when it renews. On Pro or
 * Family: the plan, when it renews and where it is billed, and the other plans to change to where this phone's store
 * sold it. The plan is the Trovolve account's, and signing in, where nobody is, brings it here.
 */
export function SubscriptionScreen({ plan, remind, onRemind, notify, reason, onBought, onTerms, onPrivacy, onBack }: Props) {
  const { words, ios, platform, tablet } = usePhone();
  const inPlace = useInPlace();
  const download = useAbout().data?.downloadUrl;
  const { store } = words;
  // A plan bought in the other phones' store, or given, is changed elsewhere or not at all.
  const ours = isOurs(plan);
  const plans = offeredPlans(plan, true);
  const current: PlanKind | undefined = plan.tier === 'family' || plan.tier === 'pro' ? kindOf(plan) : undefined;
  const [chosen, setChosen] = useState<PlanKind>(current ?? 'yearly');
  const account = useAccount().data;
  const purchase = usePurchase({ notify, onBought });
  const [asking, setBusy] = useState(false);
  const busy = asking || purchase.busy;
  // The prices in product.json stand in until the store has priced the plans, so there is always one to choose.
  const selected: OfferedPlan = plans.find(p => p.kind === chosen) ?? plans[0];

  async function act(run: () => Promise<void>) {
    setBusy(true);
    try { await run(); } catch (e) { notify(said(e), 'error'); } finally { setBusy(false); }
  }
  const manage = () => act(manageSubscription);

  let body: React.ReactNode;
  let footer: React.ReactNode;
  const context = reason && contextLine({ reason }, plan);
  const signedOut = account?.available && !account.email;
  const why = (context || plan.waits) && (
    <div className="flex flex-col gap-2.5 rounded-[16px] bg-amber-soft px-4 py-3 text-[14.5px] leading-[1.4]">
      <p>{plan.waits ? waitsLine(plan.waits, words.account, deviceWord(platform, tablet)) : context}</p>
      {plan.waits === 'signIn' && <PhoneButton disabled={busy} onClick={purchase.signIn}>Sign in</PhoneButton>}
    </div>
  );
  const links = (
    <div className="flex flex-wrap justify-center gap-x-5 gap-y-1 text-[14px] font-semibold text-acc">
      <button type="button" disabled={busy} onClick={purchase.restore} className="py-1 disabled:opacity-40">Restore purchases</button>
      {signedOut && <button type="button" disabled={busy} onClick={purchase.signIn} className="py-1 disabled:opacity-40">Sign in</button>}
      <button type="button" onClick={onTerms} className="py-1">Terms</button>
      <button type="button" onClick={onPrivacy} className="py-1">Privacy policy</button>
    </div>
  );
  // Tied to the Trovolve account (#190), or in a build with none to the store's (Jamie, 2026-11-20); a computer paired with a phone on Pro has it too.
  const covers = (
    <p className="px-4 text-center text-[13px] leading-[1.45] text-t2">
      One purchase covers Trovolve on every {account?.available ? 'phone, tablet and computer signed in to your Trovolve account' : `${ios ? 'iPhone and iPad' : 'phone and tablet'} signed in to the same ${words.account}`}, and on the computers you pair with them. {downloadLine(download)}
    </p>
  );
  // Undefined for a plan no store sold, which there is nowhere to change.
  const elsewhere = plan.boughtIn && (
    <p className="text-center text-[13px] leading-[1.45] text-t2">Bought in {theStore(plan.boughtIn)}. Change or cancel it there, on a device signed in to that store.</p>
  );
  if (plan.tier === 'free') {
    body = <FreePlan plan={plan} plans={plans} chosen={selected.kind} onChoose={setChosen} />;
    footer = (
      <>
        <PhoneButton disabled={busy} onClick={() => purchase.buy(plan, selected.kind)}>{selected.button}</PhoneButton>
        <p className="text-center text-[12.5px] leading-[1.4] text-t2">{selected.fine}</p>
      </>
    );
  } else if (plan.tier === 'trial') {
    body = <TrialPlan plan={plan} remind={remind} onRemind={onRemind} />;
    footer = !ours ? elsewhere : (
      <>
        <PhoneButton kind="secondary" disabled={busy} onClick={() => void manage()}>Manage in {store}</PhoneButton>
        <p className="text-center text-[12.5px] leading-[1.4] text-t2">To cancel, use Manage.{plan.until ? ` You keep Pro until ${planDay(plan.until)}.` : ''}</p>
      </>
    );
  } else {
    const switching = ours && selected.kind !== current;
    body = <PaidPlan plan={plan} plans={plans} current={current} chosen={selected.kind} onChoose={setChosen} remind={remind} onRemind={onRemind} />;
    footer = !ours ? elsewhere : switching ? (
      <>
        <PhoneButton disabled={busy} onClick={() => purchase.buy(plan, selected.kind, `You are now on the ${planName(selected.kind)} plan.`)}>Switch to {selected.name} for {selected.price}</PhoneButton>
        <p className="text-center text-[12.5px] leading-[1.4] text-t2">The change is handled by {store}. Unused time on your current plan is credited.</p>
      </>
    ) : (
      <>
        <PhoneButton kind="secondary" disabled={busy} onClick={() => void manage()}>Manage in {store}</PhoneButton>
        <p className="text-center text-[12.5px] leading-[1.4] text-t2">Cancel any time in {store}. You keep Pro until the end of the period you paid for.</p>
      </>
    );
  }

  // T5: beside Settings on a tablet, the free plan's comparison and its plans side by side, the button under the plans;
  // one above the other where the pane is too narrow for both, as an iPad held upright leaves it.
  if (inPlace && plan.tier === 'free') {
    return (
      <LayerScreen label="Subscription" onBack={onBack}>
        {purchase.screen}
        <PushedHeader title="Subscription" />
        <div className="flex flex-col gap-6 px-4 pb-6 pt-2">
          {why}
          <FreeSummary plan={plan} />
          <div className="grid grid-cols-[repeat(auto-fit,minmax(290px,1fr))] items-start gap-4">
            <Comparison plan={plan} />
            <div className="flex flex-col gap-3">
              <PlanList header="Choose a plan" plans={plans} chosen={selected.kind} onChoose={setChosen} />
              {footer}
              {links}
            </div>
          </div>
          {covers}
        </div>
      </LayerScreen>
    );
  }

  return (
    <LayerScreen label="Subscription" onBack={onBack} footer={footer} frozen={Boolean(purchase.screen)}>
      {purchase.screen}
      <PushedHeader title="Subscription" onBack={inPlace ? undefined : onBack} />
      <div className="flex flex-col gap-6 px-4 pb-6 pt-2">
        {why}
        {body}
        {links}
        {covers}
      </div>
    </LayerScreen>
  );
}

interface PlansProps {
  readonly plans: readonly OfferedPlan[];
  readonly chosen?: PlanKind;
  onChoose(kind: PlanKind): void;
}

function PlanList({ header, plans, chosen, current, onChoose }: PlansProps & { readonly header: string; readonly current?: PlanKind }) {
  const { ios } = usePhone();
  return (
    <section aria-label={header} className="flex flex-col gap-2">
      <h3 className={`px-1 ${ios ? 'text-[13px] font-semibold uppercase tracking-[.02em] text-t2' : 'text-[14px] font-medium text-acc'}`}>{header}</h3>
      <div role="radiogroup" aria-label={header} className="flex flex-col gap-2">
        {plans.map(p => (
          <PlanCard key={p.kind} plan={p} on={p.kind === chosen} onChoose={() => onChoose(p.kind)}
            badge={current === undefined ? undefined : p.kind === current ? { text: 'Current', current: true } : null} />
        ))}
      </div>
    </section>
  );
}

function FreePlan({ plan, plans, chosen, onChoose }: PlansProps & { readonly plan: PlanDto }) {
  return (
    <>
      <FreeSummary plan={plan} />
      <Comparison plan={plan} />
      <PlanList header="Choose a plan" plans={plans} chosen={chosen} onChoose={onChoose} />
    </>
  );
}

// The free plan's removals left today, in figures and as a bar.
function FreeSummary({ plan }: { readonly plan: PlanDto }) {
  const left = plan.leftToday ?? 0;
  return (
      <div className="flex flex-col gap-1">
        <p className="text-[14px] font-semibold text-t2">Trovolve Free</p>
        <p className="font-title text-[34px] font-bold leading-tight tabular-nums">{left.toLocaleString()} of {plan.removalsPerDay.toLocaleString()}</p>
        <p className="text-[15px] text-t2">free removals left today</p>
        <div role="progressbar" aria-label="Free removals left today" aria-valuemin={0} aria-valuemax={plan.removalsPerDay} aria-valuenow={left}
          className="mt-3 h-[6px] overflow-hidden rounded-full bg-fill2">
          <div className="h-full rounded-full bg-acc" style={{ width: `${(left / plan.removalsPerDay) * 100}%` }} />
        </div>
      </div>
  );
}

// Free beside Pro, what each has.
function Comparison({ plan }: { readonly plan: PlanDto }) {
  return (
      <table className="w-full overflow-hidden rounded-cell bg-cell text-[15px]">
        <thead>
          <tr className="text-[13px] font-semibold text-t2">
            <th scope="col" className="py-2.5 pl-4 text-left font-semibold"><span className="sr-only">What you get</span></th>
            <th scope="col" className="w-16 py-2.5 text-center font-semibold">Free</th>
            <th scope="col" className="w-20 py-2.5 pr-2 text-center font-semibold text-acc">Pro</th>
          </tr>
        </thead>
        <tbody>
          {comparison(plan).map(([what, free, pro]) => (
            <tr key={what} className="border-t-[0.5px] border-sep">
              <th scope="row" className="py-2.5 pl-4 text-left font-normal">{what}</th>
              <td className="text-center text-t2"><Answer value={free} /></td>
              <td className="pr-2 text-center"><Answer value={pro} /></td>
            </tr>
          ))}
        </tbody>
      </table>
  );
}

// A tick for yes, the value written out, or a dash for none.
function Answer({ value }: { readonly value: string | boolean | null }) {
  if (value === true) return <span className="inline-flex text-acc"><CheckIcon /><span className="sr-only">Yes</span></span>;
  if (value === null) return <span><span aria-hidden>–</span><span className="sr-only">No</span></span>;
  return <span className="text-[14px] font-semibold">{value}</span>;
}

// A day on the trial's way: when, what happens, and whether it has.
interface Step { readonly date: string; readonly what: string; readonly done: boolean }

function TrialPlan({ plan, remind, onRemind }: { readonly plan: PlanDto; readonly remind: boolean; onRemind(on: boolean): void }) {
  const yearly = priceOf(plan, 'yearly');
  const until = plan.until;
  // No reminder is sent whose day has passed, as with more days before the end than the trial has left.
  const reminder = reminderAt(until, plan.trialReminderDays);
  const days = until ? daysLeft(until, new Date()) : undefined;
  const steps: Step[] = [];
  if (plan.started) steps.push({ date: planDay(plan.started), what: 'Trial started', done: true });
  if (until) {
    if (reminder) steps.push({ date: planDay(reminder), what: 'We remind you', done: false });
    steps.push({ date: planDay(until), what: !plan.renews ? 'Ends, then the free plan' : yearly ? `Renews at ${yearly} a year` : 'Renews', done: false });
  }
  return (
    <>
      <div className="flex flex-col gap-1">
        <p className="text-[14px] font-semibold text-t2">Trovolve Pro trial</p>
        {days !== undefined && <p className="font-title text-[34px] font-bold leading-tight">{days} {days === 1 ? 'day' : 'days'} left</p>}
        {plan.renews ? yearly && <p className="text-[15px] text-t2">Then {yearly} a year, unless you cancel</p> : <p className="text-[15px] text-t2">Cancelled: then the free plan</p>}
      </div>
      {steps.length > 0 && (
        <ol aria-label="Your trial" className="flex flex-col rounded-cell bg-cell px-4 py-3">
          {steps.map((s, i) => (
            <li key={s.what} className="flex gap-3">
              <span className="flex flex-col items-center">
                <span className={`mt-[3px] grid h-[18px] w-[18px] place-items-center rounded-full ${s.done ? 'bg-acc text-on-acc' : 'border-2 border-t3'}`}>{s.done && <TickIcon size={11} />}</span>
                {i < steps.length - 1 && <span className="w-[2px] flex-1 bg-sep" />}
              </span>
              <span className="flex flex-col pb-3">
                <span className="text-[12.5px] font-semibold text-t2">{s.date}</span>
                <span className="text-[16px]">{s.what}</span>
              </span>
            </li>
          ))}
        </ol>
      )}
      <PhoneSwitch label={`Remind me ${daysBefore(plan.trialReminderDays)} before it ends`} detail={reminder ? `A notification on ${planDay(reminder)}` : undefined} on={remind} onChange={onRemind} />
      <ListGroup header="Your trial includes">
        {TRIAL_FEATURES.map(f => (
          <li key={f} className="flex min-h-[44px] items-center gap-2.5 px-4 py-2 text-[15px]"><span className="text-acc"><CheckIcon /></span>{f}</li>
        ))}
      </ListGroup>
    </>
  );
}

// When a reminder before `until` comes, `days` before it; none when that has passed.
function reminderAt(until: string | null, days: number) {
  const at = until ? new Date(until).getTime() - days * 86_400_000 : 0;
  return at > Date.now() ? new Date(at).toISOString() : undefined;
}

function PaidPlan({ plan, plans, current, chosen, onChoose, remind, onRemind }: PlansProps & { readonly plan: PlanDto; readonly current?: PlanKind; readonly remind: boolean; onRemind(on: boolean): void }) {
  const kind = kindOf(plan);
  const given = isGiven(plan);
  // Another store's price is not this one's.
  const price = isOurs(plan) ? priceOf(plan, kind) : undefined;
  const covers = plan.tier === 'family' ? 'Up to 6 people' : 'Phone, tablet and computer';
  const remindDays = paidMonthly(kind) ? plan.monthlyReminderDays : plan.yearlyReminderDays;
  const reminder = reminderAt(plan.until, remindDays);
  const rows: [string, string][] = [
    ...(plan.until ? [[plan.renews ? 'Renews' : 'Ends', planDate(plan.until)] as [string, string]] : []),
    ...(price ? [['Price', `${price} ${every(kind)}`] as [string, string]] : []),
    ...(plan.boughtIn ? [['Billed through', plan.boughtIn] as [string, string]] : []), ['Covers', covers],
  ];
  return (
    <>
      <div className="flex items-center gap-3.5 rounded-cell bg-cell p-4">
        <img src={appIconUrl} alt="" className="h-12 w-12 shrink-0 rounded-[12px]" />
        <div className="flex min-w-0 flex-1 flex-col">
          <p className="text-[18px] font-semibold">{plan.tier === 'family' ? 'Trovolve Family' : 'Trovolve Pro'}</p>
          <p className="text-[14px] text-t2">{given ? 'With your Trovolve account' : `${planName(kind)} plan`}</p>
        </div>
        <span className="rounded-full bg-keep-soft px-2.5 py-[2px] text-[12.5px] font-semibold text-keep">Active</span>
      </div>
      <dl className="flex flex-col overflow-hidden rounded-cell bg-cell">
        {rows.map(([k, v], i) => (
          <div key={k} className={`flex min-h-[48px] items-center justify-between gap-3 px-4 py-2 text-[15px] ${i > 0 ? 'border-t-[0.5px] border-sep' : ''}`}>
            <dt>{k}</dt><dd className="text-right text-t2">{v}</dd>
          </div>
        ))}
      </dl>
      {plan.until && <PhoneSwitch label={`Remind me ${daysBefore(remindDays)} before it ${plan.renews ? 'renews' : 'ends'}`} detail={reminder ? `A notification on ${planDay(reminder)}` : undefined} on={remind} onChange={onRemind} />}
      {isOurs(plan) && <PlanList header="Change plan" plans={plans} chosen={chosen} current={current} onChoose={onChoose} />}
    </>
  );
}
