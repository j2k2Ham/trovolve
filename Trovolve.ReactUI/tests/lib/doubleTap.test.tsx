import { act, fireEvent, render, screen } from '@testing-library/react';
import React, { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { DOUBLE_TAP_MS, useDoubleTap, useTapTwice } from '../../lib/doubleTap';

/** Two files, each kept or not by a tap and opened by two. */
function Files({ onOpen }: { onOpen(id: string): void }) {
  const [kept, setKept] = useState('');
  const tap = useDoubleTap(kept, setKept);
  return <>{['a', 'b'].map(id => <button key={id} type="button" aria-pressed={kept.includes(id)} onClick={() => tap(() => setKept(k => k + id), () => onOpen(id))}>{id}</button>)}</>;
}

/** A video full screen, played by two taps. */
function Full({ onPlay }: { onPlay(): void }) {
  const { screen: box, taps } = useTapTwice(onPlay);
  return <div ref={box} {...taps} data-testid="full" />;
}

/** A video in a grid, opened full screen by a tap. */
function Video({ onPlay }: { onPlay(): void }) {
  const [open, setOpen] = useState(false);
  return <><button type="button" onClick={() => setOpen(true)}>video</button>{open && <Full onPlay={onPlay} />}</>;
}

const file = (name: string) => screen.getByRole('button', { name });
let now = 1000;
/** An event that says it happened `later` milliseconds after the one before. */
function sent(on: Element, type: 'pointerdown' | 'pointerup', later: number) {
  now += later;
  const e = new MouseEvent(type, { bubbles: true, clientX: 20, clientY: 20 });
  Object.defineProperty(e, 'timeStamp', { value: now });
  act(() => { on.dispatchEvent(e); });
}
/** A finger down and up on it, without the click a browser may or may not send for it. */
function finger(on: Element, after = 60) {
  sent(on, 'pointerdown', after);
  sent(on, 'pointerup', 50);
}

describe('two taps on a file', () => {
  it('open it when one click is sent for both, as an iPad does, changing nothing', () => {
    const onOpen = vi.fn();
    render(<Files onOpen={onOpen} />);
    finger(file('a'), 1000);
    finger(file('a'));
    fireEvent.click(file('a'));
    expect(onOpen.mock.calls).toEqual([['a']]);
    expect(file('a')).toHaveAttribute('aria-pressed', 'false');
  });

  it('leave alone what an earlier tap changed, when one click is sent for both', () => {
    const onOpen = vi.fn();
    render(<Files onOpen={onOpen} />);
    finger(file('b'), 1000);
    fireEvent.click(file('b'));
    finger(file('a'), 1000);
    finger(file('a'));
    fireEvent.click(file('a'));
    expect(onOpen.mock.calls).toEqual([['a']]);
    expect(file('a')).toHaveAttribute('aria-pressed', 'false');
    expect(file('b')).toHaveAttribute('aria-pressed', 'true');
  });

  it('put back what the first changed when a click is sent for each, the first late or not', () => {
    const onOpen = vi.fn();
    render(<Files onOpen={onOpen} />);
    finger(file('a'), 1000);
    fireEvent.click(file('a'));
    expect(file('a')).toHaveAttribute('aria-pressed', 'true');
    finger(file('a'));
    fireEvent.click(file('a'));
    expect(file('a')).toHaveAttribute('aria-pressed', 'false');

    finger(file('a'), 1000);
    sent(file('a'), 'pointerdown', 60);
    fireEvent.click(file('a'));
    sent(file('a'), 'pointerup', 50);
    fireEvent.click(file('a'));
    expect(file('a')).toHaveAttribute('aria-pressed', 'false');
    expect(onOpen).toHaveBeenCalledTimes(2);
  });

  it('are two single taps when they come too far apart', () => {
    const onOpen = vi.fn();
    render(<Files onOpen={onOpen} />);
    finger(file('a'), 1000);
    fireEvent.click(file('a'));
    finger(file('a'), DOUBLE_TAP_MS);
    fireEvent.click(file('a'));
    expect(onOpen).not.toHaveBeenCalled();
  });
});

describe('two taps on a video that the first opens', () => {
  it('play it once when one click is sent for both, a tap after playing nothing', () => {
    const onPlay = vi.fn();
    render(<Video onPlay={onPlay} />);
    finger(file('video'), 1000);
    finger(file('video'));
    fireEvent.click(file('video'));
    expect(onPlay).toHaveBeenCalledTimes(1);
    finger(screen.getByTestId('full'));
    expect(onPlay).toHaveBeenCalledTimes(1);
  });

  it('play it at the second tap when a click is sent for each', () => {
    const onPlay = vi.fn();
    render(<Video onPlay={onPlay} />);
    finger(file('video'), 1000);
    fireEvent.click(file('video'));
    expect(onPlay).not.toHaveBeenCalled();
    finger(screen.getByTestId('full'));
    expect(onPlay).toHaveBeenCalledTimes(1);
  });
});
