import { describe, expect, it } from 'vitest';
import { pickRange } from '../../lib/pickRange';

const ids = ['a', 'b', 'c', 'd', 'e', 'f'];
const picked = (...from: string[]) => new Set(from);

describe('choosing by drawing a finger across tiles', () => {
  it('chooses every file from the first to the one under the finger, whichever way it goes', () => {
    expect([...pickRange(ids, picked(), 'b', 'd')]).toEqual(['b', 'c', 'd']);
    expect([...pickRange(ids, picked(), 'e', 'c')].sort()).toEqual(['c', 'd', 'e']);
    expect([...pickRange(ids, picked(), 'c', 'c')]).toEqual(['c']);
  });

  it('lets go of them when the first was chosen, and leaves the rest as they were', () => {
    expect([...pickRange(ids, picked('a', 'b', 'c', 'f'), 'b', 'd')]).toEqual(['a', 'f']);
  });

  it('gives back what it passed over when the finger goes back', () => {
    const before = picked('d');
    expect([...pickRange(ids, before, 'b', 'e')].sort()).toEqual(['b', 'c', 'd', 'e']);
    expect([...pickRange(ids, before, 'b', 'c')].sort()).toEqual(['b', 'c', 'd']);
    expect([...before]).toEqual(['d']);
  });
});
