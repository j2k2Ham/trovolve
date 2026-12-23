import { useRef } from 'react';

/** How far a finger moves across before letting go goes to the next (to the left) or back (to the right), in pixels. */
export const SWIPE_AT = 50;

/** How little a finger moves for letting go to count as a tap, in pixels. */
export const TAP_WITHIN = 8;

/**
 * Going to the next or the one before by a swipe across, as a phone's own photos do: the handlers for what is swiped,
 * which needs `touch-pan-y` (or `touch-none`) so that the page does not take the movement for its own. A mouse dragged
 * across ends in a click on what is under it, which is then not taken for a tap.
 */
export function useSideSwipe(go: (by: 1 | -1) => void) {
  const from = useRef<{ readonly x: number; readonly y: number }>(undefined);
  const swiped = useRef(false);
  return {
    onPointerDown(e: React.PointerEvent) {
      from.current = { x: e.clientX, y: e.clientY };
      swiped.current = false;
    },
    onPointerUp(e: React.PointerEvent) {
      if (!from.current) return;
      const across = e.clientX - from.current.x, down = e.clientY - from.current.y;
      from.current = undefined;
      if (Math.abs(across) < SWIPE_AT || Math.abs(across) < Math.abs(down)) return;
      swiped.current = true;
      go(across < 0 ? 1 : -1);
    },
    onPointerCancel() { from.current = undefined; },
    onClickCapture(e: React.MouseEvent) {
      if (!swiped.current) return;
      swiped.current = false;
      e.preventDefault();
      e.stopPropagation();
    },
  };
}
