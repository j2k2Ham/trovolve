/** How long something may take, in milliseconds, before the loading card shows: what comes sooner never flashes it. */
export const LOADING_AFTER = 300;

/** How soon after one loading card goes another carries straight on from it, in milliseconds. */
export const LOADING_CARRIES = 400;

/** How long the pictures first seen are waited for, in milliseconds, before the screen is left to fill in by itself. */
export const PICTURES_WAIT = 4000;

/** When a loading card came, by the page's clock, and how long it holds back. */
export interface LoadingStart {
  readonly at: number;
  readonly after: number;
}

// When the last card that was really seen went.
let gone = -Infinity;

/** A loading card comes: held back, unless it takes over from one just seen, as the pictures of a list do from the list. */
export function beginLoading(): LoadingStart {
  const at = performance.now();
  return { at, after: at - gone < LOADING_CARRIES ? 0 : LOADING_AFTER };
}

/** A loading card goes; one that never showed leaves nothing to carry on from. */
export function endLoading({ at, after }: LoadingStart): void {
  const now = performance.now();
  if (now - at >= after) gone = now;
}
