import React, { useState } from 'react';
import type { PhotoDto } from '../types';
import { imageUrl, thumbnailUrl, videoUrl } from '../lib/apiClient';
import { formatDuration, formatFile, formatPlace, formatTaken } from '../lib/format';
import { Facts } from './HoverCard';
import { VideoStill } from './VideoStill';
import { WaitingStill } from './WaitingStill';

/** What is known of a picture or video, on the card shown while its tile is pointed at. */
export function PhotoFacts({ photo }: { readonly photo: PhotoDto }) {
  return <Facts rows={[
    ['Taken', formatTaken(photo.takenOn)],
    ['Folder', photo.folder, true],
    ['Place', formatPlace(photo)],
    ['File', formatFile(photo)],
    ['Camera', photo.cameraModel ?? 'Not recorded'],
  ]} />;
}

/** Small preview of a picture; for a video a still from it, under a play mark, with its playing time. */
export function PhotoThumb({ photo, className = '' }: { readonly photo: PhotoDto; readonly className?: string }) {
  if (photo.isVideo)
    return (
      <span className={`relative block overflow-hidden ${className}`}>
        <VideoStill src={thumbnailUrl(photo.id)} play={9} className="absolute inset-0" />
        {photo.durationSeconds != null && <span className="absolute bottom-1.5 right-1.5 rounded bg-black/60 px-1.5 font-mono text-[12px] text-white">{formatDuration(photo.durationSeconds)}</span>}
      </span>
    );
  if (photo.waiting) return <WaitingStill reason={photo.waiting} className={className} />;
  // Fetched at once, not as it scrolls into view: a page holds few enough for that, and none then appears late.
  return <img src={thumbnailUrl(photo.id)} alt="" decoding="async" className={`bg-s3 object-cover ${className}`} />;
}

/** The picture letterboxed at its true shape, its preview underneath while it loads; for a video a still from it. */
export function PhotoStill({ photo }: { readonly photo: PhotoDto }) {
  if (photo.isVideo)
    return (
      <VideoStill src={imageUrl(photo.id)} fit="contain" play={14} className="h-full w-full" />
    );
  if (photo.waiting) return <WaitingStill reason={photo.waiting} name={photo.fileName} className="h-full w-full" />;
  return (
    <span className="block h-full w-full bg-contain bg-center bg-no-repeat" style={{ backgroundImage: `url("${thumbnailUrl(photo.id)}")` }}>
      <img key={photo.id} src={imageUrl(photo.id)} alt={photo.fileName} className="h-full w-full object-contain" />
    </span>
  );
}

interface ViewProps {
  readonly photo: PhotoDto;
  /** Opens the file in the operating system's own viewer or player. */
  onOpenInViewer(photo: PhotoDto): void;
}

/** The picture at full size; for a video, a player. */
export function PhotoView({ photo, onOpenInViewer }: ViewProps) {
  if (photo.isVideo) return <VideoView key={photo.id} photo={photo} onOpenInViewer={onOpenInViewer} />;
  return <PhotoStill photo={photo} />;
}

function VideoView({ photo, onOpenInViewer }: ViewProps) {
  // Whether a browser can play a video depends on how the phone encoded it; when it cannot, the system player can.
  const [unplayable, setUnplayable] = useState(false);
  return (
    <div className="flex h-full w-full flex-col bg-stage">
      {unplayable ? (
        <div className="flex min-h-0 flex-1 flex-col items-center justify-center gap-2 p-6 text-center text-t2">
          <span className="break-all text-[14px] font-semibold text-t1">{photo.fileName}</span>
          <span className="max-w-sm text-[13px]">This browser cannot play this video. Open it in your default player instead.</span>
        </div>
      ) : (
        // eslint-disable-next-line jsx-a11y/media-has-caption -- people's own videos come with no captions to show
        <video src={videoUrl(photo.id)} controls preload="metadata" aria-label={photo.fileName} className="min-h-0 w-full flex-1 object-contain"
          onError={() => setUnplayable(true)}
          // Sound without a picture: the browser lacks the video decoder.
          onLoadedMetadata={e => { if (e.currentTarget.videoWidth === 0) setUnplayable(true); }} />
      )}
      <div className="flex items-center gap-3 px-3 py-2 text-[12.5px] text-t3">
        <span>Copies of a video are matched only when the files are identical, byte for byte.</span>
        <button type="button" className="pill-quiet ml-auto h-8 shrink-0 px-3.5 text-[13px]" onClick={() => onOpenInViewer(photo)}>Open in default player</button>
      </div>
    </div>
  );
}
