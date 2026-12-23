import { act, fireEvent } from '@testing-library/react';
import React from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { BAR_STAYS, FastScroll, STILL_AFTER } from '../../../components/phone/FastScroll';
import { frame, inFrame } from './frame';

beforeEach(() => { vi.useFakeTimers(); });
afterEach(() => { vi.useRealTimers(); });

/** A screen 600 pixels tall holding 3,000, its months 1,000 apart, with the bar's track 456 tall under the header. */
function show({ tall = 3000, months = ['December 2023', 'November 2023', 'October 2023'] }: { tall?: number; months?: string[] } = {}) {
  const onScrolling = vi.fn();
  const view = inFrame(<div data-scrolls="" data-testid="box">{months.map(m => <section key={m} data-month={m} />)}<FastScroll onScrolling={onScrolling} /></div>, frame());
  const box = view.getByTestId('box');
  Object.defineProperties(box, { scrollHeight: { value: tall }, clientHeight: { value: 600 } });
  box.getBoundingClientRect = () => ({ top: 0 }) as DOMRect;
  box.querySelectorAll('section').forEach((s, i) => { s.getBoundingClientRect = () => ({ top: i * 1000 - box.scrollTop }) as DOMRect; });
  const track = box.querySelector<HTMLElement>('[data-fast-scroll]')!, handle = box.querySelector<HTMLElement>('[data-handle]')!;
  Object.defineProperty(track, 'clientHeight', { value: 456 });
  track.getBoundingClientRect = () => ({ top: 100, height: 456 }) as DOMRect;
  handle.getBoundingClientRect = () => ({ top: 100 }) as DOMRect;
  const scroll = (to: number) => act(() => { box.scrollTop = to; fireEvent.scroll(box); });
  return { ...view, onScrolling, box, track, handle, scroll };
}
const pass = (ms: number) => act(() => { vi.advanceTimersByTime(ms); });

describe('the scroll bar', () => {
  it('shows while the screen scrolls, its handle where the screen is, and goes a moment after; the screen is said to scroll, then to have stopped', () => {
    const { track, handle, scroll, onScrolling } = show();
    expect(track).toHaveAttribute('data-fast-scroll', 'hidden');
    scroll(1200);
    expect(track).toHaveAttribute('data-fast-scroll', 'shown');
    expect(handle.style.transform).toBe('translateY(200px)');
    expect(onScrolling).toHaveBeenLastCalledWith(true);
    pass(STILL_AFTER);
    expect(onScrolling).toHaveBeenLastCalledWith(false);
    expect(track).toHaveAttribute('data-fast-scroll', 'shown');
    pass(BAR_STAYS - STILL_AFTER);
    expect(track).toHaveAttribute('data-fast-scroll', 'hidden');
  });

  it('stays away on a screen with nothing to scroll', () => {
    const { track, scroll, onScrolling } = show({ tall: 600 });
    scroll(0);
    expect(track).toHaveAttribute('data-fast-scroll', 'hidden');
    expect(onScrolling).not.toHaveBeenCalled();
  });

  it('drawn up or down, goes anywhere at once, saying the month it has reached, and stays while it is held', () => {
    const { track, handle, box } = show();
    // Moved with no finger on it, nothing.
    fireEvent.pointerMove(handle, { clientY: 300 });
    expect(box.scrollTop).toBe(0);
    fireEvent.pointerDown(handle, { clientY: 120, pointerId: 1 });
    expect(handle).toHaveTextContent('December 2023');
    expect(track).toHaveAttribute('data-fast-scroll', 'shown');
    fireEvent.pointerMove(handle, { clientY: 320 });
    // Half the bar, at nine tenths of the finger's pace.
    expect(box.scrollTop).toBeCloseTo(1080);
    expect(handle).toHaveTextContent('November 2023');
    // At the bar's foot a tenth is left, made up as the finger goes on past it.
    fireEvent.pointerMove(handle, { clientY: 520 });
    expect(box.scrollTop).toBeCloseTo(2160);
    fireEvent.pointerMove(handle, { clientY: 550 });
    expect(box.scrollTop).toBeCloseTo(2280);
    fireEvent.pointerMove(handle, { clientY: 5000 });
    expect(box.scrollTop).toBe(2400);
    expect(handle).toHaveTextContent('October 2023');
    fireEvent.pointerMove(handle, { clientY: -5000 });
    expect(box.scrollTop).toBe(0);
    pass(10_000);
    expect(track).toHaveAttribute('data-fast-scroll', 'shown');
    fireEvent.pointerUp(handle);
    expect(handle).toHaveTextContent('');
    expect(track).toHaveAttribute('data-fast-scroll', 'hidden');
  });

  it('goes on from where the handle was pressed, and up past the bar\'s head to the first photo', () => {
    const { handle, box } = show();
    handle.getBoundingClientRect = () => ({ top: 300 }) as DOMRect;
    fireEvent.pointerDown(handle, { clientY: 320, pointerId: 1 });
    fireEvent.pointerMove(handle, { clientY: 320 });
    expect(box.scrollTop).toBeCloseTo(1200);
    fireEvent.pointerMove(handle, { clientY: 120 });
    expect(box.scrollTop).toBeCloseTo(120);
    fireEvent.pointerMove(handle, { clientY: 60 });
    expect(box.scrollTop).toBeCloseTo(0);
  });

  it('says no month where there is none', () => {
    const { handle } = show({ months: [] });
    fireEvent.pointerDown(handle, { clientY: 120, pointerId: 1 });
    expect(handle).toHaveTextContent('');
  });

  it('says the screen has stopped once it goes', () => {
    const { scroll, onScrolling, unmount } = show();
    scroll(300);
    unmount();
    expect(onScrolling).toHaveBeenLastCalledWith(false);
  });
});
