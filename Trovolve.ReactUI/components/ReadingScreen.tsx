import React, { useState } from 'react';
import { stopScan } from '../lib/apiClient';
import type { ScanProgressSnapshotDto } from '../types';
import { ScanProgress } from './ScanProgress';
import type { ToastKind } from './Toaster';

interface Props {
  /** The reading under way, by which it is stopped. */
  readonly instanceId: string;
  readonly progress?: ScanProgressSnapshotDto;
  /** Lines logged so far, oldest first. */
  readonly log: string[];
  notify(message: string, kind: ToastKind): void;
}

/** In place of Clean up's results while the iPhone photos that waited are read, as the groups change meanwhile: how far it has got, and Stop. */
export function ReadingScreen({ instanceId, progress, log, notify }: Props) {
  // Until the photos being read are done, which is when the results come back.
  const [stopping, setStopping] = useState(false);
  async function stop() {
    setStopping(true);
    try {
      await stopScan(instanceId);
    } catch (e) {
      setStopping(false);
      notify((e as Error).message, 'error');
    }
  }
  return (
    <div className="flex flex-1 flex-col items-center gap-8 overflow-y-auto px-4 pb-12 pt-[clamp(24px,6vh,96px)] sm:gap-10 sm:px-6">
      <div className="flex flex-col items-center gap-4 text-center">
        <h2 className="text-[clamp(30px,4.2vw,60px)] font-semibold leading-[1.05] tracking-[-0.03em]">Reading your iPhone photos</h2>
        <p className="max-w-[680px] text-[16px] text-t2 sm:text-[18px]">Only the photos that were waiting are read. Your results come back once it is done.</p>
      </div>
      <ScanProgress name="Reading progress" of="photos" progress={progress} log={log} />
      <button type="button" disabled={stopping} onClick={() => void stop()} className="pill-outline h-11 px-5 text-[15px]">{stopping ? 'Stopping…' : 'Stop'}</button>
    </div>
  );
}
