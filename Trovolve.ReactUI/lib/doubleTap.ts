import { useEffect, useEffectEvent, useRef } from 'react';
import { TAP_WITHIN } from './sideSwipe';

/** How soon a second tap or click on the same file must come to open it, in milliseconds. */
export const DOUBLE_TAP_MS = 350;

/** How far from the first tap the second may land, in pixels: a finger does not come down twice on the same spot. */
const SECOND_WITHIN = 40;

// The finger, or the mouse, is followed itself: for two quick taps an iPhone's or iPad's web view sends one click, not
// two (found on an iPad, 2026-12-23), so counting clicks missed them. It is followed everywhere, from the start, as the
// click of two taps may be what opens the screen that asks about them.
let taps = 0;
let both = false;
let down = { x: 0, y: 0, second: false };
let last: { readonly x: number; readonly y: number; readonly at: number; readonly on: Element | null } = { x: 0, y: 0, at: -Infinity, on: null };
const buttonOf = (e: Event) => (e.target instanceof Element ? e.target.closest('button') : null);
const apart = (e: PointerEvent, from: { readonly x: number; readonly y: number }) => Math.hypot(e.clientX - from.x, e.clientY - from.y);

// Where the page is built there is no one to tap.
globalThis.addEventListener?.('pointerdown', e => {
  taps++;
  both = false;
  // From the first tap's end to the second's start, as the system counts it: how long a finger stays is its own affair.
  down = { x: e.clientX, y: e.clientY, second: e.timeStamp - last.at < DOUBLE_TAP_MS && apart(e, last) < SECOND_WITHIN && buttonOf(e) === last.on };
}, { capture: true, passive: true });
globalThis.addEventListener?.('pointerup', e => {
  const still = apart(e, down) <= TAP_WITHIN;
  both = still && down.second;
  last = { x: e.clientX, y: e.clientY, at: still && !both ? e.timeStamp : -Infinity, on: buttonOf(e) };
}, { capture: true, passive: true });

/**
 * Whether the click being answered ends two taps on the same thing, however many clicks were sent for them. Said once:
 * asked again of the same click, no. It is asked at the click, not as the finger lifts, so that the click does not fall
 * on what the two taps open.
 */
export function endsTwoTaps(): boolean {
  const was = both;
  both = false;
  return was;
}

/**
 * A tap that also opens a file when it comes twice (Jamie, 2026-12-22, Clean up): each tap changes what it changes at
 * once, and a second on the same file puts back what the first changed, then opens the file. So a double tap leaves
 * which file is kept as it was, also where one click is sent for both taps and the first changed nothing. Returns what
 * each click calls, with what it changes and what opens the file.
 */
export function useDoubleTap<S>(state: S, putBack: (before: S) => void) {
  const first = useRef<{ readonly tap: number; readonly before: S }>(undefined);
  return (change: () => void, open: () => void) => {
    if (!endsTwoTaps()) {
      first.current = { tap: taps, before: state };
      change();
      return;
    }
    // The first tap's own click may come only once the second has begun.
    if (first.current && first.current.tap >= taps - 1) putBack(first.current.before);
    open();
  };
}

/**
 * Two taps on a file of which the first may be the one that opened it full screen: the second can then come anywhere on
 * the screen, as the file was tapped where it stood in the grid, so until `DOUBLE_TAP_MS` have passed the buttons there
 * take no finger (`data-opening`, globals.css) and a tap over one is the second tap. Where one click is sent for both
 * taps, it opened the file at the second, and that counts at once. Afterwards only two taps on what is marked `data-taps`,
 * and not on a button in it, count. Returns what the full screen takes: its ref and its handlers.
 */
export function useTapTwice(twice: () => void) {
  const screen = useRef<HTMLDivElement>(null);
  const last = useRef(0);
  const from = useRef<{ readonly x: number; readonly y: number }>(undefined);
  const openedByTwo = useEffectEvent(() => {
    const two = endsTwoTaps();
    if (two) twice();
    return two;
  });
  useEffect(() => {
    const box = screen.current!;
    // One click for both taps opened this: they are over.
    last.current = openedByTwo() ? 0 : performance.now();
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
