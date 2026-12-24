import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { Loading, LoadingMark, PicturesLoading } from '../../components/Loading';
import { LOADING_AFTER, LOADING_CARRIES } from '../../lib/loading';

const card = () => document.querySelector<HTMLElement>('[data-loading]');
const holdsBack = () => card()!.style.animationDelay;

beforeEach(() => { vi.useFakeTimers(); });
// The cards go while the test's own clock runs: by the real one, a slow run's, the last was seen after the next test begins.
afterEach(() => { cleanup(); vi.useRealTimers(); vi.restoreAllMocks(); });

/** Lets time go by, with whatever was to happen in it. */
const pass = (ms: number) => act(() => { vi.advanceTimersByTime(ms); });

describe('the loading card', () => {
  it('says what is being loaded, with how far it has got once there is something to count', () => {
    const { rerender } = render(<Loading says="Finding your trips…" />);
    expect(screen.getByRole('status')).toHaveTextContent(/^Finding your trips…$/);
    rerender(<Loading says="Reading your photos and videos…" progress={{ done: 0, total: 0 }} />);
    expect(screen.getByRole('status')).toHaveTextContent(/^Reading your photos and videos…$/);
    rerender(<Loading says="Reading your photos and videos…" progress={{ done: 1500, total: 6000 }} />);
    expect(screen.getByRole('status')).toHaveTextContent('Reading your photos and videos…1,500 of 6,000');
    expect(screen.getByRole('status').querySelector<HTMLElement>('[style]')!.style.width).toBe('25%');
  });

  it('says how things stand meanwhile, where there is something to say', () => {
    render(<Loading says="Reading your photos and videos…" soFar="No photos or videos yet." progress={{ done: 3, total: 9 }} />);
    expect(screen.getByRole('status')).toHaveTextContent('Reading your photos and videos…No photos or videos yet.3 of 9');
  });

  it('takes no press, so what is under it still answers', () => {
    render(<Loading says="Finding your trips…" />);
    expect(card()!.className).toContain('pointer-events-none');
  });

  it('holds back a moment, unless it takes over from one just seen', () => {
    pass(LOADING_CARRIES * 10);
    const quick = render(<Loading says="Quick" />);
    expect(holdsBack()).toBe(`${LOADING_AFTER}ms`);
    pass(LOADING_AFTER - 1);
    quick.unmount();
    const seen = render(<Loading says="After one never seen" />);
    expect(holdsBack()).toBe(`${LOADING_AFTER}ms`);
    pass(LOADING_AFTER);
    seen.unmount();
    pass(LOADING_CARRIES - 1);
    const next = render(<Loading says="Straight after" />);
    expect(holdsBack()).toBe('0ms');
    next.unmount();
    pass(LOADING_CARRIES);
    render(<Loading says="Later" />);
    expect(holdsBack()).toBe(`${LOADING_AFTER}ms`);
  });

  describe('while several things are waited for at once', () => {
    let hiddenTab: string | undefined;
    let settled: (() => void)[];
    const seen = () => [...document.querySelectorAll<HTMLElement>('[data-loading]')].filter(c => c.style.visibility !== 'hidden' && !c.closest(`[data-tab="${hiddenTab}"]`)).map(c => c.textContent);
    beforeEach(() => {
      hiddenTab = undefined;
      settled = [];
      vi.stubGlobal('ResizeObserver', class { constructor(tell: () => void) { settled.push(tell); } observe() {} disconnect() {} });
      // The test browser lays nothing out: a card has room unless its tab is the one hidden.
      vi.spyOn(HTMLElement.prototype, 'getClientRects').mockImplementation(function (this: HTMLElement) { return (this.closest(`[data-tab="${hiddenTab}"]`) ? [] : [{}]) as unknown as DOMRectList; });
    });
    const cards = (...says: (string | undefined)[]) => <>{says.map((s, i) => <div key={i} data-tab={i}>{s && <Loading says={s} />}</div>)}</>;

    it('shows only the one drawn last, whichever came first, and the next once it goes', () => {
      const { rerender } = render(cards('Set', 'Videos', 'Trips'));
      expect(seen()).toEqual(['Trips']);
      rerender(cards('Set', 'Videos'));
      expect(seen()).toEqual(['Videos']);
      rerender(cards(undefined, 'Videos'));
      rerender(cards('Set', 'Videos'));
      expect(seen()).toEqual(['Videos']);
      rerender(cards('Set'));
      expect(seen()).toEqual(['Set']);
    });

    it('leaves one in a tab not showing out of it, until its tab is shown', () => {
      hiddenTab = '1';
      render(cards('Set', 'Videos'));
      expect(seen()).toEqual(['Set']);
      hiddenTab = '0';
      settled[0]();
      expect(seen()).toEqual(['Videos']);
      // Both there again: the one under is still hidden, before anything is looked at again.
      hiddenTab = undefined;
      settled[0]();
      hiddenTab = '0';
      settled[0]();
      hiddenTab = undefined;
      expect(seen()).toEqual(['Videos']);
    });

    it('comes at once over one still up, and holds back over one not seen yet', () => {
      pass(LOADING_CARRIES * 10);
      const { rerender } = render(cards('Set'));
      pass(LOADING_AFTER - 1);
      rerender(cards('Set', 'Videos'));
      expect(screen.getByText('Videos').closest<HTMLElement>('[data-loading]')!.style.animationDelay).toBe(`${LOADING_AFTER}ms`);
      pass(1);
      rerender(cards('Set', 'Videos', 'Trips'));
      expect(screen.getByText('Trips').closest<HTMLElement>('[data-loading]')!.style.animationDelay).toBe('0ms');
    });
  });

  it('gives way to what went wrong', () => {
    const { rerender } = render(<Loading says="Finding bursts…" failed={new Error('The phone did not answer.')} />);
    expect(screen.getByRole('alert')).toHaveTextContent('This could not be loaded: The phone did not answer.');
    expect(card()).toBeNull();
    rerender(<Loading says="Finding bursts…" failed="gone" />);
    expect(screen.getByRole('alert')).toHaveTextContent('This could not be loaded: gone');
  });

  it('draws the mark\'s five layers, for the eye only', () => {
    const { container } = render(<LoadingMark />);
    expect(container.querySelectorAll('polygon')).toHaveLength(5);
    expect(container.firstElementChild).toHaveAttribute('aria-hidden');
  });
});

