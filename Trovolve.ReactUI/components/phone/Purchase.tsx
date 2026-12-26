import React, { useEffect, useEffectEvent, useState } from 'react';
import { createPortal } from 'react-dom';
import { buyPlan, planNow, restorePurchases, useAccount } from '../../lib/apiClient';
import { forSale, isFamily, NOT_FOR_SALE, planTitle, theStore } from '../../lib/plan';
import { deviceWord, usePhone } from '../../lib/phone';
import type { PlanDto, PlanKind } from '../../types';
import type { ToastKind } from '../Toaster';
import { AccountScreen } from './Account';
import { PlaceContext } from './Screens';

/** What is said once a purchase has gone through: the trial has started, or Pro or Family is on. */
export function boughtSaid(kind: PlanKind) {
  if (kind === 'yearly') return 'Your 7-day trial has started.';
  return isFamily(kind) ? 'Trovolve Family is on.' : 'Trovolve Pro is on.';
}

interface Options {
  notify(message: string, kind: ToastKind): void;
  /** A plan is on now. */
  onBought?(): void;
  /** Paid for, or asked for, and on later without the person doing more. */
  onLater?(): void;
}

/** What the person wanted when they were sent to sign in: a plan to buy, with what to say once it is bought, or the plan they have already. */
type Wanted = { readonly kind: PlanKind; readonly words: string } | 'mine';

/** Buying a plan, and finding one bought before, for the person's Trovolve account. */
export interface Purchase {
  /** The store or the account is being asked. */
  readonly busy: boolean;
  /** Buys a plan, the person signing in first where they must; says `words` once it is bought. */
  buy(plan: PlanDto, kind: PlanKind, words?: string): void;
  /** Asks the store again for what was bought with the same account. */
  restore(): void;
  /** Signs in, to have the plan of the account. */
  signIn(): void;
  /** The screen for signing in, over everything, while it is needed. */
  readonly screen: React.ReactNode;
}

/**
 * Buying and restoring, as every screen that sells Pro does it. Every plan belongs to a Trovolve account (#190), so
 * somebody not signed in signs in first, and buying carries on by itself, unless the account turns out to have a plan.
 */
export function usePurchase({ notify, onBought, onLater }: Options): Purchase {
  const { words, platform, tablet } = usePhone();
  const [busy, setBusy] = useState(false);
  const [wanted, setWanted] = useState<Wanted>();

  async function act(run: () => Promise<void>) {
    setBusy(true);
    try { await run(); } catch (e) { notify(e instanceof Error ? e.message : String(e), 'error'); } finally { setBusy(false); }
  }
  const waiting = () => notify('Your plan is bought, but Trovolve could not reach your account to turn it on. It tries again by itself.', 'info');
  const someoneElses = () => notify(`The plan bought with this ${words.account} belongs to another Trovolve account. Sign out in Settings, then sign in to that one.`, 'error');

  async function buying(kind: PlanKind, said: string) {
    const { outcome } = await buyPlan(kind);
    switch (outcome) {
      case 'bought': notify(said, 'ok'); onBought?.(); break;
      case 'pending': notify('The purchase is waiting for approval. Pro turns on once it is approved.', 'info'); onLater?.(); break;
      case 'waiting': waiting(); onLater?.(); break;
      case 'otherAccount': someoneElses(); break;
      case 'signIn': setWanted({ kind, words: said }); break;
      // The person put the store's sheet away, and knows it.
      case 'cancelled': break;
    }
  }
  /** Says what plan was found; whether that settles it. */
  function found(plan: PlanDto, words: string): boolean {
    if (plan.tier !== 'free') { notify(words, 'ok'); onBought?.(); }
    else if (plan.waits === 'otherAccount') someoneElses();
    else if (plan.waits === 'account') waiting();
    else return false;
    return true;
  }

  const signedIn = (next: Wanted) => {
    setWanted(undefined);
    void act(async () => {
      const plan = await planNow();
      if (found(plan, `Signed in. ${planTitle(plan)} is on.`)) return;
      if (next === 'mine') notify('Signed in. This account has no plan yet.', 'info');
      else await buying(next.kind, next.words);
    });
  };

  return {
    busy,
    buy(plan, kind, words = boughtSaid(kind)) {
      if (forSale(plan)) void act(() => buying(kind, words));
      else notify(NOT_FOR_SALE, 'info');
    },
    restore() {
      void act(async () => {
        const plan = await restorePurchases();
        if (plan.waits === 'signIn') setWanted('mine');
        else if (!found(plan, 'Purchases restored. Pro is on.')) notify(`Checked ${theStore(words.store)}. No earlier purchases found for this ${words.account}.`, 'info');
      });
    },
    signIn() { setWanted('mine'); },
    screen: wanted && createPortal(
      <SignInFirst onSignedIn={() => signedIn(wanted)} onBack={() => setWanted(undefined)} notify={notify}
        why={wanted === 'mine' ? `Sign in to your Trovolve account to have its plan on this ${deviceWord(platform, tablet)}.` : 'A plan belongs to your Trovolve account, so that it can follow you to your other devices. Sign in, and buying carries on.'} />, document.body),
  };
}

interface SignInFirstProps {
  readonly why: string;
  onSignedIn(): void;
  onBack(): void;
  notify(message: string, kind: ToastKind): void;
}

/** The Account screen over everything, sheets included, until somebody is signed in. */
function SignInFirst({ why, onSignedIn, onBack, notify }: SignInFirstProps) {
  const signedIn = Boolean(useAccount().data?.email);
  const done = useEffectEvent(onSignedIn);
  useEffect(() => { if (signedIn) done(); }, [signedIn]);
  return (
    <PlaceContext.Provider value={false}>
      <div className="relative z-[46]"><AccountScreen why={why} notify={notify} onClose={onBack} /></div>
    </PlaceContext.Provider>
  );
}
