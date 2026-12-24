import React, { useEffect, useRef, useState } from 'react';
import { BAR_STAYS, HANDLE, MonthReached, useScrollHandle } from './FastScroll';

/** The shortest the bar of a strip that scrolls sideways is, in pixels, and how thick it is. */
const SHORTEST = 32, THICK = 3;

/**
 * The scroll bar of everything that scrolls on a phone or tablet (Jamie, 2026-12-23): every screen, list, sheet and window,
 * whichever scrolls, as only one does at a time. It shows while that scrolls and for a moment after, at its right edge
 * clear of the header and the tabs, and its handle can be drawn up or down, as Library's can (`FastScroll`, which keeps
 * its own). A strip that scrolls sideways, such as Library's filters, has a thin bar under it, only to look at. The
 * keyboard and a screen reader scroll the screen itself. A computer draws its own.
 */
export function ScrollBars() {
  const track = useRef<HTMLDivElement>(null);
  const handle = useRef<HTMLDivElement>(null);
  const across = useRef<HTMLDivElement>(null);
  const box = useRef<HTMLElement>(undefined);
  const [shown, setShown] = useState<'down' | 'across'>();
  const tall = () => Math.min(HANDLE, track.current!.clientHeight / 2);
  const { month, hold } = useScrollHandle(track, tall, () => box.current!);

  useEffect(() => {
    let away: ReturnType<typeof setTimeout> | undefined;
    const onScroll = (e: Event) => {
      const moved = e.target;
      if (!(moved instanceof HTMLElement) || moved.dataset.ownBar !== undefined) return;
      const down = moved.scrollHeight - moved.clientHeight, aside = moved.scrollWidth - moved.clientWidth;
      if (down <= 0 && aside <= 0) return;
      const at = moved.getBoundingClientRect();
      if (down > 0) {
        box.current = moved;
        const bar = track.current!, room = parseFloat(getComputedStyle(moved).paddingBottom) || 0;
        bar.style.setProperty('--at', `${at.top}px`);
        bar.style.setProperty('--foot', `${window.innerHeight - at.bottom + room}px`);
        bar.style.setProperty('--side', `${window.innerWidth - at.right}px`);
        handle.current!.style.height = `${tall()}px`;
        handle.current!.style.transform = `translateY(${Math.min(1, Math.max(0, moved.scrollTop / down)) * (bar.clientHeight - tall())}px)`;
      } else {
        const wide = Math.max(SHORTEST, moved.clientWidth ** 2 / moved.scrollWidth), look = across.current!.style;
        look.width = `${wide}px`;
        look.left = `${at.left + Math.min(1, Math.max(0, moved.scrollLeft / aside)) * (moved.clientWidth - wide)}px`;
        look.top = `${at.bottom - THICK}px`;
      }
      setShown(down > 0 ? 'down' : 'across');
      clearTimeout(away);
      away = setTimeout(() => setShown(undefined), BAR_STAYS);
    };
    // A tap, or going back, may take away what scrolled: its bar does not stay behind over what comes.
    const gone = (e: Event) => { if (!(e.target instanceof Node && track.current!.contains(e.target))) setShown(undefined); };
    // Scrolling does not bubble, but is heard on its way down.
    document.addEventListener('scroll', onScroll, { capture: true, passive: true });
    document.addEventListener('click', gone, true);
    window.addEventListener('popstate', gone);
    return () => {
      clearTimeout(away);
      document.removeEventListener('scroll', onScroll, true);
      document.removeEventListener('click', gone, true);
      window.removeEventListener('popstate', gone);
    };
  }, []);

  const seen = shown === 'down' || month !== undefined;
  return (
    <>
      <div ref={track} aria-hidden data-scroll-bar={seen ? 'shown' : 'hidden'}
        className={`pointer-events-none fixed bottom-[calc(var(--foot,0px)+8px)] right-[var(--side,0px)] top-[max(calc(var(--at,0px)+8px),calc(var(--safe-t)+64px))] z-[60] w-6 transition-opacity duration-200 ${seen ? '' : 'opacity-0'}`}>
        <div ref={handle} data-handle {...hold} className={`absolute right-0 top-0 flex w-6 touch-none items-center justify-end pr-1 ${seen ? 'pointer-events-auto' : ''}`}>
          <MonthReached month={month} />
          <span className={`h-full rounded-full bg-t2 shadow-bar transition-[width] duration-150 ${month === undefined ? 'w-[5px]' : 'w-[9px]'}`} />
        </div>
      </div>
      <div ref={across} aria-hidden data-scroll-bar-across={shown === 'across' ? 'shown' : 'hidden'}
        className={`pointer-events-none fixed z-[60] rounded-full bg-t2 transition-opacity duration-200 ${shown === 'across' ? '' : 'opacity-0'}`} style={{ height: THICK }} />
    </>
  );
}
