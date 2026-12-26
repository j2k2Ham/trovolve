import { renderHook } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { READ_AGAIN_KEY, readAgainLine, useReadAgainSaid } from '../../lib/readAgain';

const status = (picturesToReadAgain: number, videosToReadAgain = 0, readsAs = '4 Windows') => ({ instanceId: '', totalPhotos: 6941, picturesToReadAgain, videosToReadAgain, readsAs, waiting: [], onlyWaiting: false });

describe('readAgainLine', () => {
  it.each([
    [status(1240), '1,240 pictures still to be read again. Scan again to finish.'],
    [status(1, 1), '1 picture and 1 video still to be read again. Scan again to finish.'],
    [status(0, 3), '3 videos still to be read again. Scan again to finish.'],
    [status(0), undefined],
    [undefined, undefined],
  ])('says what is out of date, each kind by its name (%#)', (now, line) => {
    expect(readAgainLine(now)).toBe(line);
  });
});

describe('useReadAgainSaid', () => {
  afterEach(() => { vi.unstubAllGlobals(); localStorage.clear(); });
  const open = (ready: boolean, now?: ReturnType<typeof status>) => {
    const notify = vi.fn();
    const view = renderHook(props => useReadAgainSaid(props.ready, props.now, notify), { initialProps: { ready, now } });
    return { notify, next: (r: boolean, n?: ReturnType<typeof status>) => view.rerender({ ready: r, now: n }) };
  };

  it('is said once, when it can be seen, and not at the next opening', () => {
    const first = open(false, status(1240));
    expect(first.notify).not.toHaveBeenCalled();
    first.next(true, status(1240));
    first.next(true, status(600));
    expect(first.notify.mock.calls).toEqual([['The next scan reads every picture again, so it takes longer. Your results stay until then.', 'info']]);
    expect(open(true, status(600)).notify).not.toHaveBeenCalled();
  });

  it('is said again by a later update, though some pictures were never read after the last', () => {
    localStorage.setItem(READ_AGAIN_KEY, '4 Windows');
    expect(open(true, status(1)).notify).not.toHaveBeenCalled();
    expect(open(true, status(6941, 0, '5 Windows')).notify).toHaveBeenCalledOnce();
  });

  it('is not said when nothing is out of date, or the service has not answered', () => {
    expect(open(true, status(0)).notify).not.toHaveBeenCalled();
    expect(open(true).notify).not.toHaveBeenCalled();
  });

  it('is still said where the browser keeps nothing', () => {
    vi.stubGlobal('localStorage', { getItem() { throw new Error('refused'); }, setItem() { throw new Error('refused'); }, clear() {} });
    expect(open(true, status(5)).notify).toHaveBeenCalledOnce();
  });
});
