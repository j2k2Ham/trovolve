import { act, screen, within } from '@testing-library/react';
import React from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PART, PhotoMonths } from '../../../components/phone/PhotoMonths';
import { organizeFile } from '../../fixtures';
import { frame, inFrame } from './frame';

const many = (n: number, month: string) => Array.from({ length: n }, (_, i) => organizeFile({ id: `${month}-${i}`, name: `IMG_${month}_${i}.JPG`, date: `${month}-01T00:00:00` }));
const drawn = () => screen.getAllByRole('button').length;

describe('a library by month', () => {
  afterEach(() => { vi.unstubAllGlobals(); });

  it('draws only the parts near what is seen, the rest keeping the room they take', () => {
    const seen: ((entries: { isIntersecting: boolean }[]) => void)[] = [];
    const disconnect = vi.fn();
    vi.stubGlobal('IntersectionObserver', class { constructor(f: (typeof seen)[number]) { seen.push(f); } observe() {} disconnect = disconnect; });
    const { container, unmount } = inFrame(<PhotoMonths files={[...many(PART * 2 + 4, '2023-12'), ...many(1, '2023-11')]} onTap={vi.fn()} />);
    expect(drawn()).toBe(PART * 2);
    expect(screen.getAllByRole('region').map(r => r.getAttribute('aria-label'))).toEqual(['December 2023', 'November 2023']);
    expect(within(screen.getByRole('region', { name: 'December 2023' })).getByText('244 items')).toBeInTheDocument();
    // Four tiles, three across: two rows.
    const rooms = [...container.querySelectorAll<HTMLElement>('.bg-fill[aria-hidden]')];
    expect(rooms).toHaveLength(2);
    // The last part comes into view, and the first goes out of it.
    act(() => seen[2]([{ isIntersecting: false }, { isIntersecting: true }]));
    expect(drawn()).toBe(PART * 2 + 4);
    act(() => seen[0]([{ isIntersecting: false }]));
    expect(drawn()).toBe(PART + 4);
    unmount();
    expect(disconnect).toHaveBeenCalledTimes(4);
  });

  it('marks what is chosen and what is on the computer, says how long a video plays, and on a tablet rounds each month', () => {
    const files = [organizeFile({ id: 'v', name: 'CLIP.MOV', isVideo: true, durationSeconds: 42 }), organizeFile({ id: 'p', name: 'IMG.JPG' })];
    const onTap = vi.fn();
    const { container } = inFrame(<PhotoMonths files={files} selecting selected={new Set(['p'])} backedUp={new Set(['v'])} onTap={onTap} />, frame('ios', { tablet: true }));
    const video = screen.getByRole('button', { name: 'CLIP.MOV' });
    expect(video).toHaveTextContent('0:42');
    expect(within(video).getByRole('img', { name: 'On the computer' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'IMG.JPG' })).toHaveAttribute('aria-pressed', 'true');
    expect(container.querySelector('.rounded-\\[14px\\]')).toHaveClass('mx-4');
    video.click();
    expect(onTap).toHaveBeenCalledWith('v');
  });
});
