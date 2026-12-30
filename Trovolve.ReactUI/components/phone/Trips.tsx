import React, { useEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { chooseAway, chooseHome, makeTripFolder, renameTrip, thumbnailUrl, useTowns, useTownSearch, useTrip, useTrips } from '../../lib/apiClient';
import { useBackLayer } from '../../lib/backStack';
import type { DistanceUnit } from '../../lib/distance';
import { formatDuration } from '../../lib/format';
import { useDevice, usePhone } from '../../lib/phone';
import { namedWith } from '../../lib/waiting';
import { fileOf, filesOf } from '../../lib/search';
import { awaySaid, awayStops, dayTitle, folderNote, homeNote, nearestStop, noTrips, townName, tripCount, tripDates, tripLine } from '../../lib/trips';
import type { OrganizeFileDto, PhotoDto, TownDto, TripDto, TripsDto } from '../../types';
import type { ToastKind } from '../Toaster';
import { VideoStill } from '../VideoStill';
import { Still } from '../WaitingStill';
import { WorldMap } from '../WorldMap';
import { ListGroup, ListRow, PhoneButton, Radio, Segmented } from './Controls';
import { CollectionTile } from './CollectionTile';
import { HomeIcon, PlacesIcon } from './Icons';
import { usePlanGate } from './ProSheet';
import { PhotoGrid } from './PhotoGrid';
import { LayerScreen, PushedHeader, RootHeader, SplitView } from './Screens';
import { Sheet } from './Sheet';
import { Loading, PicturesLoading } from '../Loading';

type Notify = (message: string, kind: ToastKind) => void;

const errorOf = (e: unknown) => (e instanceof Error ? e.message : String(e));

/** The picture shown for a trip, or a video's still. */
function Cover({ photo }: { readonly photo: PhotoDto }) {
  return photo.isVideo
    ? <VideoStill src={thumbnailUrl(photo.id)} className="absolute inset-0" />
    : <Still waiting={photo.waiting} src={thumbnailUrl(photo.id)} className="absolute inset-0 h-full w-full object-cover" />;
}

/** How many trips there are, as Library's tile and card say it. */
const tripsSaid = (trips: TripsDto | undefined) =>
  trips === undefined ? 'Finding trips…' : trips.trips.length === 0 ? 'No trips yet' : `${trips.trips.length.toLocaleString()} trip${trips.trips.length === 1 ? '' : 's'}`;

/** 26: Library's Trips tile, with how many there are, opening Trips. */
export function TripsTile({ trips, onOpen }: { readonly trips: TripsDto | undefined; onOpen(): void }) {
  const latest = trips?.trips[0];
  const count = tripsSaid(trips);
  return (
    <CollectionTile label="Trips" line={count} onOpen={onOpen}>
      {latest ? <Cover photo={latest.cover} /> : <span className="text-t2"><PlacesIcon /></span>}
    </CollectionTile>
  );
}

/** T1: Trips in a tablet's row of cards, over the latest trip's cover, with how many there are and the latest's name. */
export function TripsCard({ trips, onOpen }: { readonly trips: TripsDto | undefined; onOpen(): void }) {
  const latest = trips?.trips[0];
  const device = useDevice();
  const line = latest ? `${tripsSaid(trips)} · ${latest.name} last` : tripsSaid(trips);
  return (
    <button type="button" onClick={onOpen} aria-label={latest ? namedWith(`Trips, ${line}`, latest.cover, device) : `Trips, ${line}`} className="relative flex min-h-[150px] min-w-0 flex-1 overflow-hidden rounded-[20px] bg-fill text-left">
      {latest ? <Cover photo={latest.cover} /> : <span className="absolute right-4 top-4 text-t2"><PlacesIcon /></span>}
      <span className={`relative mt-auto flex w-full flex-col gap-0.5 px-4 pb-3.5 pt-10 ${latest ? 'bg-[linear-gradient(rgba(0,0,0,0),rgba(0,0,0,.72))] text-white' : ''}`}>
        <span className="text-[17px] font-semibold">Trips</span>
        <span className="text-[13px]">{line}</span>
      </span>
    </button>
  );
}

interface Props {
  /** The library's files, which a photo of a trip opens in the viewer. */
  readonly files: readonly OrganizeFileDto[];
  /** The unit distances are said in. */
  readonly unit: DistanceUnit;
  /** The viewer is open over it, and puts itself away on Escape. */
  readonly frozen?: boolean;
  /** Opens one of a trip's photos, with all of that trip's in their order, which a swipe goes through. */
  onOpen(file: OrganizeFileDto, among: readonly OrganizeFileDto[]): void;
  notify: Notify;
  onClose(): void;
}

/**
 * 29–31: Trips, over every tab: the trips as a list or on the map, home with Change, and a trip with its days and
 * Make a folder on the computer. Built on the phone; nothing about where photos were taken leaves it.
 */
export function TripsScreen({ files, unit, frozen = false, onOpen, notify, onClose }: Props) {
  const { tablet } = usePhone();
  const trips = useTrips(true);
  const data = trips.data;
  const [view, setView] = useState<'list' | 'map'>('list');
  const [open, setOpen] = useState<string>();
  // On a tablet, the trip chosen in the list or on the map, shown in a card over the map; the latest at first.
  const [picked, setPicked] = useState<string>();
  const [choosing, setChoosing] = useState(false);
  const [naming, setNaming] = useState(false);
  const closeTrip = () => setOpen(undefined);
  useBackLayer(open !== undefined, closeTrip);
  useFolderEnded(data, notify);
  const trip = data?.trips.find(t => t.id === open);
  const device = useDevice();

  function openPhoto(photo: PhotoDto, all: readonly PhotoDto[]) {
    const file = fileOf(photo, files);
    if (file) onOpen(file, filesOf(all, files));
    else notify(`Trovolve is still reading ${photo.fileName}. Try again in a moment.`, 'info');
  }

  const sheets = <>
    {choosing && data && <HomeSheet home={data.home} chosen={data.homeChosen} awayMiles={data.awayMiles} unit={unit} notify={notify} onClose={() => setChoosing(false)} />}
    {naming && trip && <NameSheet trip={trip} notify={notify} onClose={() => setNaming(false)} />}
  </>;
  const said = trips.error !== undefined ? <p role="alert" className="px-4 py-10 text-center text-[15px] text-t2">Trips could not be found: {errorOf(trips.error)}</p>
    : !data ? <Loading says="Finding your trips…" />
      : !data.home ? (
        <div className="flex flex-col items-center gap-3 px-4 py-10">
          <p className="text-center text-[15px] leading-[1.4] text-t2">None of your photos say where they were taken, so there are no trips yet.</p>
          <button type="button" onClick={() => setChoosing(true)} className="text-[14.5px] font-semibold text-acc">Set home</button>
        </div>
      )
        : data.trips.length === 0 ? <p className="px-4 py-8 text-center text-[15px] leading-[1.4] text-t2">{noTrips(data.awayMiles, unit)}</p> : undefined;

  // T4: on a tablet the trips are listed beside the map, the one chosen in a card over it; a trip opens in the map's place.
  if (tablet) {
    const chosen = data?.trips.find(t => t.id === picked) ?? data?.trips[0];
    const list = (
      <>
        <RootHeader title="Trips" noGear />
        {data?.home && (
          <div className="flex items-start gap-3 px-4 pb-3">
            <p className="min-w-0 flex-1 text-[14px] leading-[1.4] text-t2">{homeNote(data.home, data.awayMiles, unit)}</p>
            <button type="button" onClick={() => setChoosing(true)} className="shrink-0 text-[14.5px] font-semibold text-acc">Set home</button>
          </div>
        )}
        {said}
        {data && data.trips.length > 0 && (
          <ul aria-label="Trips" className="flex flex-col gap-1 px-2 pb-6">
            {data.trips.map(t => (
              <li key={t.id}>
                <button type="button" aria-current={t.id === chosen?.id ? 'true' : undefined} onClick={() => { setPicked(t.id); setOpen(undefined); }}
                  aria-label={namedWith(`${t.name}, ${tripLine(t)}`, t.cover, device)} className={`flex w-full items-center gap-3 rounded-[14px] p-2 text-left ${t.id === chosen?.id ? 'bg-sel' : ''}`}>
                  <span className="relative h-14 w-14 shrink-0 overflow-hidden rounded-[12px]"><Cover photo={t.cover} /></span>
                  <span className="flex min-w-0 flex-col">
                    <span className="truncate text-[16px] font-semibold">{t.name}</span>
                    <span className="truncate text-[13px] text-t2">{tripLine(t)}</span>
                  </span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </>
    );
    const detail = trip && data ? (
      <div className="flex min-h-0 flex-1 flex-col">
        <div className="min-h-0 flex-1 overflow-y-auto"><TripView trip={trip} onBack={closeTrip} onPhoto={openPhoto} onRename={() => setNaming(true)} /></div>
        <div className="shrink-0 border-t border-sep px-4 pb-4 pt-3"><FolderFooter trip={trip} trips={data} device={device} notify={notify} /></div>
      </div>
    ) : data?.home && chosen ? (
      <div className="relative flex-1">
        <TravelMap trips={data.trips} home={data.home} fill picked={chosen.id} onOpen={setPicked} />
        <TripCard trip={chosen} trips={data} notify={notify} onOpen={() => setOpen(chosen.id)} />
      </div>
    ) : undefined;
    return (
      <LayerScreen label={trip ? trip.name : 'Trips'} onBack={trip ? closeTrip : onClose} frozen={frozen || choosing || naming}>
        <SplitView narrow list={list} detail={detail} />
        {sheets}
      </LayerScreen>
    );
  }

  return (
    <LayerScreen label={trip ? trip.name : 'Trips'} onBack={trip ? closeTrip : onClose} frozen={frozen || choosing || naming}
      footer={trip && data ? <FolderFooter trip={trip} trips={data} device={device} notify={notify} /> : undefined}>
      {trip
        ? <TripView trip={trip} onBack={closeTrip} onPhoto={openPhoto} onRename={() => setNaming(true)} />
        : <>
          <PushedHeader title="Trips" onBack={onClose} />
          <div className="mx-auto flex w-full max-w-[720px] flex-col gap-3 px-4 pb-6">
            <Segmented<'list' | 'map'> label="Show" options={[{ id: 'list', label: 'List' }, { id: 'map', label: 'Map' }]} value={view} onChange={setView} />
            {data?.home && (
              <div className="flex items-start gap-3">
                <p className="min-w-0 flex-1 text-[14px] leading-[1.4] text-t2">{homeNote(data.home, data.awayMiles, unit)}</p>
                <button type="button" onClick={() => setChoosing(true)} className="shrink-0 text-[14.5px] font-semibold text-acc">Set home</button>
              </div>
            )}
            {said}
            {data?.home && <>
              {data.trips.length > 0 && view === 'list' && (
                <ul aria-label="Trips" className="flex flex-col gap-3">
                  {data.trips.map(t => (
                    <li key={t.id}>
                      <button type="button" onClick={() => setOpen(t.id)} aria-label={namedWith(`${t.name}, ${tripLine(t)}`, t.cover, device)} className="relative block aspect-video w-full overflow-hidden rounded-[16px] text-left">
                        <Cover photo={t.cover} />
                        <span className="absolute inset-x-0 bottom-0 flex flex-col gap-0.5 bg-[linear-gradient(rgba(0,0,0,0),rgba(0,0,0,.72))] px-3.5 pb-3 pt-10 text-white">
                          <span className="text-[17px] font-semibold">{t.name}</span>
                          <span className="text-[13.5px]">{tripLine(t)}</span>
                        </span>
                      </button>
                    </li>
                  ))}
                </ul>
              )}
              {data.trips.length > 0 && view === 'map' && <TravelMap trips={data.trips} home={data.home} onOpen={setOpen} />}
            </>}
          </div>
        </>}
      {sheets}
    </LayerScreen>
  );
}

/** T4: the trip chosen, in a card over a tablet's map: its cover, name, dates and count, Open trip and Make a folder. */
function TripCard({ trip, trips, notify, onOpen }: { readonly trip: TripDto; readonly trips: TripsDto; notify: Notify; onOpen(): void }) {
  const folder = useMakeFolder(trip, trips, notify);
  return (
    <section aria-label={trip.name} className="absolute bottom-5 left-5 flex w-[360px] max-w-[calc(100%-40px)] flex-col overflow-hidden rounded-[20px] bg-sheet shadow-[0_8px_32px_rgba(0,0,0,.35)]">
      <span className="relative aspect-video w-full"><Cover photo={trip.cover} /></span>
      <div className="flex flex-col gap-3 p-4">
        <div>
          <h2 className="text-[17px] font-semibold">{trip.name}</h2>
          <p className="text-[13.5px] text-t2">{tripDates(trip.start, trip.end)} · {tripCount(trip.photos, trip.videos)}</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <button type="button" onClick={onOpen} className="h-9 rounded-full bg-acc px-4 text-[14.5px] font-semibold text-on-acc">Open trip</button>
          {folder && <button type="button" disabled={folder.disabled} onClick={folder.make} className="h-9 rounded-full bg-btn2-bg px-4 text-[14.5px] font-semibold text-btn2-fg disabled:opacity-60">{folder.label}</button>}
        </div>
      </div>
    </section>
  );
}

/** Says when a trip's folder has been made, or why it was not, once the phone has finished asking. */
function useFolderEnded(trips: TripsDto | undefined, notify: Notify) {
  const was = useRef<string | undefined>(undefined);
  const folder = trips?.folder;
  useEffect(() => {
    if (was.current === `${folder?.id}:running` && folder && folder.stage !== 'running') {
      if (folder.stage === 'ready') notify(`Created ${folder.made} on ${trips!.computer}.`, 'ok');
      else notify(folder.problem!, 'error');
    }
    was.current = folder ? `${folder.id}:${folder.stage}` : undefined;
  }, [folder, trips, notify]);
}

interface MapProps {
  readonly trips: readonly TripDto[];
  readonly home: TownDto;
  /** Fills a tablet's pane, with no corners or note, rather than a phone's 420 pixels. */
  readonly fill?: boolean;
  /** The trip chosen, its pin lit. */
  readonly picked?: string;
  onOpen(id: string): void;
}

/** 30: the trips as pins on the map, each with its count and name, and home. */
function TravelMap({ trips, home, fill, picked, onOpen }: MapProps) {
  // A label goes under its pin: from the pin's left near the map's left edge, to its right near the right edge.
  const under = (across: number) => (across < 0.25 ? 'translate(-18px, 22px)' : across > 0.75 ? 'translate(calc(-100% + 18px), 22px)' : 'translate(-50%, 22px)');
  return (
    <>
      <WorldMap label="Map" points={[home, ...trips]} padding={72} className={fill ? 'absolute inset-0' : 'relative h-[420px] rounded-[20px]'}>
        {at => {
          const homeSpot = at(home), pins = trips.map(t => ({ ...t, spot: at(t) }));
          return (
            <>
              {homeSpot && (
                <span aria-label={`Home, ${townName(home)}`} role="img" className="absolute flex -translate-x-[13px] -translate-y-1/2 items-center gap-1.5" style={homeSpot.style}>
                  <span className="grid h-[26px] w-[26px] place-items-center rounded-full bg-white text-black shadow-[0_0_0_2px_var(--bg)]"><HomeIcon /></span>
                  <span className="rounded-md bg-bg px-1.5 py-0.5 text-[12.5px] font-semibold">Home</span>
                </span>
              )}
              {/* Every label under every pin, so that one trip's name never hides another's count. */}
              {pins.map(p => p.spot && (
                <span key={p.id} aria-hidden className="pointer-events-none absolute whitespace-nowrap rounded-md bg-bg px-1.5 py-0.5 text-[12.5px] font-semibold"
                  style={{ ...p.spot.style, transform: under(p.spot.across) }}>{p.name}</span>
              ))}
              {pins.map(p => p.spot && (
                <button key={p.id} type="button" aria-label={`${p.name}, ${tripCount(p.photos, p.videos)}`} aria-pressed={fill ? p.id === picked : undefined} onClick={() => onOpen(p.id)}
                  className={`absolute grid h-9 min-w-9 -translate-x-1/2 -translate-y-1/2 place-items-center rounded-full border-2 px-2 text-[13px] font-bold tabular-nums shadow-[0_2px_8px_rgba(0,0,0,.3)] ${p.id === picked ? 'z-10 border-acc bg-white text-black' : 'border-bg bg-acc text-on-acc'}`}
                  style={p.spot.style}>
                  {p.photos.toLocaleString()}
                </button>
              ))}
            </>
          );
        }}
      </WorldMap>
      {!fill && <p className="text-[13.5px] text-t2">Each pin is a trip, with its photo count.</p>}
    </>
  );
}

/** 31: a trip: its cover, name, dates and count, and a grid of what was taken each day. */
function TripView({ trip, onBack, onPhoto, onRename }: { readonly trip: TripDto; onBack(): void; onPhoto(photo: PhotoDto, all: readonly PhotoDto[]): void; onRename(): void }) {
  const detail = useTrip(trip.id);
  return (
    <>
      <PushedHeader title={trip.name} onBack={onBack} />
      {/* A phone's column on a tablet too, until its own layout (T4). */}
      <div className="mx-auto w-full max-w-[720px]">
      <div className="px-4">
        <div className="relative aspect-[16/10] w-full overflow-hidden rounded-[20px]"><Cover photo={trip.cover} /></div>
        <h2 className="mt-4 font-title text-[28px] font-bold leading-tight">{trip.name}</h2>
        <p className="mt-1 text-[14.5px] text-t2">{tripDates(trip.start, trip.end)} · {tripCount(trip.photos, trip.videos)}</p>
        <button type="button" onClick={onRename} className="mt-2 text-[15px] font-semibold text-acc">Rename</button>
      </div>
      {detail.error !== undefined && <p role="alert" className="px-4 py-8 text-center text-[15px] text-t2">The trip could not be read: {errorOf(detail.error)}</p>}
      {detail.data ? <PicturesLoading of={trip.id} says="Loading the trip's photos…" /> : detail.error === undefined && <Loading says="Opening the trip…" />}
      {detail.data?.days.map((day, i) => (
        <section key={day.date} aria-label={dayTitle(i, day.date)} className="mt-5">
          <h3 className="px-4 pb-2 text-[15px] font-semibold">{dayTitle(i, day.date)}</h3>
          <PhotoGrid onTap={id => onPhoto(day.photos.find(p => p.id === id)!, detail.data!.days.flatMap(d => d.photos))}
            items={day.photos.map(p => ({ id: p.id, name: p.fileName, waiting: p.waiting, isVideo: p.isVideo, thumbnail: thumbnailUrl(p.id), duration: p.durationSeconds == null ? undefined : formatDuration(p.durationSeconds) }))} />
        </section>
      ))}
      </div>
    </>
  );
}

interface FooterProps {
  readonly trip: TripDto;
  readonly trips: TripsDto;
  /** What the phone is called in sentences: "iPhone", "phone", "iPad". */
  readonly device: string;
  notify: Notify;
}

/** Making a trip's folder on the computer: what its button says, whether it can be pressed, and pressing it; nothing with no computer. */
function useMakeFolder(trip: TripDto, trips: TripsDto, notify: Notify) {
  const [asking, setAsking] = useState(false);
  const gate = usePlanGate();
  if (!trips.computer) return undefined;
  const running = trips.folder?.id === trip.id && trips.folder.stage === 'running';

  async function make() {
    setAsking(true);
    try {
      await makeTripFolder(trip.id);
    } catch (e) {
      notify(errorOf(e), 'error');
    } finally {
      setAsking(false);
    }
  }

  const label = trip.folderMade ? 'Folder created' : running || asking ? 'Making the folder…' : `Make a folder on ${trips.computer}`;
  // Trip folders are part of Pro (Jamie, 2026-11-20): the free plan sees its trips, and the Pro sheet first.
  const go = () => (gate.plan?.tier === 'free' ? gate.offer('trips', () => void make()) : void make());
  return { label, made: trip.folderMade, disabled: trip.folderMade || running || asking, make: go, computer: trips.computer };
}

/** Make a folder on the computer, or why it cannot yet, with where the folder goes and that the phone keeps its photos. */
function FolderFooter({ trip, trips, device, notify }: FooterProps) {
  const folder = useMakeFolder(trip, trips, notify);
  if (!folder) return <p className="text-center text-[13px] leading-[1.4] text-t2">Pair with a computer to make this trip a folder on it: in Settings, choose Computer.</p>;
  return <div className="mx-auto flex w-full max-w-[540px] flex-col gap-2">
    <PhoneButton kind={folder.made ? 'secondary' : 'primary'} disabled={folder.disabled} onClick={folder.make}>{folder.label}</PhoneButton>
    <p className="text-center text-[13px] leading-[1.4] text-t2">{folderNote(trip, folder.computer, trips.tripsFolder, device)}</p>
  </div>;
}

interface HomeProps {
  /** None while no photo says where it was taken and the person has chosen none. */
  readonly home: TownDto | null;
  /** The person chose it, rather than Trovolve working it out. */
  readonly chosen: boolean;
  /** How far from home a trip begins, in miles. */
  readonly awayMiles: number;
  /** The unit it is said and chosen in. */
  readonly unit: DistanceUnit;
  notify: Notify;
  onClose(): void;
}

// Why a search for home found nothing: a ZIP code (in the United States) not whole yet, one that is none, or a town's name.
const noTown = (typed: string) => (/^\d{1,4}$/.test(typed) ? 'Type all 5 digits of the ZIP code.'
  : /^\d{5}(-\d{0,4})?$/.test(typed) ? 'No ZIP code like that is known. Try the name of the town.'
    : 'No town of that name is known. Try the nearest larger one.');

/**
 * Set home (Jamie, 2026-12-23): how far from home a trip begins, and home itself: any town, by its name, one of those
 * photos were taken in, or Trovolve's own choice.
 */
function HomeSheet({ home, chosen, awayMiles, unit, notify, onClose }: HomeProps) {
  const towns = useTowns(true).data;
  const [typed, setTyped] = useState('');
  const looked = typed.trim();
  const found = useTownSearch(looked).data;
  const [busy, setBusy] = useState(false);
  // Where the slider was moved to, kept once let go of; until then the distance set is said as it is, between two stops or not.
  const [stop, setStop] = useState<number>();
  const stops = awayStops(unit);
  const isHome = (t: TownDto) => chosen && t.town === home!.town && t.region === home!.region && t.country === home!.country;
  const said = awaySaid(stop === undefined ? awayMiles : stops[stop], unit);

  async function pick(town: TownDto | null) {
    setBusy(true);
    try {
      await chooseHome(town);
      onClose();
    } catch (e) {
      notify(errorOf(e), 'error');
      setBusy(false);
    }
  }
  async function keep() {
    if (stop === undefined || stops[stop] === awayMiles) return;
    try {
      await chooseAway(stops[stop]);
    } catch (e) {
      setStop(undefined);
      notify(errorOf(e), 'error');
    }
  }

  const row = (t: TownDto, detail?: string) => (
    <ListRow key={`${t.town}|${t.region}|${t.country}`} disabled={busy} onClick={() => void pick(t)} detail={detail}>
      <span className="flex items-center gap-3"><Radio on={isHome(t)} />{townName(t)}</span>
    </ListRow>
  );
  return (
    <Sheet title="Home" onClose={onClose}>
      <div className="flex flex-col gap-4 px-4 pb-3 pt-2">
        <label className="flex flex-col gap-2 rounded-cell bg-cell px-4 py-3.5">
          <span className="flex items-baseline justify-between gap-3 text-[16px]"><span>Trips begin</span><span className="font-semibold tabular-nums">{said} from home</span></span>
          <input type="range" min={0} max={stops.length - 1} step={1} value={stop ?? nearestStop(awayMiles, stops)} aria-label="How far from home trips begin" aria-valuetext={said}
            onChange={e => setStop(Number(e.target.value))} onPointerUp={() => void keep()} onKeyUp={() => void keep()} className="h-8 w-full [accent-color:var(--acc)]" />
          <span className="text-[13px] leading-[1.4] text-t2">Photos taken nearer than this count as taken at home.</span>
        </label>
        <input type="search" value={typed} onChange={e => setTyped(e.target.value)} aria-label="Find a town or ZIP code" placeholder="Find a town or ZIP code" enterKeyHint="search" autoComplete="off"
          className="h-12 rounded-cell bg-cell px-4 text-[length:var(--fs-body)] text-t1 outline-none placeholder:text-t2" />
        {looked ? (
          !found ? <p role="status" className="px-1 text-[14px] text-t2">Looking…</p>
            : found.length === 0 ? <p role="status" className="px-1 text-[14px] text-t2">{noTown(looked)}</p>
              : <ListGroup inSheet>{found.map(t => row(t, t.country))}</ListGroup>
        ) : (
          <ListGroup inSheet>
            <ListRow disabled={busy} onClick={() => void pick(null)} detail={chosen || !home ? undefined : townName(home)}>
              <span className="flex items-center gap-3"><Radio on={!chosen} />Where most photos are taken</span>
            </ListRow>
            {towns?.map(t => row(t, `${t.days.toLocaleString()} day${t.days === 1 ? '' : 's'}`))}
          </ListGroup>
        )}
      </div>
    </Sheet>
  );
}

/** Settings' Trips: where home is and how far from it trips begin, opening the sheet that sets both; nothing until the trips are known. */
export function HomeGroup({ unit, notify }: { readonly unit: DistanceUnit; notify: Notify }) {
  const trips = useTrips(true).data;
  const [open, setOpen] = useState(false);
  if (!trips) return null;
  return (
    <ListGroup header="Trips">
      <ListRow chevron detail={`${trips.home ? townName(trips.home) : 'Not set'} · ${awaySaid(trips.awayMiles, unit)}`} onClick={() => setOpen(true)}>Home</ListRow>
      {open && createPortal(<HomeSheet home={trips.home} chosen={trips.homeChosen} awayMiles={trips.awayMiles} unit={unit} notify={notify} onClose={() => setOpen(false)} />, document.body)}
    </ListGroup>
  );
}

/** Rename: the trip's name as the person wants it, which names its folder on the computer too, or Trovolve's own again. */
function NameSheet({ trip, notify, onClose }: { readonly trip: TripDto; notify: Notify; onClose(): void }) {
  const [busy, setBusy] = useState(false);
  const field = useRef<HTMLInputElement>(null);

  async function save(name: string | null) {
    setBusy(true);
    try {
      await renameTrip(trip.id, name);
      onClose();
    } catch (e) {
      notify(errorOf(e), 'error');
      setBusy(false);
    }
  }

  return (
    <Sheet title="Rename trip" onClose={onClose}>
      <form className="flex flex-col gap-3 px-4 pb-3 pt-2" onSubmit={e => { e.preventDefault(); void save(field.current!.value); }}>
        <label className="flex flex-col gap-1.5 text-[14px] text-t2">
          Name
          {/* The field the person came for, so it takes the keyboard at once. */}
          {/* eslint-disable-next-line jsx-a11y/no-autofocus */}
          <input ref={field} autoFocus defaultValue={trip.name} maxLength={60} enterKeyHint="done"
            className="h-12 rounded-cell bg-cell px-4 text-[length:var(--fs-body)] text-t1 outline-none" />
        </label>
        <p className="text-[13px] leading-[1.4] text-t2">Its folder on the computer takes the name too, with the month before it.</p>
        <PhoneButton disabled={busy} onClick={() => void save(field.current!.value)}>Save</PhoneButton>
        {trip.name !== trip.suggested && (
          <PhoneButton kind="text" disabled={busy} onClick={() => void save(null)}>Use Trovolve’s name: {trip.suggested}</PhoneButton>
        )}
      </form>
    </Sheet>
  );
}
