import React, { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { beginLoading, endLoading, oneCardAtATime, PICTURES_WAIT } from '../lib/loading';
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

const seen = (picture: Element) => {
  const { width, top, bottom, left, right } = picture.getBoundingClientRect();
  return width > 0 && bottom > 0 && right > 0 && top < window.innerHeight && left < window.innerWidth;
};

/**
 * Put beside a grid of previews: while those first seen are still coming, the loading card shows, so that a screen comes
 * whole rather than as empty tiles. It goes once they are in, as soon as the person scrolls on, or after `PICTURES_WAIT`.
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
    const coming = new Set<EventTarget>();
    const over = new AbortController();
    const stop = () => { over.abort(); setWaiting(false); };
    const came = (e: Event) => { coming.delete(e.currentTarget!); if (coming.size === 0) stop(); };
    let limit: ReturnType<typeof setTimeout> | undefined;
    // Once the grid is laid out, as only then is it known which are seen.
    const laid = requestAnimationFrame(() => {
      for (const picture of here.current!.parentElement!.querySelectorAll('img')) {
        if (picture.complete || !seen(picture)) continue;
        coming.add(picture);
        for (const event of ['load', 'error']) picture.addEventListener(event, came, { signal: over.signal });
      }
      if (coming.size === 0) return;
      setWaiting(true);
      limit = setTimeout(stop, PICTURES_WAIT);
      // However it is scrolled: by a finger, a wheel, the keyboard or a scroll bar. What scrolls tells only those above it, so it is caught on its way down.
      const scrolled = (e: Event) => { if ((e.target as Node).contains(here.current)) stop(); };
      window.addEventListener('scroll', scrolled, { capture: true, passive: true, signal: over.signal });
    });
    return () => { cancelAnimationFrame(laid); clearTimeout(limit); stop(); };
  }, [of]);
  return <span ref={here} className="absolute">{waiting && <Loading says={says} />}</span>;
}
