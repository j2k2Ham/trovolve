import { useRef } from 'react';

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
