import type { PhotoDto, ScanProgressSnapshotDto, WaitingNeeds, WaitingPicturesDto, WaitingReason } from '../types';

/** Where the Microsoft Store sells HEVC Video Extensions, opened by Windows in its own Store app. */
export const HEVC_IN_STORE = 'ms-windows-store://pdp/?ProductId=9NMZLZ57R3T7';

type NeverRead = Exclude<WaitingReason, 'hevc'>;

// What each kind a phone never reads is called, where one stands for its picture and where they are counted, and in a word.
const KINDS: Record<NeverRead, { readonly one: string; readonly count: readonly [string, string]; readonly short: string }> = {
  camera: { one: 'HEIF photo', count: ['photo from a camera', 'photos from a camera'], short: 'HEIF' },
  hdr: { one: 'HDR photo', count: ['HDR photo', 'HDR photos'], short: 'HDR' },
  tiff: { one: 'TIFF picture', count: ['TIFF picture', 'TIFF pictures'], short: 'TIFF' },
};

/**
 * What stands where a picture would that this device cannot show, in full, and in one word of it for the smallest tiles.
 * `device` is what the person is holding, as the screens name it (`useDevice`).
 */
export const whyNotShown = (reason: WaitingReason, device: string) => (reason === 'hevc'
  ? { full: 'Waiting for HEVC Video Extensions', short: 'HEVC' }
  : { full: `This ${KINDS[reason].one} can't be read on this ${device}`, short: KINDS[reason].short });

/** What a button showing a picture is called: with why there is no picture, while the picture waits, as the button then shows those words (WCAG 2.5.3). */
export const namedWith = (label: string, photo: Pick<PhotoDto, 'waiting'>, device: string) => (photo.waiting ? `${label}. ${whyNotShown(photo.waiting, device).full}` : label);

/** What Clean up says of the pictures that wait, and what the person can do about it there. */
export interface WaitingLine {
  readonly says: string;
  /** The extension can be got from the Store. */
  readonly store: boolean;
  /** What the button that reads them is called; absent while Windows or Trovolve has to be opened again first. */
  readonly read?: string;
}

const iPhonePhotos = (count: number) => `${count.toLocaleString()} iPhone photo${count === 1 ? '' : 's'}`;

/**
 * "212 iPhone photos are waiting for HEVC Video Extensions.", and what to do; once they can be read, that they can. Of those a
 * phone never reads, "3 HDR photos can't be read on this phone. Exact copies of them are still found.", with nothing to do.
 */
export function waitingLine({ reason, count, needs }: WaitingPicturesDto, device: string): WaitingLine {
  const [are, them] = count === 1 ? ['is', 'it'] : ['are', 'them'];
  if (reason !== 'hevc') return { says: `${count.toLocaleString()} ${KINDS[reason].count[count === 1 ? 0 : 1]} can't be read on this ${device}. Exact copies of ${them} are still found.`, store: false };
  const read = `Read ${them} now`;
  const waiting = `${iPhonePhotos(count)} ${are} waiting for HEVC Video Extensions`;
  switch (needs) {
    case null: return { says: `${iPhonePhotos(count)} can be read now.`, store: false, read };
    case 'hevcVideoExtensions': return { says: `${waiting}.`, store: true, read };
    case 'mediaFeaturePack': return { says: `${waiting}. This edition of Windows needs its Media Feature Pack first: add it in Windows Settings, under Optional features, then restart.`, store: false };
    case 'trovolveOpenedAgain': return { says: `${waiting}, which are installed now. Close Trovolve and open it again to read ${them}.`, store: false };
  }
}

const NOT_YET: Record<WaitingNeeds, string> = {
  hevcVideoExtensions: 'HEVC Video Extensions are not installed yet, so nothing was read. Get them from the Microsoft Store, then try again.',
  mediaFeaturePack: 'This edition of Windows still needs its Media Feature Pack, so nothing was read. Add it in Windows Settings, under Optional features, then restart.',
  trovolveOpenedAgain: 'HEVC Video Extensions are installed, but Windows gives them to Trovolve only once it is opened again. Close Trovolve and open it again.',
};

/** Why the pictures that wait could not be read when that was asked for. */
export const notYetSaid = (needs: WaitingNeeds) => NOT_YET[needs];

type Reading = Pick<ScanProgressSnapshotDto, 'primaryTotal' | 'primaryProcessed' | 'secondaryTotal' | 'secondaryProcessed' | 'picturesRead'>;

/** Whether the reading of the pictures that wait ended before it had come to them all. */
export const stoppedEarly = (progress: Reading) => progress.primaryProcessed + progress.secondaryProcessed < progress.primaryTotal + progress.secondaryTotal;

/**
 * "212 iPhone photos read.", once that has ended: with how many could not be or, when it was stopped, how many still wait.
 * Those are counted by the service, not from how far it had got: a photo passed over still waits, and one that turned out damaged does not.
 */
export function readSaid(progress: Reading, stillWaiting?: number): string {
  const { picturesRead } = progress;
  const total = progress.primaryTotal + progress.secondaryTotal;
  if (stoppedEarly(progress)) return `Stopped. ${iPhonePhotos(picturesRead)} read${stillWaiting === undefined ? '' : `, ${stillWaiting.toLocaleString()} still waiting`}.`;
  // None waited any more, or it stopped before they were counted.
  if (total === 0) return 'No iPhone photos were read.';
  const unread = total - picturesRead;
  return `${iPhonePhotos(picturesRead)} read.${unread > 0 ? ` ${unread.toLocaleString()} could not be, or ${unread === 1 ? 'has' : 'have'} moved since the last scan. Scan again to find any that moved.` : ''}`;
}
