import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import React from 'react';
import { describe, expect, it, vi } from 'vitest';
import { PhoneWindows, WindowShell } from '../../components/WindowShell';
import type { Platform } from '../../lib/phone';

/** Draws a window, as a phone's menu opens it or as a computer does. */
const show = (phone?: Platform) => {
  const onClose = vi.fn();
  render(
    <PhoneWindows.Provider value={phone}>
      <WindowShell label="About Trovolve" header={<h2>About Trovolve</h2>} columns="" onClose={onClose}><p>the terms</p></WindowShell>
    </PhoneWindows.Provider>,
  );
  return onClose;
};

/** The window's header, which holds its title. */
const header = () => screen.getByRole('heading', { name: 'About Trovolve' }).parentElement!.parentElement!;

/** Scrolls the window to the place given. */
const scrollTo = (top: number) => {
  const box = header().closest<HTMLElement>('[data-scrolls]')!;
  box.scrollTop = top;
  act(() => { box.dispatchEvent(new Event('scroll')); });
};

describe('a window', () => {
  for (const platform of ['ios', 'android'] as const) {
    it(`opened from the menu on ${platform}, has the phone's Back below the status bar, sliding away as it scrolls down and back as it scrolls up`, async () => {
      const onClose = show(platform);
      expect(screen.queryByRole('button', { name: 'Close' })).not.toBeInTheDocument();
      expect(screen.queryByText('Esc')).not.toBeInTheDocument();
      expect(header()).toHaveClass('pt-[calc(var(--safe-t,0px)+10px)]', 'sticky');
      scrollTo(120);
      expect(header()).toHaveClass('-translate-y-full');
      expect(header()).toHaveAttribute('inert');
      scrollTo(60);
      expect(header()).not.toHaveClass('-translate-y-full');
      expect(header()).not.toHaveAttribute('inert');
      scrollTo(200);
      scrollTo(0);
      expect(header()).not.toHaveClass('-translate-y-full');
      await userEvent.click(screen.getByRole('button', { name: 'Back' }));
      expect(onClose).toHaveBeenCalledOnce();
    });
  }

  it('on a computer has neither a close button nor Esc, and keeps its header at the top however far it scrolls', () => {
    show();
    expect(screen.queryByRole('button', { name: 'Close' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Back' })).not.toBeInTheDocument();
    expect(screen.queryByText('Esc')).not.toBeInTheDocument();
    scrollTo(120);
    expect(header()).toHaveClass('sticky');
    expect(header()).not.toHaveClass('-translate-y-full');
  });
});
