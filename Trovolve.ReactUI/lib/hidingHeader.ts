import { useEffect, useRef, useState } from 'react';

/** How far a screen must scroll in one direction before its header goes or comes back, in pixels, so a jitter moves nothing. */
const HEADER_SLACK = 4;

/**
 * A header that slides up out of sight, fading, as what holds it scrolls down, and back as it scrolls up (Jamie, 2026-12-22);
 * near the top it always shows. Only what scrolls (marked `data-scrolls`) moves it, and only while `on`.
 * `sliding` is the header's classes: it stays at the top, over what scrolls under it, on `background`.
 */
export function useHidingHeader(on: boolean, background: string) {
  const headerRef = useRef<HTMLElement>(null);
  const [hidden, setHidden] = useState(false);
  useEffect(() => {
    const box = on ? headerRef.current!.closest<HTMLElement>('[data-scrolls]') : null;
    if (!box) return undefined;
    let last = box.scrollTop;
    const onScroll = () => {
      const top = box.scrollTop;
      if (top <= headerRef.current!.offsetHeight) setHidden(false);
      else if (top > last + HEADER_SLACK) setHidden(true);
      else if (top < last - HEADER_SLACK) setHidden(false);
      else return;
      last = top;
    };
    box.addEventListener('scroll', onScroll, { passive: true });
    // No longer hiding, as when choosing in Library ends, it is there again, to be seen and pressed.
    return () => { box.removeEventListener('scroll', onScroll); setHidden(false); };
  }, [on]);
  const sliding = on ? `sticky top-0 z-10 ${background} transition-[transform,opacity] duration-200 ${hidden ? '-translate-y-full opacity-0' : ''}` : '';
  return { headerRef, hidden, sliding };
}
