import React, { useEffect, useRef, useState } from 'react';
import { Scrim } from './Scrim';
import type { PhotoDto } from '../types';
import { formatCoordinates, formatFile, formatTaken, hasCoordinates, mapUrl } from '../lib/format';
import { Differences } from './Differences';
import type { ComparedFile } from '../lib/categories';
import { PhotoView } from './PhotoThumb';

/** One of the files the window shows, with what it is called there. */
type WindowFile = ComparedFile;

interface Props {
  /** The file double-clicked. */
  readonly shown: WindowFile;
  /** What it is compared with, such as the shot a burst keeps; none for a file on its own. */
  readonly other?: WindowFile;
  onOpenInViewer(photo: PhotoDto): void;
  onClose(): void;
}

type View = 'side' | 'shown' | 'other';

/** A file's name and details, with the folder it is in underneath. */
function Caption({ file }: { readonly file: WindowFile }) {
  return (
    <figcaption className="min-w-0 text-center text-[13px] text-t2">
      <span className="font-bold uppercase">{file.label}</span> {file.photo.fileName} · {formatFile(file.photo)}
      <span className="block truncate font-mono text-[12px] text-t3" title={file.photo.folder}>{file.photo.folder}</span>
    </figcaption>
  );
}

/**
 * A file double-clicked in Categories (Jamie, 2026-12-22), as the comparison window shows a copy: side by side with the
 * file it is compared with, or one at a time to flip between with Space, and its details beside them, with what differs.
 * Nothing about which is kept changes here.
 */
export function FileWindow({ shown, other, onOpenInViewer, onClose }: Props) {
  const [view, setView] = useState<View>(other ? 'side' : 'shown');
  const panel = useRef<HTMLDivElement>(null);
  const now = view === 'other' ? other! : shown;
  const views: { id: View; name: string }[] = other ? [{ id: 'side', name: 'Side by side' }, { id: 'shown', name: shown.label }, { id: 'other', name: other.label }] : [];

  useEffect(() => { panel.current?.focus(); }, []);
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
      // Space on a button or a player belongs to that control.
      if (other && e.key === ' ' && !(e.target instanceof Element && e.target.closest('button, a, video, input'))) {
        e.preventDefault();
        setView(v => (v === 'other' ? 'shown' : 'other'));
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [other, onClose]);

  const figure = (file: WindowFile, framed: boolean) => (
    <figure className="flex min-h-0 flex-1 flex-col gap-2">
      <div className={`min-h-0 flex-1 overflow-hidden rounded-[10px] ${framed ? 'p-[3px] shadow-[inset_0_0_0_3px_var(--keep-line)]' : 'p-px shadow-[inset_0_0_0_1px_var(--line)]'}`}>
        <PhotoView photo={file.photo} onOpenInViewer={onOpenInViewer} />
      </div>
      <Caption file={file} />
    </figure>
  );
  const details = now.photo;
  return (
    <Scrim className="fixed inset-0 z-30 bg-scrim lg:p-10" onDismiss={onClose}>
      <div ref={panel} tabIndex={-1} role="dialog" aria-modal="true" aria-label={`See ${shown.photo.fileName}`} className="flex h-full flex-col overflow-hidden border-line bg-s1 shadow-dialog outline-none lg:rounded-[18px] lg:border">
        <div className="flex min-h-[60px] shrink-0 flex-wrap items-center gap-x-3 gap-y-2 border-b border-line px-4 py-2.5 lg:h-[72px] lg:flex-nowrap lg:px-6 lg:py-0">
          <span className="min-w-0 truncate text-[18px] font-semibold max-lg:flex-1">{now.photo.fileName}</span>
          <button type="button" onClick={onClose} aria-label="Close" className="pill-quiet h-[38px] w-[38px] shrink-0 text-[18px] leading-none lg:order-last">×</button>
          {other && (
            <div role="group" aria-label="View" className="flex shrink-0 rounded-full bg-s2 p-1 max-lg:w-full lg:mx-auto">
              {views.map(v => (
                <button key={v.id} type="button" aria-pressed={view === v.id} onClick={() => setView(v.id)}
                  className={`pill h-9 px-3 text-[13.5px] max-lg:flex-1 lg:px-[18px] lg:text-[14px] ${view === v.id ? 'bg-t1 text-bg' : 'font-medium text-t2'}`}>{v.name}</button>
              ))}
            </div>
          )}
          <kbd className="hidden rounded-md border border-line px-2 py-0.5 font-mono text-[12px] text-t3 lg:inline">Esc</kbd>
        </div>
        <div className="grid min-h-0 flex-1 auto-rows-max grid-cols-1 overflow-y-auto lg:auto-rows-auto lg:grid-cols-[1fr_420px] lg:grid-rows-[minmax(0,1fr)] lg:overflow-hidden">
          <div className="flex min-h-0 min-w-0 flex-col gap-3 bg-stage p-3 max-lg:h-[62dvh] lg:p-6">
            {view === 'side' && other
              ? <div className="grid min-h-0 flex-1 grid-cols-2 gap-2.5 lg:gap-5">{figure(shown, false)}{figure(other, true)}</div>
              : figure(now, now === other)}
            {other && <p className="hidden text-center text-[12.5px] text-t3 lg:block">Press <kbd className="rounded border border-line px-1.5 font-mono">Space</kbd> to flip between the two in the same spot</p>}
          </div>
          <aside className="flex min-h-0 flex-col gap-5 overflow-y-auto border-line p-4 max-lg:border-t lg:border-l lg:p-6">
            <dl className="grid grid-cols-[72px_1fr] gap-x-3 gap-y-1.5 text-[13.5px]">
              <dt className="text-t3">Name</dt><dd className="font-medium [overflow-wrap:anywhere]">{details.fileName}</dd>
              <dt className="text-t3">Taken</dt><dd>{formatTaken(details.takenOn)}</dd>
              <dt className="text-t3">Folder</dt><dd className="font-mono text-[12.5px] [overflow-wrap:anywhere]">{details.folder}</dd>
              <dt className="text-t3">Place</dt>
              <dd>
                {details.placeName && <span className="block">{details.placeName}</span>}
                <span className={details.placeName ? 'text-t3' : undefined}>{formatCoordinates(details)}</span>
                {hasCoordinates(details) && <> · <a href={mapUrl(details)} target="_blank" rel="noreferrer" className="text-brand underline">Show on map</a></>}
              </dd>
              <dt className="text-t3">File</dt><dd>{formatFile(details)}</dd>
              <dt className="text-t3">Camera</dt><dd>{details.cameraModel ?? 'Not recorded'}</dd>
            </dl>
            {other && <div className="rounded-xl bg-amber-bg p-3.5"><Differences original={other.photo} copy={shown.photo} /></div>}
            <button type="button" onClick={() => onOpenInViewer(now.photo)} className="pill-quiet mt-auto h-11 text-[14px]">Open in default viewer</button>
          </aside>
        </div>
      </div>
    </Scrim>
  );
}
