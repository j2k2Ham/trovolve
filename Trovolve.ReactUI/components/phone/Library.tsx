import React, { useCallback, useMemo, useState } from 'react';
import { createPortal } from 'react-dom';
import { applyOrganize, chooseMorePhotos, organizeThumbnailUrl, planOrganize, removeOrganize, undoChange, useFixes, usePhotoAccess, useTrips, useVault } from '../../lib/apiClient';
import { useBackLayer } from '../../lib/backStack';
import type { DistanceUnit } from '../../lib/distance';
import { leaf } from '../../lib/format';
import {
  albumsOf, deleteQuestion, filterCounts, items, libraryFilters, newAlbumBase, shows,
  type Album, type BackedUp, type Library, type LibraryFilter,
} from '../../lib/library';
import { checkedAt, gigabytes } from '../../lib/backup';
import { beside, deletedSaid } from '../../lib/categories';
import { checkFolderName, pathOf, placeInFull, resolveNames } from '../../lib/organize';
import { deviceWord, usePhone, type Collection } from '../../lib/phone';
import type { LibraryBackupDto, OrganizeDestination, OrganizeFileDto, OrganizePlaceDto, SafeReviewDto, YearReviewDto } from '../../types';
import type { ToastAction, ToastKind } from '../Toaster';
import { Chip, ListGroup, ListRow, PhoneButton } from './Controls';
import { CheckIcon, CloseIcon, FolderIcon, LaptopIcon } from './Icons';
import { FastScroll } from './FastScroll';
import { SelectEverything, SelectionBar } from './PhotoGrid';
import { PhotoMonths } from './PhotoMonths';
import { PickArea } from './PickArea';
import { VideoStill } from '../VideoStill';
import { Still } from '../WaitingStill';
import { play } from './PlayButton';
import { PlaceContext, RootHeader, Screen } from './Screens';
import { SearchField, SearchScreen } from './Search';
import { SharePhotoSheet, Viewer } from './Viewer';
import { FixesScreen, FixesTile } from './Fixes';
import { HiddenScreen, HiddenTile } from './Hidden';
import { TripsCard, TripsScreen, TripsTile } from './Trips';
import { YearCard } from './YearInReview';
import { usePlanGate } from './ProSheet';
import { ConfirmSheet, Sheet } from './Sheet';
import { largest, limitLine } from '../../lib/plan';
import { Loading, PicturesLoading } from '../Loading';

type Notify = (message: string, kind: ToastKind, action?: ToastAction) => void;

const said = (e: unknown) => (e instanceof Error ? e.message : String(e));
const NO_PLACES: OrganizePlaceDto[] = [];
const NO_ALBUMS: readonly Album[] = [];

interface Props {
  readonly library: Library;
  /** Choosing files rather than opening them. */
  readonly selecting: boolean;
  onSelecting(on: boolean): void;
  /** What is chosen as choosing starts, such as what was sent last (Jamie, 2026-12-23); nothing without it. */
  readonly startWith?: readonly string[];
  /** Which files are shown, which Organize can set too. */
  readonly filter: LibraryFilter;
  onFilter(filter: LibraryFilter): void;
  /** Albums or folders named in Organize and not made yet, offered beside those there are. */
  readonly made?: readonly Album[];
  notify: Notify;
  /** Sends these pictures and videos, by their ids, to the computer now; `chosen` when Select chose them, not one on its own. */
  onSend(ids: string[], chosen?: boolean): void;
  /** Which are on the computer and which wait, once the phone backs up to one. */
  readonly backup?: LibraryBackupDto;
  /** What could be freed, for the banner that leads to Safe to delete. */
  readonly safe?: SafeReviewDto;
  /** Opens Safe to delete. */
  onReview?(): void;
  /** Year in review, in December and January; its card shows while it is due. */
  readonly year?: YearReviewDto;
  /** Opens Year in review. */
  onYear?(): void;
  /** Whether Share photo starts with Remove location on, as Settings has it. */
  readonly removeLocation?: boolean;
  /** The unit distances are said in. */
  readonly unit?: DistanceUnit;
  /** Raised each time Search is asked for from outside, as from the app icon's menu: Search opens. */
  readonly searchAsked?: number;
  /** The collection open, if any: over every tab on a phone, in place of the tab on a tablet. */
  readonly collection?: Collection;
  /** Opens a collection, or, with none, closes the one open; without it, Library keeps which is open itself. */
  onCollection?(collection?: Collection): void;
  /** Told while the screen scrolls, and when it has stopped: a phone's tab bar keeps out of the way meanwhile. */
  onScrolling?(scrolling: boolean): void;
}

