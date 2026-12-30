import React from 'react';
import { useDevice, usePhone } from '../../lib/phone';
import { namedWith } from '../../lib/waiting';
import type { WaitingReason } from '../../types';
import { VideoStill } from '../VideoStill';
import { Still } from '../WaitingStill';
import { AddToFolderIcon, SendIcon, TickIcon, TrashIcon } from './Icons';

/** One picture or video in the grid. */
export interface GridItem {
  readonly id: string;
  /** Its name, which a screen reader says for it. */
  readonly name: string;
  /** Its preview; a video's is a still from it. */
  readonly thumbnail: string;
  readonly isVideo: boolean;
  /** Why there is no preview of it, where this device cannot read it. */
  readonly waiting?: WaitingReason | null;
  /** How long a video plays, as shown on it ("0:42"); absent for a picture. */
  readonly duration?: string;
  /** It is on the computer, checked: a small tick at its foot says so. */
  readonly backedUp?: boolean;
}

interface GridProps {
  readonly items: readonly GridItem[];
  /** Tapping chooses rather than opens. */
  readonly selecting?: boolean;
  readonly selected?: ReadonlySet<string>;
  /** One part of a larger grid, which gives it its margins and corners. */
  readonly part?: boolean;
  onTap(id: string): void;
}

/**
 * Pictures and videos as square tiles, edge to edge with 2 px between: three across on a phone; on a tablet eight, its
 * corners rounded, inside the margins. While choosing, each has a circle, filled when chosen.
 */
export function PhotoGrid({ items, selecting, selected, part, onTap }: GridProps) {
  const { ios, tablet } = usePhone();
  const device = useDevice();
  return (
    <ul className={`grid gap-[2px] ${tablet ? `grid-cols-8 ${part ? '' : 'mx-4 overflow-hidden rounded-[14px]'}` : 'grid-cols-3'}`}>
      {items.map(item => {
        const on = !!selected?.has(item.id);
        // Android draws a chosen tile smaller, its corners round; an iPhone only fills its circle.
        const shrunk = on && !ios ? 'left-2 top-2 h-[calc(100%-16px)] w-[calc(100%-16px)] rounded-[14px]' : 'left-0 top-0 h-full w-full';
        return (
          <li key={item.id}>
            <button type="button" data-pick={item.id} aria-label={namedWith(item.name, item, device)} aria-pressed={selecting ? on : undefined} onClick={() => onTap(item.id)}
              className="relative block aspect-square w-full overflow-hidden bg-fill">
              {item.isVideo
                ? <VideoStill src={item.thumbnail} className={`absolute transition-all duration-150 ${shrunk}`} />
                : <Still waiting={item.waiting} src={item.thumbnail} loading="lazy" draggable={false} className={`absolute object-cover transition-all duration-150 ${shrunk}`} />}
              {item.backedUp && (
                <span role="img" aria-label="On the computer" className="absolute bottom-1.5 left-1.5 grid h-[18px] w-[18px] place-items-center rounded-full bg-black/[.52] text-white"><TickIcon size={11} /></span>
              )}
              {item.duration && <span className="absolute bottom-1 right-1.5 text-[12px] font-semibold text-white [text-shadow:0_1px_3px_rgba(0,0,0,.6)]">{item.duration}</span>}
              {selecting && (
                <span aria-hidden className={`absolute grid h-6 w-6 place-items-center rounded-full border-[1.5px] border-white ${on ? 'bg-acc' : 'bg-black/20'} ${ios ? 'bottom-1.5 right-1.5' : 'left-1.5 top-1.5'}`}>
                  {on && <TickIcon />}
                </span>
              )}
            </button>
          </li>
        );
      })}
    </ul>
  );
}

interface SelectEverythingProps {
  /** How many are shown, and how many of them are chosen. */
  readonly of: number;
  readonly chosen: number;
  onChange(all: boolean): void;
}

/** While choosing: a tick box that chooses everything shown, or lets go of it all; half ticked while some are chosen. */
export function SelectEverything({ of, chosen, onChange }: SelectEverythingProps) {
  const { ios } = usePhone();
  const all = of > 0 && chosen === of;
  return (
    <button type="button" role="checkbox" aria-checked={all ? true : chosen > 0 ? 'mixed' : false} disabled={of === 0} onClick={() => onChange(!all)}
      className="flex min-h-[44px] items-center gap-2.5 self-start text-[16px] font-medium disabled:opacity-40">
      <span aria-hidden className={`grid h-6 w-6 place-items-center ${ios ? 'rounded-full' : 'rounded-[4px]'} ${chosen > 0 ? 'bg-acc text-on-acc' : 'border-2 border-t3'}`}>
        {all ? <TickIcon /> : chosen > 0 && <span className="h-[2px] w-3 rounded-full bg-current" />}
      </span>
      Select all {of.toLocaleString()}
    </button>
  );
}

/** A month's header over its part of the grid: the month, and how many it holds. */
export function MonthHeader({ month, count }: { readonly month: string; readonly count: string }) {
  return (
    <div className="flex items-baseline justify-between gap-3 px-4 pb-2 pt-3.5">
      <h2 className="font-title text-[17px] font-semibold">{month}</h2>
      <span className="text-[13px] text-t2">{count}</span>
    </div>
  );
}

interface SelectionBarProps {
  readonly count: number;
  onSend(): void;
  onPut(): void;
  onDelete(): void;
}

/**
 * What can be done with what is chosen, in place of the tab bar: Send, put in an album or folder, and Delete. Faint
 * while nothing is chosen. Floating glass on an iPhone, a bar across the foot on Android, floating in the middle on a tablet.
 */
export function SelectionBar({ count, onSend, onPut, onDelete }: SelectionBarProps) {
  const { ios, tablet, words } = usePhone();
  const place = tablet
    ? 'bottom-7 inset-x-0 mx-auto w-[min(420px,calc(100%-32px))] rounded-full p-1 shadow-bar [border:var(--bar-bd)] backdrop-blur-[24px] backdrop-saturate-[1.8]'
    : ios
      ? 'bottom-[22px] inset-x-4 rounded-full p-1 shadow-bar [border:var(--bar-bd)] backdrop-blur-[24px] backdrop-saturate-[1.8]'
      : 'bottom-[var(--safe-b)] inset-x-0';
  const none = count === 0;
  const action = 'flex flex-col items-center justify-center gap-[3px] rounded-full text-[11.5px] font-semibold disabled:opacity-40';
  return (
    <div role="toolbar" aria-label="What is selected" className={`fixed z-20 grid h-16 animate-toast-in grid-cols-3 bg-bar ${place}`}>
      <button type="button" disabled={none} onClick={onSend} className={`${action} text-t1`}><SendIcon size={22} />Send</button>
      <button type="button" disabled={none} onClick={onPut} className={`${action} text-t1`}><AddToFolderIcon size={22} />{words.put}</button>
      <button type="button" disabled={none} onClick={onDelete} className={`${action} text-danger-t`}><TrashIcon size={22} />Delete</button>
    </div>
  );
}
