import React, { useEffect, useState } from 'react';
import { organizeImageUrl, organizeThumbnailUrl, setFavorite, sharePhoto, usePhotoDetails } from '../../lib/apiClient';
import { useBackLayer } from '../../lib/backStack';
import { useTapTwice } from '../../lib/doubleTap';
import { formatBytes, formatDuration } from '../../lib/format';
import { clockTime, takenAt, whereIs } from '../../lib/library';
import { joinPath, placeInFull, shortDate } from '../../lib/organize';
import { usePhone } from '../../lib/phone';
import { placeLine, shareLine } from '../../lib/search';
import type { OrganizeFileDto, OrganizePlaceDto } from '../../types';
import type { ToastKind } from '../Toaster';
import { useSideSwipe } from '../../lib/sideSwipe';
import { VideoStill } from '../VideoStill';
import { Still } from '../WaitingStill';
import { play, PlayButton } from './PlayButton';
import { ListGroup, PhoneButton, PhoneSwitch } from './Controls';
import { AddToFolderIcon, ChevronBackIcon, ArrowBackIcon, HeartIcon, InfoIcon, SendIcon, ShareIcon, TrashIcon } from './Icons';
import { Sheet } from './Sheet';

const said = (e: unknown) => (e instanceof Error ? e.message : String(e));

interface Props {
  readonly file: OrganizeFileDto;
  readonly places: readonly OrganizePlaceDto[];
  readonly root: string;
  /** Whether Share photo starts with Remove location on, as Settings has it. */
  readonly removeLocation: boolean;
  notify(message: string, kind: ToastKind): void;
  onClose(): void;
  /** Send, Add to album (Move to folder) and Delete: Library's, left out where the file is only looked at, as in Organize's preview. */
  onSend?(): void;
  onPut?(): void;
  onDelete?(): void;
  /** Shows the file after this one (1) or before it (-1), by a swipe or the arrow keys; left out where there is only one. */
  onStep?(by: 1 | -1): void;
}

/**
 * 28: one picture or video, whole, on black, with when and where it was taken above it and Share, Favorite, Info and
 * Delete below: a glass capsule of icons on iOS, a bar with labels on Android. Info shows what the file is, with Send
 * and Add to album (Move to folder); Share opens Share photo. Opened from Organize's preview it has no Send, Add to album
 * or Delete, as the file there is on its way somewhere already. A swipe across goes to the next file or the one before,
 * and a video has Play over its still, for the phone's own player; two taps anywhere on it play it too, the first of which
 * may be the tap that opened it (Jamie, 2026-12-23).
 */
