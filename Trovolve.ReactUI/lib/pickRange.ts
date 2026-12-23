/**
 * What is chosen once a finger has gone from one tile to another (Jamie, 2026-12-23): every file between the two, in the
 * order they are shown, takes what the first one became, chosen if it was not and let go of if it was; the rest is as it
 * was when the finger came down, so that going back over tiles gives them back what they had.
 */
export function pickRange(ids: readonly string[], before: ReadonlySet<string>, from: string, to: string): ReadonlySet<string> {
  const a = ids.indexOf(from), b = ids.indexOf(to);
  const on = !before.has(from);
  const next = new Set(before);
  for (const id of ids.slice(Math.min(a, b), Math.max(a, b) + 1)) if (on) next.add(id); else next.delete(id);
  return next;
}
