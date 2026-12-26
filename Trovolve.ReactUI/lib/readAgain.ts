import { useEffect } from 'react';
import type { ScanStatusDto } from '../types';
import type { ToastKind } from '../components/Toaster';
import { keep, readStored } from './stored';

/** Where the browser keeps for which way of reading pictures the person was told the next scan reads them again. */
export const READ_AGAIN_KEY = 'trovolve-read-again-said';

/**
 * "1,240 pictures still to be read again. Scan again to finish.": what the next scan has to read again, as after an
 * update that reads pictures anew, or a scan stopped part way since; undefined when nothing is out of date.
 */
export function readAgainLine(status?: ScanStatusDto): string | undefined {
  if (!status) return undefined;
  const kinds = [[status.picturesToReadAgain, 'picture'], [status.videosToReadAgain, 'video']] as const;
  const left = kinds.filter(([n]) => n > 0).map(([n, kind]) => `${n.toLocaleString()} ${kind}${n === 1 ? '' : 's'}`);
  return left.length > 0 ? `${left.join(' and ')} still to be read again. Scan again to finish.` : undefined;
}

/**
 * Says once, as an updated Trovolve first opens on what an earlier one read, that the next scan reads every picture
 * again: once for each way of reading pictures, so that a later update says it too, whether or not all was read by then.
 * @param ready Whether a message would be seen, and what the service holds is known.
 */
export function useReadAgainSaid(ready: boolean, status: ScanStatusDto | undefined, notify: (message: string, kind: ToastKind) => void) {
  const outOfDate = readAgainLine(status) !== undefined, readsAs = status?.readsAs;
  useEffect(() => {
    if (!ready || !outOfDate || readsAs === undefined || readStored(READ_AGAIN_KEY) === readsAs) return;
    keep(READ_AGAIN_KEY, readsAs);
    notify('The next scan reads every picture again, so it takes longer. Your results stay until then.', 'info');
  }, [ready, outOfDate, readsAs, notify]);
}
