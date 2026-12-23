import { useEffect, useRef } from 'react';
import { TAP_WITHIN } from './sideSwipe';

/** How soon a second tap or click on the same file must come to open it, in milliseconds. */
export const DOUBLE_TAP_MS = 350;

/**
 * A tap that also opens a file when it comes twice (Jamie, 2026-12-22, Clean up): each tap changes what it changes at
 * once, and a second on the same file within `DOUBLE_TAP_MS` puts back what the first changed, then opens the file. So
 * a double tap leaves which file is kept as it was. Returns what each tap calls, with the file's id and the tap's time.
 */
export function useDoubleTap<S>(state: S, putBack: (before: S) => void) {
  const last = useRef<{ readonly id: string; readonly at: number; readonly before: S }>(undefined);
  return (id: string, at: number, change: () => void, open: () => void) => {
    const first = last.current;
    if (first?.id === id && at - first.at < DOUBLE_TAP_MS) {
      last.current = undefined;
      putBack(first.before);
      open();
      return;
    }
    last.current = { id, at, before: state };
    change();
  };
}

/**
 * Two taps on a file of which the first may be the one that opened it full screen: the second can then come anywhere on
 * the screen, as the file was tapped where it stood in the grid, so until `DOUBLE_TAP_MS` have passed the buttons there
 * take no finger (`data-opening`, globals.css) and a tap over one is the second tap. Afterwards only two taps on what is
 * marked `data-taps`, and not on a button in it, count. Returns what the full screen takes: its ref and its handlers.
 */
export function useTapTwice(twice: () => void) {
  const screen = useRef<HTMLDivElement>(null);
  const last = useRef(0);
  const from = useRef<{ readonly x: number; readonly y: number }>(undefined);
  useEffect(() => {
    const box = screen.current!;
    last.current = performance.now();
    box.dataset.opening = '';
    const over = setTimeout(() => { delete box.dataset.opening; }, DOUBLE_TAP_MS);
    return () => clearTimeout(over);
  }, []);
  return {
    screen,
    taps: {
      onPointerDown(e: React.PointerEvent<HTMLElement>) {
        const on = e.target as Element;
        const counts = 'opening' in e.currentTarget.dataset || (on.closest('[data-taps]') && !on.closest('button'));
        from.current = counts ? { x: e.clientX, y: e.clientY } : undefined;
      },
      onPointerUp(e: React.PointerEvent<HTMLElement>) {
        const at = from.current;
        from.current = undefined;
        if (!at || Math.hypot(e.clientX - at.x, e.clientY - at.y) > TAP_WITHIN) return;
        const now = performance.now(), second = now - last.current < DOUBLE_TAP_MS;
        last.current = second ? 0 : now;
        if (second) twice();
      },
    },
  };
}
