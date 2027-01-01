import { useEffect, useEffectEvent, useRef } from 'react';
import type { PlanDto } from '../types';
import type { ToastKind } from '../components/Toaster';
import { planCancellationTold } from './apiClient';
import { cancelledLine } from './plan';

/**
 * Says once that the plan was cancelled and until when it lasts, wherever the person is: the service says so
 * (`tellCancelled`) until it is told that the person knows. Returns a way to tell it, for a message that says it itself.
 * @param ready Whether a message would be seen, and no other is about to say the same.
 * @param more What else follows from it, said after it.
 */
export function usePlanCancelled(ready: boolean, plan: PlanDto | undefined, notify: (message: string, kind: ToastKind) => void, more?: string): () => void {
  const until = plan?.tellCancelled ? plan.until : null, cancelled = !!until;
  const told = useRef(false);
  const tell = () => {
    told.current = true;
    // Should the service not hear it, it is said again after a reload, which does no harm.
    planCancellationTold().catch(e => notify(e instanceof Error ? e.message : String(e), 'error'));
  };
  const say = useEffectEvent(() => {
    notify([cancelledLine(plan!, until!), ...(more ? [more] : [])].join(' '), 'info');
    tell();
  });
  useEffect(() => {
    if (!cancelled) told.current = false;
    // Once only, though React runs an effect twice in development.
    else if (ready && !told.current) say();
  }, [cancelled, ready]);
  return tell;
}
