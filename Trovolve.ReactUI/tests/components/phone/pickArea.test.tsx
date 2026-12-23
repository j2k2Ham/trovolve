import { act, fireEvent, screen } from '@testing-library/react';
import React from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PhotoGrid } from '../../../components/phone/PhotoGrid';
import { PickArea } from '../../../components/phone/PickArea';
import { frame, inFrame } from './frame';

// Six tiles, three across, each 100 pixels: the test browser lays nothing out, so where a finger is says which it is on.
const ids = ['a', 'b', 'c', 'd', 'e', 'f'];
const at = (id: string) => { const i = ids.indexOf(id); return { clientX: (i % 3) * 100 + 50, clientY: Math.floor(i / 3) * 100 + 200 }; };
const tile = (id: string) => screen.getByRole('button', { name: id });

beforeEach(() => {
  vi.useFakeTimers();
  document.elementFromPoint = (x: number, y: number) => {
    const across = Math.floor(x / 100), down = Math.floor((y - 150) / 100);
    const id = across < 3 && down >= 0 ? ids[down * 3 + across] : undefined;
    return id ? tile(id).firstElementChild : null;
  };
});
afterEach(() => {
  vi.useRealTimers();
  delete (document as Partial<Document>).elementFromPoint;
});

function show({ choosing = true, start = [], hold = true, scrolls = true }: { choosing?: boolean; start?: string[]; hold?: boolean; scrolls?: boolean } = {}) {
  const onHold = vi.fn(), tapped = vi.fn();
  function Holder() {
    const [picked, setPicked] = React.useState<ReadonlySet<string>>(new Set(start));
    return (
      <div data-testid="box" {...(scrolls ? { 'data-scrolls': '' } : {})}>
        <p>words</p>
        <PickArea ids={ids} choosing={choosing} picked={picked} onPicked={setPicked} onHold={hold ? onHold : undefined}>
          <span>between</span>
          <PhotoGrid items={ids.map(id => ({ id, name: id, isVideo: false, thumbnail: `/t/${id}` }))} selecting={choosing} selected={picked} onTap={tapped} />
        </PickArea>
      </div>
    );
  }
  const view = inFrame(<Holder />, frame());
  const box = screen.getByTestId('box');
  box.getBoundingClientRect = () => ({ top: 0, bottom: 800 }) as DOMRect;
  return { ...view, onHold, tapped, box };
}
const picked = () => ids.filter(id => tile(id).getAttribute('aria-pressed') === 'true').join('');
const finger = { pointerId: 1, pointerType: 'touch', button: 0 };
const down = (id: string, more = {}) => fireEvent.pointerDown(tile(id), { ...finger, ...at(id), ...more });
const move = (id: string, more = {}) => fireEvent.pointerMove(window, { ...finger, ...at(id), ...more });
const up = () => fireEvent.pointerUp(window, finger);
const pass = (ms: number) => act(() => { vi.advanceTimersByTime(ms); });