/**
 * Library: every picture and video on the phone, latest first, by month, narrowed by a filter, with the search field
 * above them (26). Tapping one opens it; Select chooses several to send, put in an album or folder, or delete, by taps,
 * by drawing a finger across them, or all at once; a finger that stays on one offers what can be done with it alone.
 */
export function LibraryScreen({ library, selecting, onSelecting, filter, onFilter, made = NO_ALBUMS, notify, onSend, backup, safe, onReview, year, onYear, removeLocation = true, unit = 'miles', searchAsked = 0, collection: given, onCollection, startWith, onScrolling }: Props) {
  const { platform, ios, tablet, words, placeSlot } = usePhone();
  const backedUp = useMemo<BackedUp | undefined>(() => (backup?.computer ? { on: new Set(backup.onComputer), waiting: new Set(backup.waiting) } : undefined), [backup]);
  const [bannerHidden, setBannerHidden] = useState(false);
  const access = usePhotoAccess().data?.access;
  const { root, files, listing, reading, finding = false } = library;
  const places = listing?.places ?? NO_PLACES;
  const [picked, setPicked] = useState<ReadonlySet<string>>(new Set());
  // Choosing starts with what it is given, less what is no longer there, and ends with nothing chosen.
  const [chose, setChose] = useState(false);
  if (chose !== selecting) {
    setChose(selecting);
    const again = new Set(selecting ? startWith : []);
    setPicked(again.size > 0 ? new Set(files.filter(f => again.has(f.id)).map(f => f.id)) : again);
  }
  // The files a sheet is about: those chosen, or the one open in the viewer.
  const [acting, setActing] = useState<{ files: OrganizeFileDto[]; sheet: 'menu' | 'share' | 'put' | 'new' | 'delete'; /** One file on its own, not what is chosen, which stays chosen. */ alone?: boolean }>();
  const gate = usePlanGate();
  // The file open in the viewer, and those a swipe goes through from it, in the order they were shown where it was opened.
  const [viewing, setViewing] = useState<{ readonly id: string; readonly among: readonly OrganizeFileDto[] }>();
  const [searching, setSearching] = useState(false);
  // Search asked for from outside opens it, adjusted while drawing rather than after.
  const [searchSeen, setSearchSeen] = useState(searchAsked);
  if (searchAsked !== searchSeen) {
    setSearchSeen(searchAsked);
    setSearching(true);
  }
  const trips = useTrips(!selecting).data;
  const fixes = useFixes(!selecting).data;
  const vault = useVault(!selecting).data;
  const [busy, setBusy] = useState(false);

  const counts = useMemo(() => (root ? filterCounts(files, root, platform, backedUp) : undefined), [files, root, platform, backedUp]);
  const filtered = useMemo(() => (root ? files.filter(f => shows(filter, f, root, platform, backedUp)) : []), [files, filter, root, platform, backedUp]);
  const ids = useMemo(() => filtered.map(f => f.id), [filtered]);
  const pickedHere = useMemo(() => ids.reduce((n, id) => n + (picked.has(id) ? 1 : 0), 0), [ids, picked]);
  const albums = useMemo(() => {
    if (!root) return [];
    const there = albumsOf(files, root, words);
    return [...there, ...made.filter(m => !there.some(a => a.path === m.path))];
  }, [files, root, words, made]);
  const chosen = files.filter(f => picked.has(f.id));
  const viewed = files.find(f => f.id === viewing?.id);

  const stopSelecting = () => onSelecting(false);
  useBackLayer(selecting, stopSelecting);

  // Everything the filter shows, or none of it; what another filter shows keeps what it had.
  const selectShown = (all: boolean) => {
    const next = new Set(picked);
    for (const id of ids) if (all) next.add(id); else next.delete(id);
    setPicked(next);
  };

  // The same from one drawing to the next, so that the parts of the grid not touched are not drawn again.
  const tap = useCallback((id: string) => {
    if (!selecting) { setViewing({ id, among: filtered }); return; }
    setPicked(before => { const next = new Set(before); if (!next.delete(id)) next.add(id); return next; });
  }, [selecting, filtered]);

  // When a change is done, the files it was about are let go of, and the sheet and viewer put away.
  function finish() {
    const alone = acting?.alone ? acting.files[0].id : undefined;
    setActing(undefined);
    setViewing(undefined);
    if (alone === undefined) stopSelecting();
    else setPicked(before => new Set([...before].filter(id => id !== alone)));
  }

  async function undo(batchId: string) {
    try {
      const result = await undoChange(batchId);
      if (result.restored > 0) notify(`Moved ${items(result.restored)} back.`, 'ok');
      if (result.skipped > 0) notify(`${result.skipped.toLocaleString()} could not be put back. ${result.problems[0] ?? ''}`.trim(), 'error');
    } catch (e) {
      notify(said(e), 'error');
    }
  }

  async function change(run: () => Promise<{ batchId: string; done: number; skipped: number; problems: string[] }>, message: (done: number) => string) {
    setBusy(true);
    try {
      const result = await run();
      finish();
      if (result.done > 0) notify(message(result.done), 'ok', result.batchId ? { label: 'Undo', run: () => void undo(result.batchId) } : undefined);
      if (result.skipped > 0) notify(`${result.skipped.toLocaleString()} left where ${result.skipped === 1 ? 'it is' : 'they are'}. ${result.problems[0] ?? ''}`.trim(), 'error');
    } catch (e) {
      notify(said(e), 'error');
    } finally {
      setBusy(false);
    }
  }

  // Each file arrives under its own name, or, where that is taken, the name with a number: nothing is replaced.
  const put = (going: OrganizeFileDto[], destination: OrganizeDestination, label: string) => change(async () => {
    const plan = await planOrganize(destination, going.map(f => ({ id: f.id })));
    const { names } = resolveNames(going, plan, {}, {});
    return applyOrganize({ ...destination, mode: 'move', companions: true, label, files: Object.entries(names).map(([id, name]) => ({ id, name })) });
  }, done => `Moved ${items(done)} to ${label}.`);

  // To the phone's own bin, which has no Undo of Trovolve's (Jamie, 2026-11-20).
  const remove = (going: OrganizeFileDto[]) => change(() => removeOrganize(root!, going.map(f => f.id)), done => deletedSaid(done, words.bin));

  async function chooseMore() {
    try {
      const after = await chooseMorePhotos();
      notify(after.access === 'everything' ? 'Trovolve can now see all your photos.' : 'Trovolve can see the photos you selected.', 'ok');
    } catch (e) {
      notify(`The photo picker could not be shown: ${said(e)}`, 'error');
    }
  }

  const all = counts?.all ?? 0;
  const title = !selecting ? 'Library' : picked.size === 0 ? 'Select items' : `${picked.size.toLocaleString()} selected`;
  const subtitle = selecting ? undefined
    : reading ? (reading.total > 0 ? `Reading… ${reading.done.toLocaleString()} of ${reading.total.toLocaleString()}` : 'Reading your photos…')
      : access === 'selected' ? `The ${all.toLocaleString()} photos you chose`
        : `${all.toLocaleString()} ${all === 1 ? 'photo or video' : 'photos and videos'}`;
  // Nothing is chosen while the library is still being read: what is chosen may not have its place yet.
  const textAction = selecting ? (ios ? { label: 'Cancel', run: stopSelecting } : undefined) : reading ? undefined : { label: 'Select', run: () => onSelecting(true) };
  // A deletion asks the plan first: when the free plan has fewer left today, the largest of those chosen go.
  const act = (sheet: 'put' | 'delete', going: OrganizeFileDto[], alone = false) => (sheet === 'put'
    ? setActing({ files: going, sheet, alone })
    : gate.remove(going.length, 'items', allowed => setActing({ files: largest(going, allowed), sheet, alone })));

  const [own, setOwn] = useState<Collection>();
  const collection = onCollection ? given : own;
  const openCollection = onCollection ?? setOwn;
  const close = () => openCollection(undefined);
  // A collection: over every tab on a phone; on a tablet where the shell keeps room for it beside the sidebar or rail.
  const collections = <>
    {collection === 'fixes' && <FixesScreen notify={notify} onClose={close} />}
    {collection === 'hidden' && <HiddenScreen files={files} notify={notify} onClose={close} />}
    {collection === 'trips' && <TripsScreen files={files} unit={unit} frozen={viewed !== undefined} notify={notify} onOpen={(f, among) => setViewing({ id: f.id, among })} onClose={close} />}
  </>;
  const banner = backup?.computer && safe && safe.checked.count > 0 && !bannerHidden && !selecting && (
    <section aria-label={`On ${backup.computer}`} className={`flex gap-3 rounded-[20px] bg-cell p-4 ${tablet ? 'min-w-0 flex-[1.4]' : 'mx-4 mb-3'}`}>
      <span aria-hidden className="grid h-9 w-9 shrink-0 place-items-center rounded-[10px] bg-acc-soft text-on-acc-soft"><LaptopIcon /></span>
      <div className="flex min-w-0 flex-1 flex-col gap-2">
        <div>
          <p className="text-[15px] font-semibold">{items(safe.checked.count)} {safe.checked.count === 1 ? 'is' : 'are'} on {backup.computer}</p>
          <p className="text-[13.5px] leading-[1.4] text-t2">Remove them from this {deviceWord(platform, tablet)} to free up to {gigabytes(safe.checked.bytes)}.</p>
        </div>
        <button type="button" onClick={onReview} className="h-9 self-start rounded-full bg-acc px-4 text-[14.5px] font-semibold text-on-acc">Review</button>
      </div>
      <button type="button" aria-label="Hide" onClick={() => setBannerHidden(true)} className="grid h-7 w-7 shrink-0 place-items-center rounded-full text-t2"><CloseIcon size={16} /></button>
    </section>
  );
  const yearCard = year?.year != null && !selecting && onYear && <YearCard review={year} onWatch={onYear} inRow={tablet} />;

  return (
    <Screen label="Library">
      <RootHeader title={title} subtitle={subtitle} textAction={textAction} onStop={selecting && !ios ? stopSelecting : undefined} noGear={selecting} hides={selecting}
        under={selecting && <SelectEverything of={filtered.length} chosen={pickedHere} onChange={selectShown} />}
        side={tablet && !selecting ? <SearchField side onOpen={() => setSearching(true)} /> : undefined} />
      {!selecting && !tablet && <SearchField onOpen={() => setSearching(true)} />}
      {!selecting && !tablet && (
        <div className="grid grid-cols-3 gap-3 px-4 pb-3">
          <TripsTile trips={trips} onOpen={() => openCollection('trips')} />
          <FixesTile fixes={fixes} onOpen={() => openCollection('fixes')} />
          <HiddenTile vault={vault} free={gate.plan?.tier === 'free'} onOpen={() => openCollection('hidden')} />
        </div>
      )}
      {/* T1's row on a tablet: what is on the computer, Trips, and Year in review while it is due. */}
      {!selecting && tablet && (
        <div className="flex gap-3 px-4 pb-4">
          {banner}
          <TripsCard trips={trips} onOpen={() => openCollection('trips')} />
          {yearCard}
        </div>
      )}
      {access === 'selected' && (
        <div role="note" className="mx-4 mb-3 flex items-center gap-3 rounded-cell bg-acc-soft px-4 py-3.5 text-on-acc-soft">
          <p className="min-w-0 flex-1 text-[14.5px] leading-[1.4]">Trovolve can see only the {all.toLocaleString()} photos you chose. Copies among the rest are not found.</p>
          <button type="button" onClick={() => void chooseMore()} className="h-9 shrink-0 rounded-full bg-acc px-4 text-[14.5px] font-semibold text-on-acc">Choose more</button>
        </div>
      )}
      {!tablet && banner}
      {!tablet && yearCard}
      <div role="group" aria-label="Show" className="flex shrink-0 gap-2 overflow-x-auto px-4 pb-1">
        {libraryFilters(backup?.computer).map(({ id, label }) => (
          <Chip key={id} label={label} count={counts?.[id].toLocaleString()} on={filter === id} onClick={() => onFilter(id)} />
        ))}
      </div>
      {library.error !== undefined && <p role="alert" className="px-4 py-10 text-center text-[15px] text-t2">Trovolve could not read your photos: {said(library.error)}</p>}
      {library.error === undefined && (reading || finding) && filtered.length === 0 && <Loading says="Reading your photos and videos…" soFar={filter === 'all' ? 'No photos or videos yet.' : 'Nothing with this filter yet.'} progress={reading} />}
      {library.error === undefined && !reading && !finding && filtered.length === 0 && (
        <p className="px-4 py-16 text-center text-[15px] text-t2">{filter === 'all' ? 'No photos or videos yet.' : 'Nothing here with this filter.'}</p>
      )}
      <PickArea ids={ids} choosing={selecting} picked={picked} onPicked={setPicked} onHold={id => setActing({ files: files.filter(f => f.id === id), sheet: 'menu' })}>
        <PhotoMonths files={filtered} selecting={selecting} selected={picked} backedUp={backedUp?.on} onTap={tap} />
        <PicturesLoading of={`${filter} ${filtered.length > 0}`} says="Loading your photos and videos…" />
      </PickArea>
      <FastScroll onScrolling={onScrolling ?? nothing} />
      {backup?.lastChecked && filtered.length > 0 && (
        <p className="flex items-center gap-2 px-4 py-4 text-[13px] text-t2">
          <span aria-hidden className="grid h-[18px] w-[18px] place-items-center rounded-full bg-fill2 text-t1"><CheckIcon size={11} /></span>
          On {backup.computer}, checked {checkedAt(backup.lastChecked, new Date())}
        </p>
      )}

      {selecting && <SelectionBar count={chosen.length} onSend={() => { onSend(chosen.map(f => f.id), true); stopSelecting(); }} onPut={() => act('put', chosen)} onDelete={() => act('delete', chosen)} />}
      {/* Drawn over the whole page, tabs and all: inside the tab they would be under the shell's bars. */}
      {placeSlot && createPortal(<PlaceContext.Provider value>{collections}</PlaceContext.Provider>, placeSlot)}
      {createPortal(<>
      {searching && <SearchScreen files={files} notify={notify} onOpen={(f, among) => setViewing({ id: f.id, among })} onClose={() => setSearching(false)} />}
      {!tablet && collections}
      {viewed && (
        <Viewer file={viewed} places={places} root={root!} removeLocation={removeLocation} notify={notify} onClose={() => setViewing(undefined)}
          onStep={by => setViewing({ ...viewing!, id: beside(viewing!.among, f => f.id === viewed.id, by).id })}
          onSend={() => { onSend([viewed.id]); setViewing(undefined); }} onPut={() => act('put', [viewed], true)} onDelete={() => act('delete', [viewed], true)} />
      )}
      {acting?.sheet === 'menu' && (
        <HoldMenu file={acting.files[0]} onOpen={() => {
            const [file] = acting.files;
            setActing(undefined);
            setViewing({ id: file.id, among: filtered });
            if (file.isVideo) play(pathOf(file), notify);
          }} onShare={() => setActing({ ...acting, sheet: 'share' })}
          onSend={() => { setActing(undefined); onSend([acting.files[0].id]); }} onPut={() => act('put', acting.files, true)} onDelete={() => { setActing(undefined); act('delete', acting.files, true); }} onClose={() => setActing(undefined)} />
      )}
      {acting?.sheet === 'share' && (
        <SharePhotoSheet file={acting.files[0]} path={pathOf(acting.files[0])} place={acting.files[0].place == null ? undefined : placeInFull(places[acting.files[0].place])}
          removeLocation={removeLocation} notify={notify} onClose={() => setActing(undefined)} />
      )}
      {acting?.sheet === 'put' && (
        <PutSheet count={acting.files.length} albums={albums} busy={busy} onClose={() => setActing(undefined)}
          onAlbum={album => void put(acting.files, album.base ? { basePath: album.base, folderName: leaf(album.path), direct: false } : { basePath: album.path, folderName: '', direct: true }, leaf(album.path))}
          onNew={() => setActing({ ...acting, sheet: 'new' })} />
      )}
      {acting?.sheet === 'new' && (
        <NewAlbumSheet base={newAlbumBase(root!, platform)} albums={albums} busy={busy} onClose={() => setActing(undefined)}
          onCreate={(base, name) => void put(acting.files, { basePath: base, folderName: name, direct: false }, name)} />
      )}
      {acting?.sheet === 'delete' && (() => {
        const q = deleteQuestion(acting.files.map(f => f.name), words);
        const limit = limitLine(gate.plan);
        return <ConfirmSheet title={q.title} lines={limit ? [...q.lines, limit] : q.lines} confirmLabel={q.button} busy={busy} onConfirm={() => void remove(acting.files)} onCancel={() => setActing(undefined)} />;
      })()}
      </>, document.body)}
    </Screen>
  );
}

