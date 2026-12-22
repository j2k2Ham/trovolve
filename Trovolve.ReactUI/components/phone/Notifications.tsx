import React from 'react';
import { daysBefore } from '../../lib/plan';
import type { NoticeChange, NoticeStateDto, PlanDto } from '../../types';
import { ListGroup } from './Controls';

/** Said under Notifications while email and text wait for the service to send them. */
export const BY_ACCOUNT = 'Email and text reminders come with a Trovolve account.';

/** How the reminder to swipe's time is said: "7:00 PM" by the phone's own clock. */
export function timeSaid(at: string) {
  const [hours, minutes] = at.split(':').map(Number);
  return new Date(2000, 0, 1, hours, minutes).toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' });
}

interface Props {
  /** Which notifications are on, once the phone has said. */
  readonly state: NoticeStateDto;
  /** The plan, whose product.json says how many days before each reminder comes. */
  readonly plan?: PlanDto;
  /** Turns one on or off, or sets the time the swipe's comes; on asks the phone first. */
  onChange(change: NoticeChange): void;
}

/**
 * Settings' Notifications (Jamie, 2026-12-22): each reminder Trovolve can send, with a box for each way it can come, by
 * push, email or text. Only push is sent by the phone itself; email and text wait for Trovolve's own service, greyed.
 */
export function NotificationsGroup({ state, plan, onChange }: Props) {
  const trial = plan?.trialReminderDays ?? 2;
  const monthly = plan?.monthlyReminderDays ?? 5;
  const yearly = plan?.yearlyReminderDays ?? 10;
  return (
    <div className="flex flex-col gap-2">
      <ListGroup header="Notifications">
        {/* The columns' names, for the eye: each box says its own to a screen reader. */}
        <li aria-hidden className="flex items-center gap-3 px-4 pb-1 pt-3 text-[12px] font-medium text-t2">
          <span className="flex-1" />
          <Columns>{['Push', 'Email', 'Text'].map(w => <span key={w} className="w-11 text-center">{w}</span>)}</Columns>
        </li>
        <Reminder name="Trial ending" detail={`${daysBefore(trial)} before a free trial ends`} on={state.trialReminder} onChange={on => onChange({ trialReminder: on })} />
        <Reminder name="Plan renewal" detail={`${daysBefore(monthly)} before the monthly plan renews, ${daysBefore(yearly)} before a yearly one`}
          on={state.renewalReminder} onChange={on => onChange({ renewalReminder: on })} />
        <Reminder name="Swipe to clean" detail={`Each day at ${timeSaid(state.swipeReminderAt)}, unless you swiped that day`}
          on={state.swipeReminder} onChange={on => onChange({ swipeReminder: on })} />
        {state.swipeReminder && (
          <li>
            <label className="flex min-h-[52px] items-center gap-3 px-4 py-2 text-[16px]">
              <span className="flex-1">Reminder time</span>
              {/* A time half typed says nothing; the service is told only a whole one. */}
              <input type="time" value={state.swipeReminderAt} onChange={e => { if (e.target.value) onChange({ swipeReminderAt: e.target.value }); }}
                className="rounded-[8px] bg-fill px-2 py-1 text-[15px] tabular-nums text-t1" />
            </label>
          </li>
        )}
        <Reminder name="Low storage" detail="When less than 10% is free, at most once a week" on={state.lowStorage} onChange={on => onChange({ lowStorage: on })} />
      </ListGroup>
      <p className="px-1 text-[13px] text-t2">{BY_ACCOUNT}</p>
    </div>
  );
}

function Columns({ children }: { readonly children: React.ReactNode }) {
  return <span className="flex shrink-0 items-center gap-1">{children}</span>;
}

/** One reminder: its name and when it comes, then its push box and the email and text boxes still to come. */
function Reminder({ name, detail, on, onChange }: { readonly name: string; readonly detail: string; readonly on: boolean; onChange(on: boolean): void }) {
  const box = 'h-[22px] w-[22px] accent-acc';
  return (
    <li className="flex min-h-[52px] items-center gap-3 px-4 py-2">
      <span className="flex min-w-0 flex-1 flex-col text-[16px]">{name}<span className="text-[13px] text-t2">{detail}</span></span>
      <Columns>
        <span className="grid w-11 place-items-center">
          <input type="checkbox" aria-label={`${name} by push`} checked={on} onChange={e => onChange(e.target.checked)} className={box} />
        </span>
        {['email', 'text'].map(way => (
          <span key={way} className="grid w-11 place-items-center">
            <input type="checkbox" aria-label={`${name} by ${way}, coming with a Trovolve account`} checked={false} disabled className={`${box} opacity-40`} />
          </span>
        ))}
      </Columns>
    </li>
  );
}
