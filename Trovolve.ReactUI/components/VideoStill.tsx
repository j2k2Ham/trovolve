import React, { useState } from 'react';

interface Props {
  /** Where the video's still is asked for; the answer may be that there is none. */
  readonly src: string;
  /** Its place and size, as classes; where it is laid over something it says `absolute`. */
  readonly className?: string;
  /** Half the play mark's height, in pixels; 0 leaves the mark out. */
  readonly play?: number;
  /** Fills the space, cutting what does not fit, or shows the whole still. */
  readonly fit?: 'cover' | 'contain';
}

/**
 * A video as it is shown everywhere (Jamie, 2026-12-23): a still of it under a play mark, so that the person knows which
 * video it is without playing it; the play mark alone on a dark tile where no still can be had. Like a picture's
 * preview it says nothing itself: what it is on names the file.
 */
export function VideoStill({ src, className = '', play = 7, fit = 'cover' }: Props) {
  const [missing, setMissing] = useState<string>();
  // One cell holds both, the mark over the still, so that where it stands is left to what draws it.
  return (
    <span aria-hidden className={`grid grid-cols-[100%] grid-rows-[100%] place-items-center overflow-hidden bg-[#1c2124] ${className}`}>
      {missing !== src && (
        <img src={src} alt="" loading="lazy" decoding="async" draggable={false} onError={() => setMissing(src)}
          className={`col-start-1 row-start-1 h-full w-full ${fit === 'cover' ? 'object-cover' : 'object-contain'}`} />
      )}
      {play > 0 && (
        <span className="z-[1] col-start-1 row-start-1 grid place-items-center rounded-full bg-black/45" style={{ width: play * 4, height: play * 4 }}>
          <span className="h-0 w-0 border-y-transparent border-l-white" style={{ marginLeft: play * 0.35, borderTopWidth: play, borderBottomWidth: play, borderLeftWidth: play * 1.6 }} />
        </span>
      )}
    </span>
  );
}
