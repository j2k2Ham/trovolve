import type { PhotoDto, WaitingPicturesDto } from '../types';

/** Where the Microsoft Store sells HEVC Video Extensions, opened by Windows in its own Store app. */
export const HEVC_IN_STORE = 'ms-windows-store://pdp/?ProductId=9NMZLZ57R3T7';

/** What stands where a picture would that Windows cannot show yet. */
export const WAITING_FOR = 'Waiting for HEVC Video Extensions';

/** What a button showing a picture is called: with why there is no picture, while the picture waits, as the button then shows those words (WCAG 2.5.3). */
export const namedWith = (label: string, photo: Pick<PhotoDto, 'waiting'>) => (photo.waiting ? `${label}. ${WAITING_FOR}` : label);

/** What Clean up says of the pictures that wait, and what the person can do about it there. */
export interface WaitingLine {
  readonly says: string;
  /** Get the extension from the Store, scan again now that it is there, or nothing here, as Windows needs something else first. */
  readonly offers?: 'store' | 'scan';
}

/** "212 iPhone photos are waiting for HEVC Video Extensions.", and what to do; once they can be read, that the next scan reads them. */
export function waitingLine({ count, needs }: WaitingPicturesDto): WaitingLine {
  const photos = `${count.toLocaleString()} iPhone photo${count === 1 ? '' : 's'}`;
  if (needs === null) return { says: `${photos} can be read now. Scan again to read ${count === 1 ? 'it' : 'them'}.`, offers: 'scan' };
  const waiting = `${photos} ${count === 1 ? 'is' : 'are'} waiting for HEVC Video Extensions.`;
  return needs === 'mediaFeaturePack'
    ? { says: `${waiting} This edition of Windows needs its Media Feature Pack first: add it in Windows Settings, under Optional features, then restart.` }
    : { says: waiting, offers: 'store' };
}
