import React, { useEffect, useState } from 'react';
import { createPortal } from 'react-dom';
import { imageUrl, thumbnailUrl } from '../../lib/apiClient';
import { useBackLayer } from '../../lib/backStack';
import { detailRows, whereOf, type DetailRow } from '../../lib/cleanup';
import type { ComparedFile } from '../../lib/categories';
import { formatBytes } from '../../lib/format';
import { useDevice, usePhone } from '../../lib/phone';
import { namedWith } from '../../lib/waiting';
import type { PhotoDto } from '../../types';
import type { ToastKind } from '../Toaster';
import { VideoStill } from '../VideoStill';
import { WaitingStill } from '../WaitingStill';
import { play, PlayButton } from './PlayButton';
import { useSideSwipe } from '../../lib/sideSwipe';
import { BestIcon, CloseIcon } from './Icons';

/** A label over a picture; the one that stays has the brand's Best copy beside its word. */
export const Badge = ({ label, icon, className }: { readonly label: string; readonly icon?: boolean; readonly className: string }) => (
  <span aria-hidden className={`absolute flex h-6 max-w-[calc(100%-16px)] items-center gap-1 truncate rounded-full px-2.5 text-[11.5px] font-semibold ${className}`}>{icon && <BestIcon size={13} />}{label}</span>
);

/**
 * The whole picture over its small preview, which shows at once while the whole one arrives; for a video its still, under
 * a play mark where it is `marked` (elsewhere its Play button stands there).
 */
export function Full({ photo, fit, marked }: { readonly photo: PhotoDto; readonly fit: 'cover' | 'contain'; readonly marked?: boolean }) {
  if (photo.isVideo) return <VideoStill src={imageUrl(photo.id)} fit={fit} play={marked ? 12 : 0} className="absolute inset-0" />;
  if (photo.waiting) return <WaitingStill reason={photo.waiting} className="absolute inset-0" />;
  const f = fit === 'cover' ? 'object-cover' : 'object-contain';
  return (
    <>
      <img src={thumbnailUrl(photo.id)} alt="" draggable={false} className={`absolute inset-0 h-full w-full ${f}`} />
      <img key={photo.id} src={imageUrl(photo.id)} alt="" draggable={false} className={`absolute inset-0 h-full w-full ${f}`} />
    </>
  );
}

/** What a details card shows: its title, its rows, the two files' names over their columns, and the platform. */
export interface DetailsProps {
  readonly title: string;
  readonly rows: readonly DetailRow[];
  /** The two files' column headings, for what differs; what is the same has one value. */
  readonly columns?: readonly [string, string];
  readonly ios: boolean;
}

/** The details of the two files as a table: what differs, the copy's value marked, or what is the same in both. */
export function Details({ title, rows, columns, ios }: DetailsProps) {
  const grid = columns ? 'grid-cols-[78px_minmax(0,1fr)_minmax(0,1fr)]' : 'grid-cols-[78px_minmax(0,1fr)]';
  const line = `grid ${grid} items-center gap-x-3 px-3.5 py-3 min-h-[44px]`;
  const value = (r: DetailRow, text: string, extra = '') => <span role="cell" className={`[overflow-wrap:anywhere] ${r.code ? 'font-code text-[12.5px]' : 'text-[14px]'} ${extra}`}>{text}</span>;
  return (
    <section aria-label={title} className="flex flex-col gap-2">
      <h3 className={ios ? 'px-1 text-[13px] font-semibold uppercase tracking-[.02em] text-t2' : 'px-1 text-[14px] font-medium text-acc'}>{title}</h3>
      <div role="table" aria-label={title} className={ios
        ? 'overflow-hidden rounded-cell bg-cell [&>*+*]:border-t-[0.5px] [&>*+*]:border-sep'
        : 'flex flex-col gap-[2px] overflow-hidden rounded-[20px] [&>*]:rounded-[4px] [&>*]:bg-cell'}>
        {columns && (
          <div role="row" className={`${line} !min-h-0 !py-2 text-[12.5px] font-semibold text-t2`}>
            <span role="columnheader" />
            <span role="columnheader">{columns[0]}</span>
            <span role="columnheader">{columns[1]}</span>
          </div>
        )}
        {rows.map(r => (
          <div role="row" key={r.label} className={line}>
            <span role="rowheader" className="flex items-center gap-2 text-[13.5px] text-t2">{columns && <span aria-hidden className="h-1.5 w-1.5 shrink-0 rounded-full bg-amber" />}{r.label}</span>
            {value(r, r.original)}
            {columns && value(r, r.copy, 'text-amber')}
          </div>
        ))}
      </div>
    </section>
  );
}

/** One of the two files a comparison shows, with what it is called there. */
type Compared = ComparedFile;

interface CompareFilesProps {
  /** The file tapped twice. */
  readonly shown: Compared;
  /** What it is compared with, such as the shot a burst keeps; none for a file on its own, whose details alone are shown. */
  readonly other?: Compared;
  /** Shows the file after this one (1) or before it (-1), by a swipe or the arrow keys. */
  onStep(by: 1 | -1): void;
  notify(message: string, kind: ToastKind): void;
  onClose(): void;
}