export function Viewer({ file, places, root, removeLocation, notify, onClose, onSend, onPut, onDelete, onStep }: Props) {
  const { ios, words } = usePhone();
  const path = joinPath(file.folder, file.name);
  const details = usePhotoDetails(path).data;
  const [info, setInfo] = useState(false);
  const [sharing, setSharing] = useState(false);
  useBackLayer(true, onClose);
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
      else if (e.key === 'ArrowRight') onStep?.(1);
      else if (e.key === 'ArrowLeft') onStep?.(-1);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose, onStep]);
  const swipe = useSideSwipe(by => onStep?.(by));
  // A video tapped twice in Library plays: the first tap opened it here.
  const { screen, taps } = useTapTwice(() => { if (file.isVideo) play(path, notify); });
  const place = file.place == null ? undefined : placeInFull(places[file.place]);
  // The heart follows a tap at once, as the phone's photos app can take a while to say it changed; kept with the file
  // it was for, and put back should the phone refuse.
  const [marked, setMarked] = useState<{ readonly path: string; readonly favorite: boolean }>();
  const favorite = marked?.path === path ? marked.favorite : details?.favorite ?? false;

  async function markFavorite() {
    const was = favorite;
    setMarked({ path, favorite: !was });
    try {
      await setFavorite(path, !was);
    } catch (e) {
      setMarked({ path, favorite: was });
      notify(said(e), 'error');
    }
  }

  const size = [formatBytes(file.sizeBytes), file.width > 0 ? `${file.width} × ${file.height}` : undefined, file.durationSeconds == null ? undefined : formatDuration(file.durationSeconds)];
  const rows: readonly [string, string][] = [
    ['Name', file.name],
    ['Date', takenAt(file.date)],
    ['Place', place ?? 'No location'],
    ['Camera', details === undefined ? '…' : details.camera ?? 'Not known'],
    ['Size', size.filter(Boolean).join(' · ')],
    [words.Album, whereIs(file.folder, root, words)],
  ];
  const tools = [
    { label: 'Share', icon: <ShareIcon size={22} />, run: () => setSharing(true) },
    { label: 'Favorite', icon: <HeartIcon filled={favorite} />, run: () => void markFavorite(), pressed: favorite },
    { label: 'Info', icon: <InfoIcon />, run: () => setInfo(i => !i), pressed: info },
    ...(onDelete ? [{ label: 'Delete', icon: <TrashIcon size={22} />, run: onDelete }] : []),
  ];

  return (
    <div ref={screen} {...taps} role="dialog" aria-modal aria-label={file.name} className="fixed inset-0 z-40 flex animate-fade-in flex-col bg-stage font-ui text-white">
      <div className={`flex items-center gap-3 pb-2 pt-[calc(var(--safe-t)+8px)] ${ios ? 'px-3' : 'px-1'}`}>
        <button type="button" aria-label="Back" onClick={onClose} className={`grid shrink-0 place-items-center rounded-full ${ios ? 'h-11 w-11 bg-white/[.14]' : 'h-12 w-12'}`}>
          {ios ? <ChevronBackIcon /> : <ArrowBackIcon size={24} />}
        </button>
        <div className={`min-w-0 flex-1 ${ios ? 'text-center' : ''}`}>
          <p className="truncate text-[15px] font-semibold">{shortDate(file.date)}</p>
          <p className="truncate text-[12.5px] text-white/[.72]">{[place ?? 'No location', clockTime(file.date)].join(' · ')}</p>
        </div>
        {ios && <span className="w-11 shrink-0" />}
      </div>
      <div className="relative flex min-h-0 flex-1 touch-pan-y select-none items-center justify-center" data-taps {...swipe}>
        {file.isVideo
          ? <>
            <VideoStill key={file.id} src={organizeImageUrl(file.id)} play={0} fit="contain" className="absolute inset-0 mx-auto max-w-[680px]" />
            <PlayButton name={file.name} onPlay={() => play(path, notify)} />
          </>
          : (
            // The small preview shows at once, under the whole picture, which can take a moment to arrive.
            <span key={file.id} className="relative h-full w-full max-w-[680px]">
              {!file.waiting && <img src={organizeThumbnailUrl(file.id)} alt="" draggable={false} className="absolute inset-0 h-full w-full object-contain" />}
              <Still waiting={file.waiting} src={organizeImageUrl(file.id)} name={file.name} draggable={false} className="absolute inset-0 h-full w-full object-contain" />
            </span>
          )}
      </div>
      {info && (
        <section aria-label="Info" className="mx-auto flex w-full max-w-[680px] flex-col gap-2 px-4 pt-2">
          <dl className="overflow-hidden rounded-cell bg-white/[.1] text-[15px]">
            {rows.map(([key, value], i) => (
              <div key={key} className={`flex min-h-[42px] items-center gap-3 px-4 py-2 ${i > 0 ? 'border-t border-white/[.12]' : ''}`}>
                <dt className="w-[72px] shrink-0 text-white/[.66]">{key}</dt>
                <dd className="min-w-0 flex-1 break-words">{value}</dd>
              </div>
            ))}
          </dl>
          {onSend && onPut && <div className="grid grid-cols-2 gap-2">
            <button type="button" onClick={onSend} className="flex h-11 items-center justify-center gap-2 rounded-full bg-white/[.14] text-[15px] font-semibold"><SendIcon size={18} />Send</button>
            <button type="button" onClick={onPut} className="flex h-11 items-center justify-center gap-2 rounded-full bg-white/[.14] text-[15px] font-semibold"><AddToFolderIcon size={18} />{words.put}</button>
          </div>}
        </section>
      )}
      {ios
        ? (
          <div role="toolbar" aria-label="Photo" className="mx-auto mb-[calc(var(--safe-b)+8px)] mt-2 flex h-[58px] items-center gap-1 rounded-full border-[0.5px] border-white/[.14] bg-white/[.14] px-1.5 backdrop-blur-xl">
            {tools.map(t => (
              <button key={t.label} type="button" aria-label={t.label} aria-pressed={t.pressed} onClick={t.run}
                className={`grid h-[46px] w-14 place-items-center rounded-full ${t.label === 'Info' && info ? 'bg-white/[.16]' : ''}`}>{t.icon}</button>
            ))}
          </div>
        )
        : (
          <div role="toolbar" aria-label="Photo" className={`grid h-20 shrink-0 ${tools.length === 4 ? 'grid-cols-4' : 'grid-cols-3'} items-center pb-[var(--safe-b)] text-[12px] font-medium`}>
            {tools.map(t => (
              <button key={t.label} type="button" aria-pressed={t.pressed} onClick={t.run} className="flex flex-col items-center gap-1">
                <span className={`grid h-[30px] w-14 place-items-center rounded-[15px] ${t.label === 'Info' && info ? 'bg-white/[.16]' : ''}`}>{t.icon}</span>{t.label}
              </button>
            ))}
          </div>
        )}
      {sharing && <SharePhotoSheet file={file} path={path} place={place} removeLocation={removeLocation} notify={notify} onClose={() => setSharing(false)} />}
    </div>
  );
}

