import React from 'react';
import { playVideo } from '../../lib/apiClient';
import type { ToastKind } from '../Toaster';

/** Plays a video in the phone's own player, over Trovolve; should the phone refuse, says why in a message. */
export function play(path: string, notify: (message: string, kind: ToastKind) => void): void {
  void playVideo(path).catch(e => notify(e instanceof Error ? e.message : String(e), 'error'));
}

/** The round button in the middle of a video shown large, which plays it in the phone's own player. */
export function PlayButton({ name, onPlay }: { readonly name: string; onPlay(): void }) {
  return (
    <button type="button" aria-label={`Play ${name}`} onClick={onPlay} className="absolute left-1/2 top-1/2 z-10 grid h-[72px] w-[72px] -translate-x-1/2 -translate-y-1/2 place-items-center rounded-full bg-black/55 text-white backdrop-blur-sm">
      <span aria-hidden className="ml-1.5 h-0 w-0 border-y-[14px] border-l-[23px] border-y-transparent border-l-white" />
    </button>
  );
}
