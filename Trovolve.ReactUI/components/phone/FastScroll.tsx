import React, { useEffect, useRef, useState } from 'react';

/** How long after the last movement the screen counts as still, and how long after that the bar stays, in milliseconds. */
export const STILL_AFTER = 250, BAR_STAYS = 1200;
/** The handle's height, in pixels. */
export const HANDLE = 56;
/** How far the handle goes for a finger's movement: a little less than the finger, for a finer hold (Jamie, 2026-12-23). */
export const PACE = 0.9;
/** How far past the bar's end a finger goes to make up what the handle lagged and reach the library's own end, in pixels. */
const PAST = 60;

/** How far down the library a finger has taken the bar, from 0 to 1: from where it was pressed, at the bar's own pace. */
function reached(from: number, finger: number, past: number): number {
  const down = from + (Math.min(1, Math.max(0, finger)) - from) * PACE;
  const over = Math.min(1, past / PAST);
  return finger > 1 ? down + (1 - down) * over : finger < 0 ? down * (1 - over) : down;
}

/**
 * A scroll bar's handle held by a finger or a mouse: pressed and drawn along `track`, it takes `scroller` with it.
 * `tall` is the handle's height. `month` is what the screen has reached while held, nothing where there are no months,
 * and undefined once let go.
 */
export function useScrollHandle(track: React.RefObject<HTMLElement | null>, tall: () => number, scroller: () => HTMLElement) {
  const [month, setMonth] = useState<string>();
  // Where in the handle it was pressed, and how far down the bar the handle was, while it is held.
  const grip = useRef<{ readonly at: number; readonly from: number }>(undefined);
  const letGo = () => { grip.current = undefined; setMonth(undefined); };
  const hold = {
    onPointerDown(e: React.PointerEvent<HTMLElement>) {
      e.currentTarget.setPointerCapture?.(e.pointerId);
      const top = e.currentTarget.getBoundingClientRect().top, along = track.current!.getBoundingClientRect();
      grip.current = { at: e.clientY - top, from: (top - along.top) / (along.height - tall()) };
      setMonth(monthAt(scroller()));
    },
    onPointerMove(e: React.PointerEvent) {
      if (grip.current === undefined) return;
      const box = scroller(), along = track.current!.getBoundingClientRect();
      const gone = e.clientY - grip.current.at - along.top, whole = along.height - tall();
      box.scrollTop = reached(grip.current.from, gone / whole, Math.max(-gone, gone - whole)) * (box.scrollHeight - box.clientHeight);
      setMonth(monthAt(box));
    },
    onPointerUp: letGo, onPointerCancel: letGo,
  };
  return { month, hold };
}

/** The month a held handle has reached, said beside it. */
export function MonthReached({ month }: { readonly month: string | undefined }) {
  return month ? <span className="absolute right-12 whitespace-nowrap rounded-full bg-t1 px-3.5 py-1.5 text-[14px] font-semibold text-bg shadow-bar">{month}</span> : null;
}

interface Props {
  /** Told when the screen starts to scroll, and when it has stopped. */
  onScrolling(scrolling: boolean): void;
}

/** The month at the top of what is seen, from the sections that say theirs. */
function monthAt(box: HTMLElement): string {
  const top = box.getBoundingClientRect().top + 80;
  const passed = [...box.querySelectorAll<HTMLElement>('[data-month]')].filter(m => m.getBoundingClientRect().top <= top);
  return passed.at(-1)?.dataset.month ?? '';
}

/**
 * A scroll bar at the right of the screen that scrolls (marked `data-scrolls`) around it: it shows while the screen
 * scrolls and for a moment after, and its handle, pressed and drawn up or down, goes anywhere in the library at once, a little behind the finger,
 * with the month it has reached beside it (Jamie, 2026-12-23). For a finger or a mouse; the keyboard and a screen reader
 * scroll the screen itself.
 */
export function FastScroll({ onScrolling }: Props) {
  const mark = useRef<HTMLSpanElement>(null);
  const track = useRef<HTMLDivElement>(null);
  const handle = useRef<HTMLDivElement>(null);
  const [shown, setShown] = useState(false);
  const told = useRef(onScrolling);
  useEffect(() => { told.current = onScrolling; });
  const scroller = () => mark.current!.closest<HTMLElement>('[data-scrolls]')!;
  const { month, hold } = useScrollHandle(track, () => HANDLE, scroller);

  useEffect(() => {
    const box = scroller();
    // The bar every other screen has (`ScrollBars`) stays away from this one.
    box.dataset.ownBar = '';
    let still: ReturnType<typeof setTimeout> | undefined, away: ReturnType<typeof setTimeout> | undefined;
    const onScroll = () => {
      const most = box.scrollHeight - box.clientHeight;
      if (most <= 0) return;
      const down = Math.min(1, Math.max(0, box.scrollTop / most));
      handle.current!.style.transform = `translateY(${down * (track.current!.clientHeight - HANDLE)}px)`;
      setShown(true);
      told.current(true);
      clearTimeout(still);
      clearTimeout(away);
      still = setTimeout(() => told.current(false), STILL_AFTER);
      away = setTimeout(() => setShown(false), BAR_STAYS);
    };
    box.addEventListener('scroll', onScroll, { passive: true });
    return () => {
      clearTimeout(still);
      clearTimeout(away);
      box.removeEventListener('scroll', onScroll);
      delete box.dataset.ownBar;
      told.current(false);
    };
  }, []);

  const seen = shown || month !== undefined;
  return (
    <>
      <span ref={mark} hidden />
      <div ref={track} aria-hidden data-fast-scroll={seen ? 'shown' : 'hidden'} className={`pointer-events-none fixed bottom-[104px] right-0 top-[calc(var(--safe-t)+64px)] z-[15] w-12 transition-opacity duration-200 ${seen ? '' : 'opacity-0'}`}>
        <div ref={handle} data-handle {...hold}
          className={`absolute right-0 top-0 flex w-12 touch-none items-center justify-end pr-1 ${seen ? 'pointer-events-auto' : ''}`} style={{ height: HANDLE }}>
          <MonthReached month={month} />
          <span className={`h-full rounded-full bg-t2 shadow-bar transition-[width] duration-150 ${month === undefined ? 'w-[6px]' : 'w-[10px]'}`} />
        </div>
      </div>
    </>
  );
}