/** What Share photo is about, and where its switches start. */
export interface ShareProps {
  readonly file: OrganizeFileDto;
  readonly path: string;
  /** Where it was taken, in full; undefined when it does not say. */
  readonly place: string | undefined;
  readonly removeLocation: boolean;
  notify(message: string, kind: ToastKind): void;
  onClose(): void;
}

/**
 * 28's sheet, Share photo: a copy without where it was taken (on to start with, as Settings has it) and, when asked,
 * without the camera's details, handed to the phone's share sheet. The photo in the library keeps them.
 */
export function SharePhotoSheet({ file, path, place, removeLocation: startWithout, notify, onClose }: ShareProps) {
  const [removeLocation, setRemoveLocation] = useState(startWithout);
  const [removeCamera, setRemoveCamera] = useState(false);
  const [busy, setBusy] = useState(false);
  async function share() {
    setBusy(true);
    try {
      await sharePhoto(path, removeLocation, removeCamera);
      onClose();
    } catch (e) {
      notify(said(e), 'error');
    } finally {
      setBusy(false);
    }
  }
  return (
    <Sheet title="Share photo" bare onClose={onClose}>
      <div className="flex flex-col gap-4 px-5 pb-2 pt-3 text-t1">
        <div className="flex items-center gap-3.5">
          <span className="grid h-[60px] w-[60px] shrink-0 place-items-center overflow-hidden rounded-[12px] bg-fill text-t2">
            {file.isVideo ? <VideoStill src={organizeThumbnailUrl(file.id)} className="h-full w-full" /> : <Still waiting={file.waiting} src={organizeThumbnailUrl(file.id)} className="h-full w-full object-cover" />}
          </span>
          <div className="min-w-0">
            <h2 className="font-title text-[20px] font-bold">Share photo</h2>
            <p className="text-[14px] text-t2">{shareLine(removeLocation, removeCamera)}</p>
          </div>
        </div>
        <ListGroup inSheet>
          <PhoneSwitch inList label="Remove location" detail={placeLine(place, removeLocation)} on={removeLocation} onChange={setRemoveLocation} />
          <PhoneSwitch inList label="Remove camera details" detail="Camera model, lens and exposure" on={removeCamera} onChange={setRemoveCamera} />
        </ListGroup>
        <p className="text-[13.5px] leading-[1.4] text-t2">The photo in your library keeps its location and details. Only the shared copy changes.</p>
        <PhoneButton disabled={busy} onClick={() => void share()}><span className="flex items-center justify-center gap-2"><ShareIcon size={18} />Share</span></PhoneButton>
        <button type="button" onClick={onClose} className="py-1.5 text-center text-[15px] font-semibold text-acc">Not now</button>
      </div>
    </Sheet>
  );
}
