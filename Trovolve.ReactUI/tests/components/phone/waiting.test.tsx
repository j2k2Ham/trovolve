import { act, fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import React from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { BackupScreen } from '../../../components/phone/Backup';
import { CategoryGrid } from '../../../components/phone/Categories';
import { CleanUpScreen } from '../../../components/phone/CleanUp';
import { CompareFiles } from '../../../components/phone/CompareFiles';
import { FixesScreen } from '../../../components/phone/Fixes';
import { LibraryScreen } from '../../../components/phone/Library';
import { OrganizeScreen } from '../../../components/phone/Organize';
import { SearchScreen } from '../../../components/phone/Search';
import { SwipePanel, SwipeSession, SwipeSummary, type SwipeDecisions } from '../../../components/phone/Swipe';
import { TripsCard, TripsScreen, TripsTile } from '../../../components/phone/Trips';
import { useCleanUp } from '../../../lib/cleanup';
import type { Library } from '../../../lib/library';
import type { Platform } from '../../../lib/phone';
import { useOrganize } from '../../../lib/phoneOrganize';
import type { DuplicateGroupDto, GroupMode, OrganizeFileDto, ScanStatusDto, TripDto, TripsDto, WaitingPicturesDto } from '../../../types';
import { backupState, organizeFile, organizePlace, plan, swipeCard, swipeState } from '../../fixtures';
import { frame, gate, inFrame } from './frame';
import { group, groupsPage, photo } from './groups';

const api = vi.hoisted(() => ({
  useGroupsThrough: vi.fn(), useGroups: vi.fn(), useCategories: vi.fn(), useCategoryPhotos: vi.fn(), useSearch: vi.fn(), usePhotoAccess: vi.fn(), usePhotoDetails: vi.fn(),
  useTrips: vi.fn(), useTrip: vi.fn(), useTowns: vi.fn(), useTownSearch: vi.fn(), useFixes: vi.fn(), useVault: vi.fn(), useLocations: vi.fn(), useLocationDetails: vi.fn(),
  useOrganizeBatches: vi.fn(), planOrganize: vi.fn(), decideSwipe: vi.fn(),
}));
vi.mock('../../../lib/apiClient', async importOriginal => ({ ...(await importOriginal<typeof import('../../../lib/apiClient')>()), ...api }));

const ROOT = '/Photo Library';
const HEIF = "This HEIF photo can't be read on this iPhone", HDR = "This HDR photo can't be read on this iPhone", TIFF = "This TIFF picture can't be read on this phone";

/** What the library holds: a photo from a camera that nothing here reads, and one that is read. */
const CAMERA = organizeFile({ id: 'c', name: 'DSC1.HIF', folder: ROOT, place: 0, date: '2023-05-01T10:00:00', waiting: 'camera' });
const PLAIN = organizeFile({ id: 'p', name: 'IMG_1.JPG', folder: ROOT, place: 0, date: '2023-05-02T10:00:00', waiting: null });
const library = (files: OrganizeFileDto[] = [CAMERA, PLAIN]): Library => ({ root: ROOT, files, listing: { root: ROOT, fromScan: true, places: [organizePlace()], files } });

/** The pictures asked for, by the end of their addresses. */
const asked = (within: ParentNode = document) => [...within.querySelectorAll('img')].map(i => i.getAttribute('src')!).filter(s => /thumbnail|image/.test(s)).map(s => s.split('/').slice(-2).join('/'));

beforeEach(() => {
  for (const mock of Object.values(api)) mock.mockReset().mockReturnValue({ data: undefined });
  api.usePhotoAccess.mockReturnValue({ data: { level: 'full' } });
  api.useOrganizeBatches.mockReturnValue({ data: [] });
  api.planOrganize.mockResolvedValue({ destination: `${ROOT}/Anaconda`, exists: false, items: [], clashes: [], taken: {}, companions: 0 });
});

describe('Clean up, of the pictures a phone or tablet never reads', () => {
  const status = (waiting: WaitingPicturesDto[]): ScanStatusDto => ({ instanceId: 's', completed: '2026-12-28T10:00:00Z', totalPhotos: 90, picturesToReadAgain: 0, videosToReadAgain: 0, readsAs: '6 ImageIO', waiting, onlyWaiting: false });

  function CleanUp({ status, tablet, groups = [] }: { readonly status?: ScanStatusDto; readonly tablet: boolean; readonly groups?: DuplicateGroupDto[] }) {
    api.useGroupsThrough.mockImplementation((mode: GroupMode) => ({ data: groupsPage(mode, mode === 'duplicates' ? groups : []) }));
    api.useGroups.mockImplementation((mode: GroupMode) => ({ data: groupsPage(mode, mode === 'duplicates' ? groups : []) }));
    api.useCategories.mockReturnValue({ data: { categories: [{ category: 'duplicates', count: groups.length, bytes: 1024 }], unmeasured: 0, storageTotal: null, storageFree: null } });
    return <CleanUpScreen cleanUp={useCleanUp(tablet)} root={ROOT} status={status} notify={vi.fn()} onScanAgain={vi.fn()} library={{ files: [] }} onSwipe={vi.fn()} />;
  }

  it.each<[Platform, boolean, string]>([['ios', false, 'iPhone'], ['ios', true, 'iPad'], ['android', false, 'phone'], ['android', true, 'tablet']])(
    'on %s (tablet %s) says how many there are of each kind, TIFF last, with nothing to press, on its first screen and over each list', async (platform, tablet, device) => {
      inFrame(<CleanUp tablet={tablet} status={status([{ reason: 'camera', count: 12, needs: null }, { reason: 'hdr', count: 1, needs: null }, { reason: 'tiff', count: 2, needs: null }])} />, frame(platform, { tablet, form: tablet ? 'tablet' : 'phone' }));
      const said = () => screen.getByRole('region', { name: "Can't be read here" });
      const lines = [
        `12 photos from a camera can't be read on this ${device}. Exact copies of them are still found.`,
        `1 HDR photo can't be read on this ${device}. Exact copies of it are still found.`,
        `2 TIFF pictures can't be read on this ${device}. Exact copies of them are still found.`,
      ];
      expect([...said().querySelectorAll('p')].map(p => p.textContent)).toEqual(lines);
      expect(within(said()).queryByRole('button')).not.toBeInTheDocument();
      await userEvent.click(within(screen.getByRole('region', { name: 'Find' })).getByRole('button', { name: /^Similar shots/ }));
      expect(screen.getAllByRole('heading', { level: 1, name: 'Similar shots' })).not.toHaveLength(0);
      expect([...said().querySelectorAll('p')].map(p => p.textContent)).toEqual(lines);
    });

  it('says nothing of them while there are none, nor before the service has said', () => {
    const { again } = inFrame(<CleanUp tablet={false} status={status([])} />);
    expect(screen.queryByRole('region', { name: "Can't be read here" })).not.toBeInTheDocument();
    again(<CleanUp tablet={false} />);
    expect(screen.queryByRole('region', { name: "Can't be read here" })).not.toBeInTheDocument();
  });

  it('shows exact copies of one with the placeholder: in the list, in the review and full screen, never asking for the picture', async () => {
    const copies = group(photo('DSC1.HIF', { waiting: 'hdr' }), [photo('DSC1 (1).HIF', { waiting: 'hdr' })], 'identical');
    inFrame(<CleanUp tablet={false} groups={[copies]} />);
    await userEvent.click(within(screen.getByRole('region', { name: 'Find' })).getByRole('button', { name: /^Duplicates/ }));
    expect(asked()).toEqual([]);
    await userEvent.click(within(screen.getByRole('list', { name: 'Groups' })).getByRole('button'));
    await userEvent.click(screen.getByRole('button', { name: `See DSC1.HIF full screen. ${HDR}` }));
    await userEvent.click(within(screen.getByRole('dialog', { name: 'DSC1.HIF, full screen' })).getByRole('button', { name: `Show the copy. ${HDR}` }));
    expect(within(screen.getByRole('dialog', { name: 'DSC1 (1).HIF, full screen' })).getByRole('button', { name: `Show the original. ${HDR}` })).toBeInTheDocument();
    expect(asked()).toEqual([]);
  });

  it("shows it in a category's grid, and beside another file", () => {
    api.useCategoryPhotos.mockReturnValue({ data: [photo('WA1.TIF', { waiting: 'tiff' })] });
    const { unmount } = inFrame(<CategoryGrid category="messaging" title="Messaging apps" notify={vi.fn()} onBack={vi.fn()} />, frame('android'));
    expect(screen.getByRole('button', { name: `WA1.TIF: to delete. ${TIFF}` })).toHaveTextContent(TIFF);
    unmount();
    inFrame(<CompareFiles shown={{ photo: photo('WA1.TIF', { waiting: 'tiff' }), label: 'This shot' }} other={{ photo: photo('IMG_2.JPG'), label: 'Kept' }} onStep={vi.fn()} notify={vi.fn()} onClose={vi.fn()} />, frame('android'));
    expect(screen.getByRole('button', { name: `Show kept. ${TIFF}` })).toBeInTheDocument();
    expect(asked()).toEqual([]);
  });
});

describe('Library, of a picture that cannot be read here', () => {
  const show = () => inFrame(<LibraryScreen library={library()} selecting={false} onSelecting={vi.fn()} filter="all" onFilter={vi.fn()} notify={vi.fn()} onSend={vi.fn()} />);

  it('shows the placeholder in its grid and in the viewer, and in Share photo, asking for the others only', async () => {
    show();
    const tile = screen.getByRole('button', { name: `DSC1.HIF. ${HEIF}` });
    expect(tile).toHaveTextContent(HEIF);
    expect(asked()).toEqual(['p/thumbnail']);
    await userEvent.click(tile);
    const viewer = screen.getByRole('dialog', { name: 'DSC1.HIF' });
    expect(within(viewer).getByRole('img', { name: `DSC1.HIF. ${HEIF}` })).toBeInTheDocument();
    // The first tap opened it; the buttons answer once a second tap would be too late to be part of it.
    await act(() => new Promise(done => { setTimeout(done, 400); }));
    await userEvent.click(within(viewer).getByRole('button', { name: 'Share' }));
    expect(screen.getByRole('dialog', { name: 'Share photo' })).toHaveTextContent(HEIF);
    expect(asked()).toEqual(['p/thumbnail']);
  });

  it('shows it in the menu a long press opens', async () => {
    vi.useFakeTimers();
    try {
      show();
      fireEvent.pointerDown(screen.getByRole('button', { name: `DSC1.HIF. ${HEIF}` }), { pointerId: 1, clientX: 10, clientY: 10, pointerType: 'touch' });
      act(() => { vi.advanceTimersByTime(2100); });
      expect(screen.getByRole('dialog', { name: 'DSC1.HIF' })).toHaveTextContent(HEIF);
    } finally { vi.useRealTimers(); }
  });

  it('shows it among the matches of a search', async () => {
    api.useSearch.mockImplementation((q: string) => ({ data: q ? { parts: [], photos: [photo('DSC1.HIF', { waiting: 'camera' })], total: 1, videos: 0, proNeeded: false } : undefined }));
    inFrame(<SearchScreen files={[]} onOpen={vi.fn()} notify={vi.fn()} onClose={vi.fn()} />);
    await userEvent.type(screen.getByRole('searchbox', { name: 'Search photos' }), 'Butte{Enter}');
    expect(screen.getByRole('button', { name: `DSC1.HIF. ${HEIF}` })).toHaveTextContent(HEIF);
    expect(asked()).toEqual([]);
  });
});

describe('Trips, Needs fixing and Backup, of a picture that cannot be read here', () => {
  const cover = photo('DSC1.HIF', { waiting: 'camera' });
  const trip: TripDto = { id: 't', name: 'Butte', folder: '2026-07 Butte', start: '2026-07-18', end: '2026-07-21', photos: 12, videos: 0, latitude: 46, longitude: -112, cover, folderMade: false, suggested: 'Butte' };
  const home = { town: 'Bozeman', region: 'Montana', country: 'US', latitude: 45.68, longitude: -111.04, days: 0 };
  const trips: TripsDto = { home, homeChosen: false, awayMiles: 30, trips: [trip], computer: null, tripsFolder: null, folder: null };

  it("shows it as a trip's cover and among the trip's days", async () => {
    api.useTrips.mockReturnValue({ data: trips });
    api.useTrip.mockImplementation((id?: string) => ({ data: id ? { trip, days: [{ date: '2026-07-18', photos: [cover] }] } : undefined }));
    api.useTowns.mockReturnValue({ data: [] });
    const { unmount } = inFrame(<><TripsTile trips={trips} onOpen={vi.fn()} /><TripsCard trips={trips} onOpen={vi.fn()} /></>);
    expect(screen.getByRole('button', { name: `Trips, 1 trip · Butte last. ${HEIF}` })).toHaveTextContent(HEIF);
    unmount();
    inFrame(<TripsScreen files={[]} unit="miles" onOpen={vi.fn()} notify={vi.fn()} onClose={vi.fn()} />);
    await userEvent.click(screen.getByRole('button', { name: `Butte, Jul 18 – 21, 2026 · 12 photos. ${HEIF}` }));
    expect(screen.getByRole('button', { name: `DSC1.HIF. ${HEIF}` })).toBeInTheDocument();
    expect(asked()).toEqual([]);
  });

  it('shows it among the photos a fix is for, and among those being backed up', () => {
    const none = { count: 0, photos: [], date: null, place: null, placeCount: 0, undo: 0 };
    api.useFixes.mockReturnValue({ data: { total: 1, dates: { ...none, count: 1, date: '2000-01-01', photos: [cover] }, places: none, names: null } });
    const { unmount } = inFrame(<FixesScreen notify={vi.fn()} onClose={vi.fn()} />);
    expect(screen.getByRole('region', { name: 'Camera clock not set' })).toHaveTextContent(HEIF);
    unmount();
    inFrame(<BackupScreen state={backupState({ stage: 'running', done: 1, total: 2, strip: [{ id: 'c', done: true, waiting: 'camera' }, { id: 'p', done: false, waiting: null }] })} notify={vi.fn()} onChoose={vi.fn()} onPair={vi.fn()} />);
    expect(screen.getByRole('list', { name: 'Being backed up' })).toHaveTextContent(HEIF);
    expect(asked()).toEqual(['p/thumbnail']);
  });
});

describe('Organize, of a picture that cannot be read here', () => {
  it("shows it beside a suggestion, in the suggestion's preview, and as either of two files that share a name", async () => {
    const there = { id: 'x', name: 'DSC1.HIF', sizeBytes: 1024, date: '2023-05-01T10:00:00', width: 1, height: 1, isVideo: false, identical: false, waiting: 'camera' };
    api.planOrganize.mockImplementation(async () => ({
      destination: `${ROOT}/Anaconda`, exists: true, items: ['c', 'p'].map(id => ({ id, folder: `${ROOT}/Anaconda/2023` })), companions: 0, clashes: [{ id: 'c', existing: [there], nextFree: 'DSC1 (1).HIF' }], taken: { [`${ROOT}/Anaconda/2023`]: ['DSC1.HIF'] },
    }));
    const lib = library();
    function Holder() {
      return <OrganizeScreen organize={useOrganize(lib.listing, 'ios', false, 'miles')} library={lib} made={[]} onMade={vi.fn()} onNoLocation={vi.fn()} notify={vi.fn()} />;
    }
    inFrame(<Holder />);
    const row = within(screen.getByRole('list', { name: 'Suggestions' })).getByRole('button');
    expect(row).toHaveTextContent(HEIF);
    await userEvent.click(row);
    expect(screen.getByRole('button', { name: `DSC1.HIF. ${HEIF}` })).toHaveTextContent(HEIF);
    await userEvent.click(await screen.findByRole('button', { name: 'Review each name' }));
    expect(screen.getByRole('dialog', { name: 'Name taken' }).querySelectorAll('.waiting-still')).toHaveLength(2);
    expect(asked().filter(a => !a.startsWith('p/'))).toEqual([]);
  });
});

describe('Swipe to clean, of a picture that cannot be read here', () => {
  const decisions: SwipeDecisions = { saving: false, decide: async () => true, settled: async () => {} };

  it('shows it on the card, among the next and among those marked, and never fetches it ahead', async () => {
    const onlyCamera = library([CAMERA]);
    const { unmount } = inFrame(<SwipePanel state={swipeState({ set: [swipeCard('c')] })} library={onlyCamera} onOpen={vi.fn()} />);
    expect(screen.getByRole('region', { name: 'Swipe to clean' })).toHaveTextContent(HEIF);
    unmount();
    const session = inFrame(<SwipeSession state={swipeState({ set: [swipeCard('c')] })} decisions={decisions} library={onlyCamera} notify={vi.fn()} onClose={vi.fn()} onDone={vi.fn()} />);
    expect(screen.getByRole('img', { name: `DSC1.HIF, May 1, 2023. ${HEIF}` })).toHaveTextContent(HEIF);
    session.unmount();
    const ahead = inFrame(<SwipeSession state={swipeState({ set: [swipeCard('p'), swipeCard('c')] })} decisions={decisions} library={library()} notify={vi.fn()} onClose={vi.fn()} onDone={vi.fn()} />);
    await userEvent.click(screen.getByRole('button', { name: 'Keep' }));
    await waitFor(() => expect(asked().filter(a => !a.startsWith('p/'))).toEqual([]));
    ahead.unmount();
    inFrame(<SwipeSummary state={swipeState({ set: [swipeCard('c', { delete: true })] })} settled={async () => {}} library={onlyCamera} notify={vi.fn()} onClose={vi.fn()} onShare={vi.fn()} />, frame(), gate({ plan: plan() }));
    expect(screen.getByRole('button', { name: `DSC1.HIF: marked to delete. ${HEIF}` })).toBeInTheDocument();
    expect(asked()).toEqual([]);
  });
});
