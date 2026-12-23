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

// The cards there are, with when each came; those of a tab not showing are among them, and take up no room.
const cards = new Map<HTMLElement, LoadingStart>();
const onScreen = (card: HTMLElement) => card.getClientRects().length > 0;

/**
 * A loading card comes: held back, unless it takes over from one just seen, as the pictures of a list do from the list,
 * or from one still up.
 */
export function beginLoading(): LoadingStart {
  const at = performance.now();
  const carries = at - gone < LOADING_CARRIES || [...cards].some(([card, start]) => onScreen(card) && at - start.at >= start.after);
  return { at, after: carries ? 0 : LOADING_AFTER };
}

/** A loading card goes; one that never showed leaves nothing to carry on from. */
export function endLoading({ at, after }: LoadingStart): void {
  const now = performance.now();
  if (now - at >= after) gone = now;
}

/**
 * Keeps to one card at a time while several things are waited for at once: of those on the screen only the one drawn
 * last, over the others, is seen, and the next once it goes. Looked at again whenever one comes, goes, or is shown or
 * hidden with its tab. Gives back what takes the card away.
 */
export function oneCardAtATime(card: HTMLElement, start: LoadingStart): () => void {
  cards.set(card, start);
  const watch = new ResizeObserver(settle);
  watch.observe(card);
  settle();
  return () => { watch.disconnect(); cards.delete(card); settle(); };
}

function settle() {
  let covered = false;
  const lastFirst = [...cards.keys()].sort((a, b) => (a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING ? 1 : -1));
  for (const card of lastFirst) {
    // One in a tab not showing stays as it was, so that two are never there together as the tab comes back.
    if (!onScreen(card)) continue;
    // Hidden, it keeps its room, so that its tab being shown or hidden is still noticed.
    card.style.visibility = covered ? 'hidden' : '';
    covered = true;
  }
}