describe('waiting for the pictures first seen', () => {
  const box = (top: number, left = 0, size = 100) => ({ top, left, width: size, height: size, bottom: top + size, right: left + size }) as DOMRect;
  let boxes: Record<string, DOMRect>;
  let done: Set<string>;
  beforeEach(() => {
    boxes = {};
    done = new Set();
    vi.spyOn(HTMLImageElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLImageElement) { return boxes[this.alt] ?? box(0, 0, 0); });
    vi.spyOn(HTMLImageElement.prototype, 'complete', 'get').mockImplementation(function (this: HTMLImageElement) { return done.has(this.alt); });
  });
  // A picture that has come, or failed, is complete by the time it says so.
  const came = (name: string, how: 'load' | 'error' = 'load') => { done.add(name); fireEvent[how](screen.getByAltText(name)); };
  const grid = (of: string, ...names: string[]) => <div data-testid="scrolls"><PicturesLoading of={of} says="Loading the trip's photos…" />{names.map(n => <img key={n} alt={n} src="x" />)}</div>;

  it('shows the card until each one on the screen has come or failed, whatever is still coming out of sight', () => {
    boxes = { a: box(0), b: box(0, 100), here: box(0, 200), below: box(window.innerHeight), above: box(-100), before: box(0, -100), beside: box(0, window.innerWidth) };
    done.add('here');
    render(grid('all', 'a', 'b', 'here', 'below', 'above', 'before', 'beside', 'hidden'));
    expect(card()).toBeNull();
    pass(20);
    expect(screen.getByRole('status')).toHaveTextContent('Loading the trip\'s photos…');
    came('a');
    expect(card()).not.toBeNull();
    // On no timer: however long the last takes.
    pass(10 * 60_000);
    expect(card()).not.toBeNull();
    came('b', 'error');
    expect(card()).toBeNull();
  });

  it('shows nothing when all are in, and looks again when the grid shows something else', () => {
    boxes = { a: box(0), b: box(0) };
    done.add('a');
    const { rerender } = render(grid('all', 'a'));
    pass(20);
    expect(card()).toBeNull();
    rerender(grid('videos', 'b'));
    pass(20);
    expect(card()).not.toBeNull();
  });

  it('waits for no picture taken away or moved out of sight before it came, and for one that takes its place', async () => {
    boxes = { a: box(0), b: box(0, 100), c: box(0) };
    const { rerender } = render(grid('all', 'a', 'b'));
    pass(20);
    // More of the library is read: a newer one takes a's place, and b goes below what is seen, where it is not fetched.
    boxes = { ...boxes, b: box(window.innerHeight) };
    rerender(grid('all', 'c', 'b'));
    await act(async () => {});
    expect(card()).not.toBeNull();
    came('c');
    expect(card()).toBeNull();
    rerender(grid('again', 'd'));
    boxes = { d: box(0) };
    pass(20);
    expect(card()).not.toBeNull();
    rerender(grid('again'));
    await act(async () => {});
    expect(card()).toBeNull();
  });

  it('waits only for what can be seen in the box the grid scrolls in, not for what is on the page beyond it', () => {
    boxes = { a: box(0), b: box(300) };
    vi.spyOn(HTMLDivElement.prototype, 'getBoundingClientRect').mockReturnValue(box(0, 0, 200));
    render(<div style={{ overflowY: 'auto' }}>{grid('all', 'a', 'b')}</div>);
    pass(20);
    expect(card()).not.toBeNull();
    came('a');
    expect(card()).toBeNull();
  });

  it('waits no longer once the person scrolls on', () => {
    boxes = { a: box(0), b: box(0) };
    const { rerender } = render(grid('all', 'a'));
    pass(20);
    // Something else scrolling, such as a list beside it, is not the person going on; its own box is, and says so to nothing above it.
    fireEvent.scroll(screen.getByAltText('a'), { bubbles: false });
    expect(card()).not.toBeNull();
    fireEvent.scroll(screen.getByTestId('scrolls'), { bubbles: false });
    expect(card()).toBeNull();
    rerender(grid('videos', 'b'));
    pass(20);
    expect(card()).not.toBeNull();
  });
});
