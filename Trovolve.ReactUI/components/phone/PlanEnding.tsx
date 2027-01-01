import React, { useEffect, useEffectEvent } from 'react';
import { endVault, useVault } from '../../lib/apiClient';
import { cancelledLine, daysBefore, hiddenEndsLine, planEnding } from '../../lib/plan';
import { usePlanCancelled } from '../../lib/planCancelled';
import { useStored } from '../../lib/stored';
import type { PlanDto } from '../../types';
import type { ToastKind } from '../Toaster';
import { ConfirmSheet } from './Sheet';

const said = (e: unknown) => (e instanceof Error ? e.message : String(e));

/** What is said once Pro has ended and Hidden has turned off, `returned` items back in the library. */
export const hiddenEndedLine = (returned: number) => (returned === 0
  ? 'Pro has ended, so Hidden is off.'
  : `Pro has ended, so Hidden is off. ${returned === 1 ? 'Its 1 item is' : `Its ${returned.toLocaleString()} items are`} back in your library.`);

interface Options {
  /** The first run is through, and the page may ask the service. */
  readonly ready: boolean;
  /** The launch no longer covers the messages. */
  readonly launched: boolean;
  readonly plan: PlanDto | undefined;
  notify(message: string, kind: ToastKind): void;
  /** Opens Subscription, to keep Pro. */
  onSubscription(): void;
  /** Opens Hidden. */
  onHidden(): void;
}

/**
 * What the end of Pro means (Jamie, 2026-12-22). While a cancelled trial or plan is within as many days of its end as
 * its reminder comes, a message at launch says when it ends, what the free plan allows, and that Hidden then turns off,
 * its items back in the library; once a day, with Keep Pro and Open Hidden. Once Pro has ended, Hidden is turned off
 * as Trovolve opens, or as the plan changes, and the message says so. That a plan was just cancelled is said once: by the
 * message at launch where that is due, and otherwise in a message of its own, with what becomes of Hidden (#200).
 * Returns the launch message, or null.
 */
export function usePlanEnding({ ready, launched, plan, notify, onSubscription, onHidden }: Options): React.ReactNode {
  const vaultAsked = useVault(ready), vault = vaultAsked.data;
  const free = plan?.tier === 'free';
  const on = vault !== undefined && vault.stage !== 'off';
  const end = useEffectEvent(() => void endVault().then(returned => { if (returned !== null) notify(hiddenEndedLine(returned), 'ok'); }, e => notify(said(e), 'error')));
  useEffect(() => { if (free && on) end(); }, [free, on]);

  const [shown, setShown] = useStored('trovolve-plan-ending-shown');
  const ending = planEnding(plan, new Date());
  const day = new Date().toDateString();
  const due = ending?.soon === true && shown !== day;
  const count = on ? vault.count : 0;
  // What Hidden holds is waited for, as it is part of what is said.
  const vaultKnown = vault !== undefined || vaultAsked.error !== undefined;
  const tellCancelled = usePlanCancelled(ready && launched && vaultKnown && !due, plan, notify, count > 0 ? hiddenEndsLine(count) : undefined);
  if (!ready || !due) return null;
  const done = () => {
    setShown(() => day);
    if (plan!.tellCancelled) tellCancelled();
  };
  return (
    <ConfirmSheet kind="primary" title={`${ending.what} ends in ${daysBefore(ending.days)}`} confirmLabel="Keep Pro" cancelLabel="Not now"
      onConfirm={() => { done(); onSubscription(); }} onCancel={done}
      lines={[
        ...(plan!.tellCancelled ? [cancelledLine(plan!, ending.until)] : []),
        `Then you are on the free plan: ${plan!.removalsPerDay.toLocaleString()} removals and ${plan!.backupsPerDay.toLocaleString()} backups a day.`,
        ...(count > 0 ? [`${hiddenEndsLine(count)} They are then no longer locked. To choose what happens to each, unhide or delete them before then.`] : []),
      ]}>
      {count > 0 && <button type="button" onClick={() => { done(); onHidden(); }} className="self-start text-[15px] font-semibold text-acc">Open Hidden</button>}
    </ConfirmSheet>
  );
}