describe('choosing by drawing a finger across tiles', () => {
  it('chooses along a row, and into another row up to the finger, going back giving them back; the click after is no tap', () => {
    const { tapped } = show();
    down('a');
    move('b');
    expect(picked()).toBe('ab');
    move('c');
    expect(picked()).toBe('abc');
    move('e');
    expect(picked()).toBe('abcde');
    move('b');
    expect(picked()).toBe('ab');
    // Between tiles, or off them, it stays as it was.
    move('b', { clientX: 900 });
    expect(picked()).toBe('ab');
    up();
    fireEvent.click(tile('b'));
    expect(tapped).not.toHaveBeenCalled();
    // The next tap is one.
    down('f');
    up();
    fireEvent.click(tile('f'));
    expect(tapped).toHaveBeenCalledExactlyOnceWith('f');
  });

  it('lets go of them when it starts on one that is chosen, from right to left as well', () => {
    show({ start: ['a', 'b', 'c', 'f'] });
    down('c');
    move('a');
    expect(picked()).toBe('f');
  });

  it('leaves a finger moving up or down to scroll the page, but not a mouse; and a small movement chooses nothing yet', () => {
    show();
    down('a');
    move('d');
    move('e');
    expect(picked()).toBe('');
    up();
    down('b');
    fireEvent.pointerMove(window, { ...finger, clientX: 155, clientY: 203 });
    expect(picked()).toBe('');
    // Another finger's movement is not this one's.
    move('c', { pointerId: 2 });
    expect(picked()).toBe('');
    up();
    down('a', { pointerType: 'mouse' });
    move('d', { pointerType: 'mouse' });
    expect(picked()).toBe('abcd');
  });

  it('chooses nothing by a drag while not choosing, by another button, or from between the tiles', () => {
    const { unmount } = show({ choosing: false });
    down('a');
    move('c');
    expect(tile('c')).not.toHaveAttribute('aria-pressed');
    up();
    unmount();
    show();
    down('a', { button: 2 });
    move('c');
    fireEvent.pointerDown(screen.getByText('between'), { ...finger, clientX: 0, clientY: 200 });
    move('c');
    up();
    expect(picked()).toBe('');
  });

  it('scrolls while the finger is near the top or the foot, choosing on, faster the nearer; stops once let go', () => {
    const { box } = show();
    down('a');
    move('b');
    pass(100);
    expect(box.scrollTop).toBe(0);
    fireEvent.pointerMove(window, { ...finger, clientX: 150, clientY: 755 });
    pass(16);
    expect(box.scrollTop).toBe(8);
    fireEvent.pointerMove(window, { ...finger, clientX: 150, clientY: 2000 });
    pass(16);
    expect(box.scrollTop).toBe(24);
    fireEvent.pointerMove(window, { ...finger, clientX: 150, clientY: -500 });
    pass(16);
    expect(box.scrollTop).toBe(8);
    up();
    pass(160);
    expect(box.scrollTop).toBe(8);
  });

  it('on a screen that does not scroll, only chooses', () => {
    const { box } = show({ scrolls: false });
    down('a');
    move('b');
    fireEvent.pointerMove(window, { ...finger, clientX: 250, clientY: 790 });
    pass(100);
    move('c');
    expect(picked()).toBe('abc');
    expect(box.scrollTop).toBe(0);
  });

  it('keeps the page from scrolling once a drag has begun, and not before', () => {
    show();
    down('a');
    expect(fireEvent.touchMove(tile('a'))).toBe(true);
    move('b');
    expect(fireEvent.touchMove(tile('a'))).toBe(false);
    // One the browser says it will not stop is left alone.
    expect(fireEvent(tile('a'), new Event('touchmove', { bubbles: true, cancelable: false }))).toBe(true);
  });
});

describe('a finger that stays on a file', () => {
  it('opens what can be done with it after 2 seconds, not before; the click after is no tap', () => {
    const { onHold, tapped } = show();
    down('b');
    pass(1999);
    expect(onHold).not.toHaveBeenCalled();
    pass(1);
    expect(onHold).toHaveBeenCalledExactlyOnceWith('b');
    // Moved after, it chooses nothing.
    move('c');
    up();
    fireEvent.click(tile('b'));
    expect([picked(), tapped.mock.calls.length]).toEqual(['', 0]);
  });

  it('does not once the finger has moved or lifted, nor where nothing is done with one; the browser\'s own menu never opens', () => {
    const { onHold, unmount } = show();
    down('a');
    move('b');
    pass(5000);
    up();
    down('a');
    up();
    pass(5000);
    expect(onHold).not.toHaveBeenCalled();
    expect(fireEvent.contextMenu(tile('a'))).toBe(false);
    unmount();
    show({ hold: false });
    down('a');
    expect(() => pass(2000)).not.toThrow();
  });
});