const nothing = () => undefined;

interface HoldMenuProps {
  readonly file: OrganizeFileDto;
  onOpen(): void;
  onShare(): void;
  onSend(): void;
  onPut(): void;
  onDelete(): void;
  onClose(): void;
}

/** What can be done with one file, once a finger has stayed on it: the file itself, larger, and each thing by its name. */
function HoldMenu({ file, onOpen, onShare, onSend, onPut, onDelete, onClose }: HoldMenuProps) {
  const { words } = usePhone();
  const rows: readonly [string, () => void][] = [[file.isVideo ? 'Open and play' : 'Open', onOpen], ['Share', onShare], ['Send', onSend], [words.put, onPut]];
  return (
    <Sheet title={file.name} onClose={onClose}>
      <div className="flex flex-col gap-3 px-4 pb-3 pt-2">
        <span className="relative mx-auto block h-[min(280px,34dvh)] w-full overflow-hidden rounded-[14px] bg-fill">
          {file.isVideo ? <VideoStill src={organizeThumbnailUrl(file.id)} fit="contain" play={12} className="h-full w-full" />
            : <Still waiting={file.waiting} src={organizeThumbnailUrl(file.id)} className="h-full w-full object-contain" />}
        </span>
        <ListGroup inSheet>
          {rows.map(([name, run]) => <ListRow key={name} onClick={run}>{name}</ListRow>)}
          <ListRow onClick={onDelete}><span className="text-danger-t">Delete</span></ListRow>
        </ListGroup>
      </div>
    </Sheet>
  );
}

