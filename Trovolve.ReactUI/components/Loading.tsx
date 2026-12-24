import React, { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { beginLoading, endLoading, oneCardAtATime } from '../lib/loading';
import { MARK_LAYERS } from './TrovolveBrand';

/** The Trovolve mark at work: its five layers drift apart like loose photos and gather again, over a glow. Decoration only. */
export function LoadingMark({ size = 76 }: { /** The height, in pixels. */ readonly size?: number }) {
  return (
    <span aria-hidden className="loading-mark" style={{ width: (size * 66) / 60, height: size }}>
      <svg width="100%" height="100%" viewBox="17 21 66 60">
        {MARK_LAYERS.map((points, i) => <polygon key={points} points={points} strokeWidth={2.2} strokeLinejoin="round" className={`loading-layer loading-layer-${i + 1}`} />)}
      </svg>
    </span>
  );
}

interface Props {
  /** What is being loaded, as "Finding your trips…". */
  readonly says: string;
  /** How things stand meanwhile, under it, as "No photos or videos yet.". */
  readonly soFar?: string;
  /** How far it has got, where the service says: how many files of how many. */
  readonly progress?: { readonly done: number; readonly total: number };
  /** What went wrong, if anything did: said in the screen, in place of a card that would never go. */
  readonly failed?: unknown;
}

/**
 * Whatever a screen or window shows is still being fetched (Jamie, 2026-12-23): a card over it, in the middle, with the
 * mark at work, once it has taken a moment. It dims what is under it but takes no press, so Back, the tabs and a window's
 * own buttons work meanwhile, and it goes with the screen it belongs to. Of several at once, one is seen.
 */
export function Loading({ says, soFar, progress, failed }: Props) {
  if (failed !== undefined) {
    return <p role="alert" className="px-4 py-10 text-center text-[15px] text-t2">This could not be loaded: {failed instanceof Error ? failed.message : String(failed)}</p>;
  }
  return <Card says={says} soFar={soFar} progress={progress} />;
}

function Card({ says, soFar, progress }: Omit<Props, 'failed'>) {
  const [start] = useState(beginLoading);
  const card = useRef<HTMLDivElement>(null);
  useEffect(() => () => endLoading(start), [start]);
  // Before anything is drawn, so that two are never seen together.
  useLayoutEffect(() => oneCardAtATime(card.current!, start), [start]);
  const counted = progress !== undefined && progress.total > 0;
  return (
    <div ref={card} data-loading className="loading pointer-events-none fixed inset-0 z-20 grid place-items-center p-6" style={{ animationDelay: `${start.after}ms` }}>
      <div className="loading-card flex w-[272px] max-w-full flex-col items-center gap-6 px-6 pb-7 pt-9 text-center text-t1">
        <LoadingMark />
        <div role="status" className="flex w-full flex-col items-center gap-3">
          <p className="text-[16px] font-semibold leading-snug">{says}</p>
          {soFar && <p className="-mt-1.5 text-[14px] leading-snug text-t2">{soFar}</p>}
          {counted && <>
            <span aria-hidden className="h-1.5 w-full overflow-hidden rounded-full bg-[var(--fill,var(--s3))]">
              <span className="block h-full rounded-full bg-[var(--acc,var(--brand))] transition-[width] duration-500" style={{ width: `${(progress.done / progress.total) * 100}%` }} />
            </span>
            <p className="text-[13px] tabular-nums text-t2">{progress.done.toLocaleString()} of {progress.total.toLocaleString()}</p>
          </>}
        </div>
      </div>
    </div>
  );
}

// What of the page the person can see of a grid: the box it scrolls in, or the window.
function viewOf(grid: Element) {
  let box: Element | null = grid;
  while (box && !/auto|scroll/.test(getComputedStyle(box).overflowY)) box = box.parentElement;
  return box?.getBoundingClientRect() ?? { top: 0, left: 0, bottom: window.innerHeight, right: window.innerWidth };
}

/** Whether any of a grid's pictures that can be seen is still coming. One further on is not fetched until it is scrolled to. */
function stillComing(grid: Element) {
  const view = viewOf(grid);
  return [...grid.querySelectorAll('img')].some(picture => {
    if (picture.complete) return false;
    const { width, top, bottom, left, right } = picture.getBoundingClientRect();
    return width > 0 && bottom > view.top && right > view.left && top < view.bottom && left < view.right;
  });
}

/**
 * Put beside a grid of previews: while those to be seen are still coming, the loading card shows, so that a screen comes
 * whole rather than as empty tiles. It goes the moment the last of them is in, on no timer (Jamie, 2026-12-23), or as
 * soon as the person scrolls on.
 */
export function PicturesLoading({ of, says }: {
  /** What the grid shows: looked at again when it is something else, such as another page. */
  readonly of: string;
  /** What the card says is being loaded. */
  readonly says: string;
}) {
  // Out of the flow, so that it leaves no gap among what it stands beside.
  const here = useRef<HTMLSpanElement>(null);
  const [waiting, setWaiting] = useState(false);
  useEffect(() => {
    const grid = here.current!.parentElement!, over = new AbortController();
    const stop = () => { over.abort(); changes.disconnect(); setWaiting(false); };
    // Looked at afresh each time, not counted down from those there at first: as more of the library is read, a picture
    // may be moved out of sight, where it is not fetched, or be taken away, and never say it has come.
    const look = () => { if (stillComing(grid)) setWaiting(true); else stop(); };
    const changes = new MutationObserver(look);
    // Once the grid is laid out, as only then is it known which are seen.
    const laid = requestAnimationFrame(() => {
      look();
      if (over.signal.aborted) return;
      changes.observe(grid, { childList: true, subtree: true, attributeFilter: ['src'] });
      // A picture says it has come, or cannot, to nothing above it, so it is caught on the way down; so is a scroll,
      // whether by a finger, a wheel, the keyboard or a scroll bar.
      for (const event of ['load', 'error']) grid.addEventListener(event, look, { capture: true, signal: over.signal });
      const scrolled = (e: Event) => { if ((e.target as Node).contains(grid)) stop(); };
      window.addEventListener('scroll', scrolled, { capture: true, passive: true, signal: over.signal });
    });
    return () => { cancelAnimationFrame(laid); stop(); };
  }, [of]);
  return <span ref={here} className="absolute">{waiting && <Loading says={says} />}</span>;
}
