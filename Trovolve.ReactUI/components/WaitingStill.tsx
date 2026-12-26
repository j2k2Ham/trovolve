import React from 'react';
import { WAITING_FOR } from '../lib/waiting';

interface Props {
  /** The file's name, where the picture itself would say it; left out on a tile, which names its file already. */
  readonly name?: string;
  /** Its place and size, as classes. */
  readonly className?: string;
}

/**
 * Stands where a picture would that Windows cannot show yet, naming what it lacks: in full where there is room for it, and
 * as "HEVC" on the smallest tiles, with the rest on pointing at it.
 */
export function WaitingStill({ name, className = '' }: Props) {
  const said = name === undefined ? { 'aria-hidden': true } : { role: 'img', 'aria-label': `${name}. ${WAITING_FOR}` };
  return (
    <span {...said} title={WAITING_FOR} className={`waiting-still grid place-items-center overflow-hidden bg-s3 text-center text-t2 ${className}`}>
      <span className="in-full px-2 text-[12px] leading-snug">{WAITING_FOR}</span>
      <span className="in-short font-mono text-[9px] font-medium">HEVC</span>
    </span>
  );
}
