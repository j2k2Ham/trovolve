import { act, fireEvent, render } from '@testing-library/react';
import React from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { BAR_STAYS, FastScroll } from '../../../components/phone/FastScroll';
import { ScrollBars } from '../../../components/phone/ScrollBars';

beforeEach(() => { vi.useFakeTimers(); });
afterEach(() => { vi.useRealTimers(); });

interface Size { tall?: number; high?: number; wide?: number; across?: number; bar?: number }

/** A box `high` by `across` pixels, 100 down and 20 in, holding `tall` by `wide`, with the bar over it `bar` pixels long. */
function show({ tall = 3000, high = 600, wide = 300, across = 300, bar = 456 }: Size = {}, inside?: React.ReactNode, style?: React.CSSProperties) {
  const view = render(<><div data-testid="box" data-scrolls="" style={style}>{inside}</div><button type="button">Close</button><ScrollBars /></>);
  const box = view.getByTestId('box');
  Object.defineProperties(box, { scrollHeight: { value: tall }, clientHeight: { value: high }, scrollWidth: { value: wide }, clientWidth: { value: across } });
  box.getBoundingClientRect = () => ({ top: 100, left: 20, right: 20 + across, bottom: 100 + high }) as DOMRect;
  const track = view.container.querySelector<HTMLElement>('[data-scroll-bar]')!, handle = track.querySelector<HTMLElement>('[data-handle]')!;
  const strip = view.container.querySelector<HTMLElement>('[data-scroll-bar-across]')!;
  Object.defineProperty(track, 'clientHeight', { value: bar });
  track.getBoundingClientRect = () => ({ top: 100, height: bar }) as DOMRect;
  handle.getBoundingClientRect = () => ({ top: 100 }) as DOMRect;
  const scroll = (down: number, aside = 0) => act(() => { box.scrollTop = down; box.scrollLeft = aside; fireEvent.scroll(box); });
  return { ...view, box, track, handle, strip, scroll };
}
const pass = (ms: number) => act(() => { vi.advanceTimersByTime(ms); });

describe('the scroll bar of everything that scrolls', () => {
  it('shows at the right edge of what scrolls, clear of the room at its foot, its handle where it has got to, and goes a moment after', () => {
    const { track, handle, strip, scroll } = show({}, undefined, { paddingBottom: '120px' });
    expect(track).toHaveAttribute('data-scroll-bar', 'hidden');
    scroll(1200);
    expect(track).toHaveAttribute('data-scroll-bar', 'shown');
    expect(strip).toHaveAttribute('data-scroll-bar-across', 'hidden');
    expect(track.style.getPropertyValue('--at')).toBe('100px');
    expect(track.style.getPropertyValue('--side')).toBe(`${window.innerWidth - 320}px`);
    expect(track.style.getPropertyValue('--foot')).toBe(`${window.innerHeight - 700 + 120}px`);
    expect([handle.style.height, handle.style.transform]).toEqual(['56px', 'translateY(200px)']);
    pass(BAR_STAYS - 1);
    expect(track).toHaveAttribute('data-scroll-bar', 'shown');
    pass(1);
    expect(track).toHaveAttribute('data-scroll-bar', 'hidden');
  });

  it('has a handle half its length on something short, and room at the foot only where there is some', () => {
    const { track, handle, scroll } = show({ bar: 60 });
    scroll(2400);
    expect([handle.style.height, handle.style.transform]).toEqual(['30px', 'translateY(30px)']);
    expect(track.style.getPropertyValue('--foot')).toBe(`${window.innerHeight - 700}px`);
  });

  it('takes the screen with it when its handle is drawn, and stays while held', () => {
    const { track, handle, box, scroll } = show();
    scroll(0);
    fireEvent.pointerDown(handle, { clientY: 120, pointerId: 1 });
    fireEvent.pointerMove(handle, { clientY: 320 });
    expect(box.scrollTop).toBeCloseTo(1080);
    pass(10_000);
    expect(track).toHaveAttribute('data-scroll-bar', 'shown');
    fireEvent.pointerUp(handle);
    expect(track).toHaveAttribute('data-scroll-bar', 'hidden');
  });

  it('goes at once when something is tapped or the person goes back, which may take away what scrolled; not for a tap on itself', () => {
    const { track, handle, scroll, getByRole } = show();
    scroll(300);
    fireEvent.click(handle);
    expect(track).toHaveAttribute('data-scroll-bar', 'shown');
    fireEvent.click(getByRole('button', { name: 'Close' }));
    expect(track).toHaveAttribute('data-scroll-bar', 'hidden');
    scroll(600);
    act(() => { window.dispatchEvent(new PopStateEvent('popstate')); });
    expect(track).toHaveAttribute('data-scroll-bar', 'hidden');
  });

  it('is a thin bar under a strip that scrolls sideways, as long as the part of it seen and never too short to see', () => {
    const { track, strip, scroll, unmount } = show({ tall: 40, high: 40, wide: 600, across: 300 });
    scroll(0, 150);
    expect(track).toHaveAttribute('data-scroll-bar', 'hidden');
    expect(strip).toHaveAttribute('data-scroll-bar-across', 'shown');
    expect([strip.style.width, strip.style.left, strip.style.top]).toEqual(['150px', '95px', '137px']);
    unmount();
    const long = show({ tall: 40, high: 40, wide: 30_000, across: 300 });
    long.scroll(0, 0);
    expect(long.strip.style.width).toBe('32px');
  });

  it('stays away where there is nothing to scroll, and leaves Library its own bar', () => {
    const { track, strip, scroll, unmount } = show({ tall: 600 });
    scroll(0);
    act(() => { fireEvent.scroll(document); });
    expect([track.dataset.scrollBar, strip.dataset.scrollBarAcross]).toEqual(['hidden', 'hidden']);
    unmount();
    const library = show({}, <FastScroll onScrolling={vi.fn()} />);
    library.scroll(300);
    expect(library.track).toHaveAttribute('data-scroll-bar', 'hidden');
    expect(library.container.querySelector('[data-fast-scroll]')).toHaveAttribute('data-fast-scroll', 'shown');
  });
});