/**
 * A file opened by a double tap in Clean up (Jamie, 2026-12-22), full screen on black: the picture, flipped by a tap to
 * the file it is compared with and back, and its details, what differs from the other first; a swipe across goes to the
 * next file or the one before (Jamie, 2026-12-23). A video has Play over its still. Nothing about which is kept changes here.
 */
export function CompareFiles({ shown, other, onStep, notify, onClose }: CompareFilesProps) {
  const { ios, words } = usePhone();
  const device = useDevice();
  const [side, setSide] = useState<'shown' | 'other'>('shown');
  // The next file starts on itself, not on what it is compared with.
  const [seen, setSeen] = useState(shown.photo.id);
  if (seen !== shown.photo.id) {
    setSeen(shown.photo.id);
    setSide('shown');
  }
  useBackLayer(true, onClose);
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
      else if (e.key === 'ArrowRight') onStep(1);
      else if (e.key === 'ArrowLeft') onStep(-1);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose, onStep]);
  const swipe = useSideSwipe(onStep);
  const now = side === 'other' && other ? other : shown;
  const rows = detailRows(other?.photo ?? shown.photo, shown.photo, undefined, words);
  const differ = other ? rows.filter(r => r.differs) : [];
  const same = other ? rows.filter(r => !r.differs) : rows;
  const picture = (
    <>
      <Full photo={now.photo} fit="contain" />
      <Badge label={now.label} className={`left-2.5 top-2.5 ${now === other ? 'bg-keep text-on-keep' : 'bg-white/[.22] text-white'}`} />
      <Badge label={`${now.photo.format ?? '?'} · ${formatBytes(now.photo.fileSizeBytes)}`} className="bottom-2.5 right-2.5 bg-black/55 text-white" />
    </>
  );
  return createPortal(
    <div role="dialog" aria-modal aria-label={`${now.photo.fileName}, full screen`} className="fixed inset-0 z-[46] flex animate-fade-in flex-col bg-stage font-ui text-white">
      <div className="flex items-center gap-3 px-3 pb-2 pt-[calc(var(--safe-t)+8px)]">
        <button type="button" aria-label="Close" onClick={onClose} className="grid h-11 w-11 shrink-0 place-items-center rounded-full bg-white/[.14]"><CloseIcon size={20} /></button>
        <div className="min-w-0 flex-1 text-center">
          <p className="truncate font-code text-[14px] font-medium">{now.photo.fileName}</p>
          <p className="truncate text-[12.5px] text-white/[.72]">In {whereOf(now.photo, undefined, words)}</p>
        </div>
        <span className="w-11 shrink-0" />
      </div>
      <div className="flex min-h-0 flex-1 flex-col overflow-y-auto pb-[calc(var(--safe-b)+12px)]">
        {/* Swiped anywhere across the screen, though the picture is narrower than a tablet's (Jamie, 2026-12-23). */}
        <div className="shrink-0 touch-pan-y select-none" {...swipe}>
          <div className="relative mx-auto flex h-[58dvh] w-full max-w-[680px] px-4 py-3">
            {other
              ? <button type="button" aria-label={namedWith(`Show ${now === other ? shown.label.toLowerCase() : other.label.toLowerCase()}`, now.photo, device)} onClick={() => setSide(s => (s === 'shown' ? 'other' : 'shown'))}
                  className="relative h-full w-full overflow-hidden rounded-[14px] bg-[#111]">{picture}</button>
              : <div className="relative h-full w-full overflow-hidden rounded-[14px] bg-[#111]">{picture}</div>}
            {now.photo.isVideo && <PlayButton name={now.photo.fileName} onPlay={() => play(now.photo.sourcePath, notify)} />}
          </div>
        </div>
        <div className="mx-auto flex w-full max-w-[680px] flex-col gap-4 px-4">
          {other && (
            <>
              <div role="radiogroup" aria-label="Show" className="flex h-[38px] rounded-full bg-white/[.12] p-[2px]">
                {([['shown', shown.label], ['other', other.label]] as const).map(([s, label]) => (
                  <button key={s} type="button" role="radio" aria-checked={side === s} onClick={() => setSide(s)}
                    className={`flex-1 rounded-full text-[14px] font-semibold ${side === s ? 'bg-white/[.28]' : ''}`}>{label}</button>
                ))}
              </div>
              <p className="text-center text-[13px] text-white/[.72]">Tap the picture to flip between them.</p>
            </>
          )}
          {/* The details on the screen's own colours, as the review shows them. */}
          <div className="flex flex-col gap-4 rounded-[20px] bg-bg p-3 text-t1">
            {differ.length > 0 && <Details title="What differs" rows={differ} columns={[other!.label, shown.label]} ios={ios} />}
            {same.length > 0 && <Details title={other ? 'The same in both' : 'Details'} rows={same} ios={ios} />}
          </div>
        </div>
      </div>
    </div>,
    document.body,
  );
}
