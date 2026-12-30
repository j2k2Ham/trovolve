import React from 'react';
import { useDevice } from '../lib/phone';
import { whyNotShown } from '../lib/waiting';
import type { WaitingReason } from '../types';

interface Props {
  /** Why the picture does not show. */
  readonly reason: WaitingReason;
  /** The file's name, where the picture itself would say it; left out on a tile, which names its file already. */
  readonly name?: string;
  /** Its place and size, as classes. */
  readonly className?: string;
}

/**
 * Stands where a picture would that this device cannot show, saying why: in full where there is room for it, and in a word
 * ("HEVC", "HDR") on the smallest tiles, with the rest on pointing at it.
 */
export function WaitingStill({ reason, name, className = '' }: Props) {
  const { full, short } = whyNotShown(reason, useDevice());
  const said = name === undefined ? { 'aria-hidden': true } : { role: 'img', 'aria-label': `${name}. ${full}` };
  return (
    <span {...said} title={full} className={`waiting-still grid place-items-center overflow-hidden bg-s3 text-center text-t2 ${className}`}>
      <span className="in-full px-2 text-[12px] leading-snug">{full}</span>
      <span className="in-short font-mono text-[9px] font-medium">{short}</span>
    </span>
  );
}

interface StillProps extends Omit<React.ComponentPropsWithoutRef<'img'>, 'alt'> {
  /** Why the picture does not show, where this device cannot read it: it is not asked for then. */
  readonly waiting?: WaitingReason | null;
  /** The file's name, where nothing around it says it. */
  readonly name?: string;
}

/** A picture, or what stands for one this device cannot show, in the very same place. */
export function Still({ waiting, name, className, ...img }: StillProps) {
  return waiting ? <WaitingStill reason={waiting} name={name} className={className} /> : <img alt={name ?? ''} className={className} {...img} />;
}