interface PutSheetProps {
  readonly count: number;
  readonly albums: readonly Album[];
  readonly busy: boolean;
  onAlbum(album: Album): void;
  onNew(): void;
  onClose(): void;
}

/** Which album or folder the files go in: those there are, or a new one. */
function PutSheet({ count, albums, busy, onAlbum, onNew, onClose }: PutSheetProps) {
  const { ios, words } = usePhone();
  return (
    <Sheet title={ios ? `Add ${count.toLocaleString()} to an album` : `Move ${count.toLocaleString()} to a folder`} onClose={onClose}>
      <div className="px-4 pb-3 pt-2">
        <ListGroup inSheet>
          {albums.map(a => (
            <ListRow key={a.path} disabled={busy} onClick={() => onAlbum(a)}>
              <span className="flex items-center gap-3"><span className="text-t2"><FolderIcon size={20} /></span>{a.label}</span>
            </ListRow>
          ))}
          <ListRow disabled={busy} onClick={onNew}><span className="font-semibold text-acc">+ New {words.album}…</span></ListRow>
        </ListGroup>
      </div>
    </Sheet>
  );
}

interface NewAlbumProps {
  /** Where the new album or folder is made. */
  readonly base: string;
  readonly albums: readonly Album[];
  readonly busy: boolean;
  onCreate(base: string, name: string): void;
  onClose(): void;
}

