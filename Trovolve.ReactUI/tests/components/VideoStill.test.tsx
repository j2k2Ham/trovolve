import { fireEvent, render } from '@testing-library/react';
import React from 'react';
import { describe, expect, it } from 'vitest';
import { VideoStill } from '../../components/VideoStill';

describe('a video shown by a still from it', () => {
  it('shows the still, filling its place, under a play mark', () => {
    const { container } = render(<VideoStill src="/t/v1" className="h-10" />);
    expect(container.querySelector('img')).toHaveAttribute('src', '/t/v1');
    expect(container.querySelector('img')).toHaveClass('object-cover');
    expect(container.querySelector('.bg-black\\/45')).toBeInTheDocument();
    expect(container.firstElementChild).toHaveClass('h-10');
    expect(container.firstElementChild).toHaveAttribute('aria-hidden');
  });

  it('shows the whole still, or no mark, when asked', () => {
    const { container } = render(<VideoStill src="/t/v1" fit="contain" play={0} />);
    expect(container.querySelector('img')).toHaveClass('object-contain');
    expect(container.querySelector('.bg-black\\/45')).toBeNull();
  });

  it('leaves the mark alone where no still can be had, and tries again for another video', () => {
    const { container, rerender } = render(<VideoStill src="/t/v1" />);
    fireEvent.error(container.querySelector('img')!);
    expect(container.querySelector('img')).toBeNull();
    expect(container.querySelector('.bg-black\\/45')).toBeInTheDocument();
    rerender(<VideoStill src="/t/v2" />);
    expect(container.querySelector('img')).toHaveAttribute('src', '/t/v2');
  });
});
