import React, { useEffect, useRef, useState } from 'react';

/** How long after the last movement the screen counts as still, and how long after that the bar stays, in milliseconds. */
export const STILL_AFTER = 250, BAR_STAYS = 1200;
/** The handle's height, in pixels. */
const HANDLE = 56;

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
 * scrolls and for a moment after, and its handle, pressed and drawn up or down, goes anywhere in the library at once,
 * with the month it has reached beside it (Jamie, 2026-12-23). For a finger or a mouse; the keyboard and a screen reader
 * scroll the screen itself.
 */
export function FastScroll({ onScrolling }: Props) {
  const mark = useRef<HTMLSpanElement>(null);
  const track = useRef<HTMLDivElement>(null);
  const handle = useRef<HTMLDivElement>(null);
  const [shown, setShown] = useState(false);
  const [month, setMonth] = useState<string>();
  // Where in the handle it was pressed, while it is held.
  const grip = useRef<number>(undefined);
  const told = useRef(onScrolling);
  useEffect(() => { told.current = onScrolling; });
  const scroller = () => mark.current!.closest<HTMLElement>('[data-scrolls]')!;

  useEffect(() => {
    const box = scroller();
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
      told.current(false);
    };
  }, []);

  const press = (e: React.PointerEvent<HTMLDivElement>) => {
    e.currentTarget.setPointerCapture?.(e.pointerId);
    grip.current = e.clientY - e.currentTarget.getBoundingClientRect().top;
    setMonth(monthAt(scroller()));
  };
  const drag = (e: React.PointerEvent) => {
    if (grip.current === undefined) return;
    const box = scroller(), along = track.current!.getBoundingClientRect();
    const down = Math.min(1, Math.max(0, (e.clientY - grip.current - along.top) / (along.height - HANDLE)));
    box.scrollTop = down * (box.scrollHeight - box.clientHeight);
    setMonth(monthAt(box));
  };
  const letGo = () => { grip.current = undefined; setMonth(undefined); };

  const seen = shown || month !== undefined;
  return (
    <>
      <span ref={mark} hidden />
      <div ref={track} aria-hidden data-fast-scroll={seen ? 'shown' : 'hidden'} className={`pointer-events-none fixed bottom-[104px] right-0 top-[calc(var(--safe-t)+64px)] z-[15] w-12 transition-opacity duration-200 ${seen ? '' : 'opacity-0'}`}>
        <div ref={handle} data-handle onPointerDown={press} onPointerMove={drag} onPointerUp={letGo} onPointerCancel={letGo}
          className={`absolute right-0 top-0 flex w-12 touch-none items-center justify-end pr-1 ${seen ? 'pointer-events-auto' : ''}`} style={{ height: HANDLE }}>
          {month && <span className="absolute right-12 whitespace-nowrap rounded-full bg-t1 px-3.5 py-1.5 text-[14px] font-semibold text-bg shadow-bar">{month}</span>}
          <span className={`h-full rounded-full bg-t2 shadow-bar transition-[width] duration-150 ${month === undefined ? 'w-[6px]' : 'w-[10px]'}`} />
        </div>
      </div>
    </>
  );
}