/** A new album or folder: its name, and Create, which moves the files into it, or in Organize makes it ready for them. */
export function NewAlbumSheet({ base, albums, busy, onCreate, onClose }: NewAlbumProps) {
  const { ios, words } = usePhone();
  const [typed, setTyped] = useState('');
  const [problem, setProblem] = useState<string>();
  // The names of the albums already made where this one would go.
  const here = albums.filter(a => a.path.startsWith(base)).map(a => leaf(a.path));
  function create() {
    const checked = checkFolderName(typed, here);
    // Organize's words are a computer's; an iPhone has albums.
    if (checked.error !== undefined) { setProblem(ios ? checked.error.replace('a folder', 'an album').replace('new folder', 'new album').replace('Folder names', 'Album names') : checked.error); return; }
    onCreate(base, checked.name);
  }
  return (
    <Sheet title={`New ${words.album}`} onClose={onClose}>
      <form className="flex flex-col gap-3.5 px-4 pb-3 pt-2" onSubmit={e => { e.preventDefault(); create(); }}>
        <input value={typed} onChange={e => { setTyped(e.target.value); setProblem(undefined); }} aria-label={`${words.Album} name`} placeholder={`${words.Album} name`}
          aria-invalid={problem !== undefined} className="h-[54px] rounded-[14px] border border-sep bg-input px-4 text-[17px] text-t1 outline-none placeholder:text-t3" />
        {problem && <p role="alert" className="px-1 text-[14px] text-danger-t">{problem}</p>}
        <PhoneButton disabled={busy || !typed.trim()} onClick={create}>Create</PhoneButton>
      </form>
    </Sheet>
  );
}
