import { render, screen } from '@testing-library/react';
import React from 'react';
import { describe, expect, it } from 'vitest';
import { PhotoStill, PhotoThumb, PhotoView } from '../../components/PhotoThumb';
import { Thumb } from '../../components/organize/shared';
import { WaitingStill } from '../../components/WaitingStill';
import { organizeFile, photo } from '../fixtures';

describe('a picture Windows cannot show yet', () => {
  const waits = photo({ fileName: 'IMG_1.HEIC', waiting: 'hevc' });

  it('names the extension in place of its preview, and asks for no picture', () => {
    for (const tile of [<PhotoThumb key="p" photo={waits} className="h-14 w-14" />, <Thumb key="t" file={organizeFile({ waiting: 'hevc' })} className="h-14 w-14" />]) {
      const { container, unmount } = render(tile);
      expect(container.querySelector('img')).toBeNull();
      expect(container.firstElementChild).toHaveTextContent('Waiting for HEVC Video Extensions');
      expect(container.firstElementChild).toHaveClass('h-14');
      // What it is on names the file.
      expect(container.firstElementChild).toHaveAttribute('aria-hidden', 'true');
      expect(container.firstElementChild).toHaveAttribute('title', 'Waiting for HEVC Video Extensions');
      unmount();
    }
  });

  it('says which file it is where the picture itself would', () => {
    for (const still of [<PhotoStill key="s" photo={waits} />, <PhotoView key="v" photo={waits} onOpenInViewer={() => {}} />]) {
      const { container, unmount } = render(still);
      expect(screen.getByRole('img', { name: 'IMG_1.HEIC. Waiting for HEVC Video Extensions' })).toBeVisible();
      expect(container.querySelector('img')).toBeNull();
      unmount();
    }
  });

  it('takes up no room of its own unless told', () => {
    expect(render(<WaitingStill />).container.firstElementChild).toHaveTextContent('HEVC');
  });
});
