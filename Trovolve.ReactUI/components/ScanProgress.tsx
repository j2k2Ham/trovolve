import React, { useState } from 'react';
import { leaf, timeLeft } from '../lib/format';
import type { ScanProgressSnapshotDto } from '../types';

interface Props {
  /** What it is the progress of, for a screen reader. */
  readonly name: string;
  /** What is counted: "files", "photos". */
  readonly of: string;
  readonly progress?: ScanProgressSnapshotDto;
  /** The two folders scanned, each with its own count; a blank one is left out, and with none given only the whole is counted. */
  readonly folders?: readonly [string, string];
  /** Lines logged so far, oldest first. */
  readonly log: string[];
}

const TILES = 120;

/** How far a scan has got: out of a hundred, in files and in tiles that fill, with how long is left and its latest log lines. */
export function ScanProgress({ name, of, progress, folders = ['', ''], log }: Props) {
  const [fullLog, setFullLog] = useState(false);
  // Until the files have been counted there is nothing to be a percentage of.
  const total = progress ? progress.primaryTotal + progress.secondaryTotal : 0;
  const done = progress ? progress.primaryProcessed + progress.secondaryProcessed : 0;
  const percent = progress && total > 0 ? progress.overallPercent : 0;
  const filled = Math.round((percent / 100) * TILES);
  const lines = log.slice(-200);
  return (
    <div className="flex w-[min(1240px,100%)] flex-col gap-4" aria-label={name}>
      <div className="flex flex-wrap items-baseline gap-x-5 gap-y-1">
        <span className="text-[32px] font-semibold tabular-nums leading-none sm:text-[40px]">{Math.round(percent)}%</span>
        <span className="text-[14px] text-t2">{done.toLocaleString()} of {total.toLocaleString()} {of}</span>
        {progress && [[folders[0], progress.primaryProcessed, progress.primaryTotal] as const, [folders[1], progress.secondaryProcessed, progress.secondaryTotal] as const]
          .filter(([folder]) => folder.trim())
          .map(([folder, n, all]) => (
            <span key={folder} className="text-[13px] text-t3">{leaf(folder)} <span className="font-mono text-t2">{n.toLocaleString()} / {all.toLocaleString()}</span></span>
          ))}
        <span className="ml-auto text-[13px] text-t3">{timeLeft(progress?.secondsLeft)}</span>
      </div>
      <div role="progressbar" aria-label="How much is done" aria-valuemin={0} aria-valuemax={100} aria-valuenow={Math.round(percent)} className="grid grid-cols-[repeat(30,1fr)] gap-1 sm:gap-1.5">
        {Array.from({ length: TILES }, (_, i) => (
          <span key={i} className={`aspect-square rounded ${i < filled ? 'bg-brand' : 'bg-s3 opacity-60'}`} style={i < filled ? { opacity: 0.45 + ((i * 7) % 10) / 18 } : undefined} />
        ))}
      </div>
      <div className="flex items-start gap-4">
        <ul className="min-w-0 flex-1 font-mono text-[12.5px] text-t2" aria-label="Latest log lines">
          {lines.slice(-3).map((l, i) => <li key={i} className="truncate">{l}</li>)}
        </ul>
        <button type="button" onClick={() => setFullLog(v => !v)} className="shrink-0 text-[13px] text-t2 underline">{fullLog ? 'Hide full log' : 'Show full log'}</button>
      </div>
      {fullLog && (
        <ul aria-label="Full log" className="max-h-60 overflow-y-auto rounded-xl bg-stage p-3.5 font-mono text-[12.5px] text-t2">
          {lines.map((l, i) => <li key={i} className="[overflow-wrap:anywhere]">{l}</li>)}
        </ul>
      )}
    </div>
  );
}
