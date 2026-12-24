import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import React from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { HomeGroup, TripsCard, TripsScreen, TripsTile } from '../../../components/phone/Trips';
import type { DistanceUnit } from '../../../lib/distance';
import type { Platform } from '../../../lib/phone';
import type { PhotoDto, TownDto, TripDetailDto, TripDto, TripsDto } from '../../../types';
import { organizeFile, photo, plan } from '../../fixtures';
import { deferred } from '../../deferred';
import { frame, gate, inFrame } from './frame';

const api = vi.hoisted(() => ({ useTrips: vi.fn(), useTrip: vi.fn(), useTowns: vi.fn(), useTownSearch: vi.fn(), chooseAway: vi.fn(), chooseHome: vi.fn(), makeTripFolder: vi.fn(), renameTrip: vi.fn() }));
const library = vi.hoisted(() => ({ loadMapLibrary: vi.fn() }));
vi.mock('../../../lib/mapLibrary', () => library);
vi.mock('../../../lib/apiClient', async importOriginal => ({ ...(await importOriginal<typeof import('../../../lib/apiClient')>()), ...api }));

const ROOT = '/Photo Library';
const home: TownDto = { town: 'Bozeman', region: 'Montana', country: 'US', latitude: 45.68, longitude: -111.04, days: 0 };
const pic = (id: string, fileName: string, more: Partial<PhotoDto> = {}) => photo({ id, fileName, sourcePath: `${ROOT}/${fileName}`, ...more });
const trip = (more: Partial<TripDto> = {}): TripDto => ({
  id: 'gla', name: 'Glacier National Park', folder: '2026-07 Glacier National Park', start: '2026-07-18', end: '2026-07-21', photos: 512, videos: 2,
  latitude: 48.68, longitude: -113.8, cover: pic('c1', 'IMG_1.HEIC'), folderMade: false, suggested: 'Glacier National Park', ...more,
});
const yellowstone = trip({ id: 'yel', name: 'Yellowstone', folder: '2026-08 Yellowstone', start: '2026-08-09', end: '2026-08-12', photos: 388, videos: 0, latitude: 44.43, longitude: -110.59, cover: pic('v1', 'CLIP.MOV', { isVideo: true }) });
const trips = (more: Partial<TripsDto> = {}): TripsDto => ({
  home, homeChosen: false, awayMiles: 30, trips: [yellowstone, trip()], computer: 'Studio iMac', tripsFolder: 'Pictures/Trovolve', folder: null, ...more,
});
const detail: TripDetailDto = {
  trip: trip(),
  days: [
    { date: '2026-07-18', photos: [pic('p1', 'IMG_1.HEIC'), pic('p2', 'IMG_2.MOV', { isVideo: true, durationSeconds: 42 })] },
    { date: '2026-07-19', photos: [pic('p3', 'IMG_3.HEIC', { sourcePath: '/elsewhere/IMG_3.HEIC' })] },
  ],
};
const files = [organizeFile({ id: 'f1', name: 'IMG_1.HEIC', folder: ROOT })];

let answer: { data?: TripsDto; error?: unknown };
beforeEach(() => {
  library.loadMapLibrary.mockReset().mockReturnValue(new Promise(() => {}));
  answer = { data: trips() };
  api.useTrips.mockReset().mockImplementation(() => answer);
  api.useTrip.mockReset().mockImplementation((id?: string) => (id ? { data: detail } : { data: undefined }));
  api.useTowns.mockReset().mockReturnValue({ data: [{ ...home, days: 120 }, { ...home, town: 'Butte', days: 12 }, { ...home, town: 'Anaconda', days: 1 }] });
  api.useTownSearch.mockReset().mockReturnValue({ data: undefined });
  api.chooseAway.mockReset().mockResolvedValue(undefined);
  api.chooseHome.mockReset().mockResolvedValue(undefined);
  api.makeTripFolder.mockReset().mockResolvedValue(undefined);
  api.renameTrip.mockReset().mockResolvedValue(undefined);
  planGate = gate();
});

let planGate = gate();

function show(platform: Platform = 'ios', more: { frozen?: boolean; tablet?: boolean; unit?: DistanceUnit } = {}) {
  const onOpen = vi.fn(), notify = vi.fn(), onClose = vi.fn();
  const ui = (frozen = more.frozen) => <TripsScreen files={files} unit={more.unit ?? 'miles'} frozen={frozen} onOpen={onOpen} notify={notify} onClose={onClose} />;
  const view = inFrame(ui(), frame(platform, { tablet: more.tablet }), planGate);
  return { onOpen, notify, onClose, again: (frozen?: boolean) => view.again(ui(frozen)), layer: () => screen.getByRole('dialog') };
}

describe('Library\'s Trips tile', () => {
  it('says how many trips there are, with the latest\'s cover, or that it is still finding them, and opens Trips', async () => {
    const onOpen = vi.fn();
    const { again } = inFrame(<TripsTile trips={undefined} onOpen={onOpen} />);
    expect(screen.getByRole('button', { name: 'Trips, Finding trips…' })).toBeInTheDocument();
    again(<TripsTile trips={trips({ trips: [] })} onOpen={onOpen} />);
    expect(screen.getByRole('button', { name: 'Trips, No trips yet' })).toBeInTheDocument();
    again(<TripsTile trips={trips({ trips: [trip()] })} onOpen={onOpen} />);
    expect(screen.getByRole('button', { name: 'Trips, 1 trip' }).querySelector('img')).toHaveAttribute('src', expect.stringContaining('/photos/c1/thumbnail'));
    again(<TripsTile trips={trips()} onOpen={onOpen} />);
    await userEvent.click(screen.getByRole('button', { name: 'Trips, 2 trips' }));
    expect(onOpen).toHaveBeenCalledOnce();
  });
});

describe('Trips (29–31)', () => {
  it('lists the trips, the latest first, with home and how they were found, and closes', async () => {
    const { layer, onClose } = show();
    expect(layer()).toHaveAccessibleName('Trips');
    expect(layer()).toHaveTextContent('Grouped by place and date from photos taken more than 30 miles from home in Bozeman, Montana.');
    const list = within(layer()).getByRole('list', { name: 'Trips' });
    expect(within(list).getAllByRole('button').map(b => b.getAttribute('aria-label'))).toEqual([
      'Yellowstone, Aug 9 – 12, 2026 · 388 photos', 'Glacier National Park, Jul 18 – 21, 2026 · 510 photos and 2 videos',
    ]);
    await userEvent.click(within(layer()).getByRole('button', { name: 'Back' }));
    expect(onClose).toHaveBeenCalledOnce();
  });

  it('says so while finding them, when they could not be found, when no photo has a place, with Set home all the same, and when there are none', async () => {
    answer = { data: undefined };
    const { again, layer } = show();
    expect(layer()).toHaveTextContent('Finding your trips…');
    answer = { error: new Error('The library could not be read.') };
    again();
    expect(within(layer()).getByRole('alert')).toHaveTextContent('Trips could not be found: The library could not be read.');
    answer = { error: 'gone' };
    again();
    expect(within(layer()).getByRole('alert')).toHaveTextContent('Trips could not be found: gone');
    answer = { data: trips({ home: null, trips: [] }) };
    again();
    expect(layer()).toHaveTextContent('None of your photos say where they were taken, so there are no trips yet.');
    await userEvent.click(within(layer()).getByRole('button', { name: 'Set home' }));
    expect(screen.getByRole('dialog', { name: 'Home' })).toBeInTheDocument();
    fireEvent.keyDown(screen.getByRole('dialog', { name: 'Home' }), { key: 'Escape' });
    answer = { data: trips({ trips: [] }) };
    again();
    expect(layer()).toHaveTextContent('No trips yet. A trip is at least 10 photos and videos taken more than 30 miles from home');
  });

  it('shows the trips as pins on the map, with home, and a pin opens its trip', async () => {
    const { layer } = show('android');
    await userEvent.click(within(layer()).getByRole('radio', { name: 'Map' }));
    const map = within(layer()).getByRole('group', { name: 'Map' });
    expect(within(map).getByRole('img', { name: 'Home, Bozeman, Montana' })).toBeInTheDocument();
    expect(layer()).toHaveTextContent('Each pin is a trip, with its photo count.');
    await userEvent.click(within(map).getByRole('button', { name: 'Glacier National Park, 510 photos and 2 videos' }));
    expect(layer()).toHaveAccessibleName('Glacier National Park');
  });

  it('keeps each name inside the map: from its pin\'s left at the left edge, to its right at the right, and otherwise in the middle', async () => {
    answer = { data: trips({ home: { ...home, latitude: 40, longitude: -100 }, trips: [trip({ id: 'w', name: 'West', latitude: 40, longitude: -120 }), trip({ id: 'm', name: 'Middle', latitude: 40, longitude: -100 }), trip({ id: 'e', name: 'East', latitude: 40, longitude: -80 })] }) };
    const { layer } = show('ios');
    await userEvent.click(within(layer()).getByRole('radio', { name: 'Map' }));
    const map = within(within(layer()).getByRole('group', { name: 'Map' }));
    expect(['West', 'Middle', 'East'].map(name => map.getByText(name).style.transform)).toEqual(['translate(-18px, 22px)', 'translate(-50%, 22px)', 'translate(calc(-100% + 18px), 22px)']);
  });

  it('leaves out of the map what is out of sight there, home too', async () => {
    // A map looking at the Gulf of Guinea, far from every trip.
    const gone = {
      on: () => {}, remove: () => {}, jumpTo: () => {}, getZoom: () => 5, getCenter: () => ({ lat: 0, lng: 0 }), getCanvasContainer: () => document.body.appendChild(document.createElement('div')),
      touchZoomRotate: { disableRotation: () => {} }, keyboard: { disableRotation: () => {} },
    };
    library.loadMapLibrary.mockResolvedValueOnce({ Map: function Map() { return gone; } });
    const { layer } = show('ios');
    await userEvent.click(within(layer()).getByRole('radio', { name: 'Map' }));
    await waitFor(() => expect(within(layer()).getByRole('group', { name: 'Map' })).toHaveAttribute('data-map', 'drawn'));
    expect(screen.queryByRole('img', { name: /^Home/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^Glacier National Park,/ })).not.toBeInTheDocument();
  });

  it('opens a trip with its cover, dates and each day\'s grid; a photo the library holds opens, and Back goes back to the list', async () => {
    const { layer, onOpen, notify } = show();
    await userEvent.click(within(layer()).getByRole('button', { name: /^Glacier National Park/ }));
    expect(layer()).toHaveTextContent('Jul 18 – 21, 2026 · 510 photos and 2 videos');
    const first = within(layer()).getByRole('region', { name: 'Day 1 · Jul 18' });
    expect(within(first).getByText('0:42')).toBeInTheDocument();
    await userEvent.click(within(first).getByRole('button', { name: 'IMG_1.HEIC' }));
    // With the whole trip's, in their order, less what Library has not read, which a swipe goes through.
    expect(onOpen).toHaveBeenCalledWith(files[0], [files[0]]);
    await userEvent.click(within(within(layer()).getByRole('region', { name: 'Day 2 · Jul 19' })).getByRole('button', { name: 'IMG_3.HEIC' }));
    expect(notify).toHaveBeenCalledWith('Trovolve is still reading IMG_3.HEIC. Try again in a moment.', 'info');
    // Escape takes the trip away first, then Trips.
    fireEvent.keyDown(window, { key: 'Escape' });
    expect(layer()).toHaveAccessibleName('Trips');
  });

  it('says it is opening a trip until its days are in', async () => {
    api.useTrip.mockReturnValue({ data: undefined });
    const { layer } = show();
    await userEvent.click(within(layer()).getByRole('button', { name: /^Yellowstone/ }));
    expect(within(layer()).getByRole('status')).toHaveTextContent('Opening the trip…');
  });

  it('says when a trip could not be read', async () => {
    api.useTrip.mockReturnValue({ error: new Error('Gone.') });
    const { layer } = show();
    await userEvent.click(within(layer()).getByRole('button', { name: /^Yellowstone/ }));
    expect(within(layer()).getByRole('alert')).toHaveTextContent('The trip could not be read: Gone.');
  });

  it('ignores Escape while the viewer is over it, and closes on it after', () => {
    const { again, onClose } = show('ios', { frozen: true });
    fireEvent.keyDown(window, { key: 'Escape' });
    expect(onClose).not.toHaveBeenCalled();
    again(false);
    fireEvent.keyDown(window, { key: 'Escape' });
    expect(onClose).toHaveBeenCalledOnce();
  });
});

describe('Make a folder on the computer', () => {
  async function opened(platform: Platform = 'ios', tablet = false) {
    const shown = show(platform, { tablet });
    // On a tablet a trip is chosen in the list, then opened from its card over the map.
    await userEvent.click(within(within(shown.layer()).getByRole('list', { name: 'Trips' })).getByRole('button', { name: /^Glacier National Park/ }));
    if (tablet) await userEvent.click(within(shown.layer()).getByRole('button', { name: 'Open trip' }));
    return shown;
  }

  it('on the free plan opens the Pro sheet first, as trip folders are part of Pro, and makes the folder once Pro is bought', async () => {
    planGate = gate({ plan: plan() });
    const { layer } = await opened();
    await userEvent.click(within(layer()).getByRole('button', { name: 'Make a folder on Studio iMac' }));
    expect(planGate.offer).toHaveBeenCalledExactlyOnceWith('trips', expect.any(Function));
    expect(api.makeTripFolder).not.toHaveBeenCalled();
    (vi.mocked(planGate.offer).mock.calls[0][1] as () => void)();
    expect(api.makeTripFolder).toHaveBeenCalledWith('gla');
  });

  it('makes the folder, says it is being made, and says where once it is; then shows Folder created', async () => {
    const { layer, notify, again } = await opened();
    expect(layer()).toHaveTextContent('Puts this trip’s copies in Pictures/Trovolve/2026-07 Glacier National Park. Nothing changes on this iPhone.');
    const asked = deferred<void>();
    api.makeTripFolder.mockReturnValue(asked.promise);
    await userEvent.click(within(layer()).getByRole('button', { name: 'Make a folder on Studio iMac' }));
    expect(api.makeTripFolder).toHaveBeenCalledWith('gla');
    expect(within(layer()).getByRole('button', { name: 'Making the folder…' })).toBeDisabled();
    asked.resolve();
    answer = { data: trips({ folder: { id: 'gla', stage: 'running', problem: null, made: null } }) };
    again();
    expect(await within(layer()).findByRole('button', { name: 'Making the folder…' })).toBeDisabled();
    answer = { data: trips({ trips: [yellowstone, trip({ folderMade: true })], folder: { id: 'gla', stage: 'ready', problem: null, made: 'Pictures/Trovolve/2026-07 Glacier National Park' } }) };
    again();
    expect(notify).toHaveBeenCalledWith('Created Pictures/Trovolve/2026-07 Glacier National Park on Studio iMac.', 'ok');
    expect(within(layer()).getByRole('button', { name: 'Folder created' })).toBeDisabled();
    // Said once.
    again();
    expect(notify).toHaveBeenCalledOnce();
  });

  it('says why the computer did not make it, and why it could not be asked', async () => {
    const { layer, notify, again } = await opened('android', true);
    expect(layer()).toHaveTextContent('Nothing changes on this tablet.');
    answer = { data: trips({ folder: { id: 'gla', stage: 'running', problem: null, made: null } }) };
    again();
    answer = { data: trips({ folder: { id: 'gla', stage: 'failed', problem: 'The disk is full.', made: null } }) };
    again();
    expect(notify).toHaveBeenCalledWith('The disk is full.', 'error');
    api.makeTripFolder.mockRejectedValue(new Error('A backup to Studio iMac is running. Make the folder once it ends.'));
    await userEvent.click(within(layer()).getByRole('button', { name: 'Make a folder on Studio iMac' }));
    expect(notify).toHaveBeenLastCalledWith('A backup to Studio iMac is running. Make the folder once it ends.', 'error');
    expect(within(layer()).getByRole('button', { name: 'Make a folder on Studio iMac' })).toBeEnabled();
  });

  it('with no computer, says to pair one; before the computer has said where, names the folder', async () => {
    answer = { data: trips({ computer: null }) };
    const { layer, again } = await opened();
    expect(within(layer()).queryByRole('button', { name: /Make a folder/ })).not.toBeInTheDocument();
    expect(layer()).toHaveTextContent('Pair with a computer to make this trip a folder on it: in Settings, choose Computer.');
    answer = { data: trips({ tripsFolder: null }) };
    again();
    expect(layer()).toHaveTextContent('Puts this trip’s copies in a folder named 2026-07 Glacier National Park on Studio iMac.');
  });
});

describe('Home', () => {
  it('Set home lists the towns with their days, and one chosen becomes home', async () => {
    const { layer } = show();
    await userEvent.click(within(layer()).getByRole('button', { name: 'Set home' }));
    const sheet = screen.getByRole('dialog', { name: 'Home' });
    expect(sheet).toHaveTextContent('Trips begin30 miles from home');
    expect(within(sheet).getByRole('button', { name: /^Where most photos are taken/ })).toHaveTextContent('Bozeman, Montana');
    expect(within(sheet).getByRole('button', { name: /^Butte, Montana/ })).toHaveTextContent('12 days');
    expect(within(sheet).getByRole('button', { name: /^Anaconda, Montana/ })).toHaveTextContent('1 day');
    await userEvent.click(within(sheet).getByRole('button', { name: /^Butte, Montana/ }));
    expect(api.chooseHome).toHaveBeenCalledWith(expect.objectContaining({ town: 'Butte' }));
    expect(screen.queryByRole('dialog', { name: 'Home' })).not.toBeInTheDocument();
  });

  it('a home chosen is marked, Trovolve\'s own can be had again, and a failure is said', async () => {
    answer = { data: trips({ homeChosen: true, home: { ...home, town: 'Butte' } }) };
    api.useTowns.mockReturnValue({ data: undefined });
    const { layer, notify } = show();
    await userEvent.click(within(layer()).getByRole('button', { name: 'Set home' }));
    let sheet = screen.getByRole('dialog', { name: 'Home' });
    expect(within(sheet).getByRole('button', { name: /^Where most photos are taken/ })).not.toHaveTextContent('Butte');
    api.useTowns.mockReturnValue({ data: [{ ...home, town: 'Butte', days: 3 }, { ...home, days: 9 }] });
    api.chooseHome.mockRejectedValueOnce(new Error('No.'));
    await userEvent.click(within(sheet).getByRole('button', { name: /^Where most photos are taken/ }));
    expect(notify).toHaveBeenCalledWith('No.', 'error');
    sheet = screen.getByRole('dialog', { name: 'Home' });
    await userEvent.click(within(sheet).getByRole('button', { name: /^Where most photos are taken/ }));
    expect(api.chooseHome).toHaveBeenLastCalledWith(null);
  });
});

describe('Home, any town and any distance', () => {
  const opened = async () => {
    const shown = show();
    await userEvent.click(within(shown.layer()).getByRole('button', { name: 'Set home' }));
    return { ...shown, sheet: screen.getByRole('dialog', { name: 'Home' }) };
  };

  it('finds a town by its name, wherever it is, and makes it home', async () => {
    const { sheet } = await opened();
    const field = within(sheet).getByRole('searchbox', { name: 'Find a town or ZIP code' });
    await userEvent.type(field, ' Lisb');
    expect(api.useTownSearch).toHaveBeenLastCalledWith('Lisb');
    expect(within(sheet).getByRole('status')).toHaveTextContent('Looking…');
    expect(within(sheet).queryByRole('button', { name: /^Where most photos/ })).not.toBeInTheDocument();
    api.useTownSearch.mockReturnValue({ data: [] });
    await userEvent.type(field, 'x');
    expect(within(sheet).getByRole('status')).toHaveTextContent('No town of that name is known. Try the nearest larger one.');
    api.useTownSearch.mockReturnValue({ data: [{ ...home, town: 'Lisbon', region: 'Lisbon', country: 'Portugal' }] });
    await userEvent.type(field, '{Backspace}on');
    await userEvent.click(within(sheet).getByRole('button', { name: /^Lisbon.*Portugal/ }));
    expect(api.chooseHome).toHaveBeenCalledWith(expect.objectContaining({ town: 'Lisbon' }));
  });

  it('finds a town by its ZIP code, and says what is missing from one not whole, or that there is none', async () => {
    const { sheet } = await opened();
    const field = within(sheet).getByRole('searchbox', { name: 'Find a town or ZIP code' });
    api.useTownSearch.mockReturnValue({ data: [] });
    await userEvent.type(field, '5970');
    expect(within(sheet).getByRole('status')).toHaveTextContent('Type all 5 digits of the ZIP code.');
    await userEvent.type(field, '9');
    expect(within(sheet).getByRole('status')).toHaveTextContent('No ZIP code like that is known. Try the name of the town.');
    await userEvent.type(field, '-1234');
    expect(within(sheet).getByRole('status')).toHaveTextContent('No ZIP code like that is known. Try the name of the town.');
    api.useTownSearch.mockReturnValue({ data: [{ ...home, town: 'Butte', region: 'Montana', country: 'US', latitude: 45.9979 }] });
    await userEvent.clear(field);
    await userEvent.type(field, '59701');
    expect(api.useTownSearch).toHaveBeenLastCalledWith('59701');
    await userEvent.click(within(sheet).getByRole('button', { name: /^Butte.*US/ }));
    expect(api.chooseHome).toHaveBeenCalledWith(expect.objectContaining({ town: 'Butte', latitude: 45.9979 }));
  });

  it('sets how far from home trips begin once the slider is let go, and puts it back when it could not be kept', async () => {
    const { sheet, notify } = await opened();
    const slider = within(sheet).getByRole('slider', { name: 'How far from home trips begin' });
    expect(slider).toHaveAttribute('aria-valuetext', '30 miles');
    // Let go where it was: nothing to keep.
    fireEvent.pointerUp(slider);
    expect(api.chooseAway).not.toHaveBeenCalled();
    fireEvent.change(slider, { target: { value: '0' } });
    expect(sheet).toHaveTextContent('Trips begin1 mile from home');
    expect(api.chooseAway).not.toHaveBeenCalled();
    fireEvent.pointerUp(slider);
    expect(api.chooseAway).toHaveBeenCalledExactlyOnceWith(1);
    api.chooseAway.mockRejectedValue(new Error('It could not be kept.'));
    fireEvent.change(slider, { target: { value: '17' } });
    fireEvent.keyUp(slider, { key: 'End' });
    expect(api.chooseAway).toHaveBeenLastCalledWith(500);
    await waitFor(() => expect(notify).toHaveBeenCalledWith('It could not be kept.', 'error'));
    expect(slider).toHaveAttribute('aria-valuetext', '30 miles');
  });
});

describe('Home, in kilometers', () => {
  it('says the distance as it is until the slider moves, then offers round kilometers, kept in miles', async () => {
    const { layer } = show('ios', { unit: 'km' });
    expect(layer()).toHaveTextContent('taken more than 48 km from home in Bozeman, Montana.');
    await userEvent.click(within(layer()).getByRole('button', { name: 'Set home' }));
    const sheet = screen.getByRole('dialog', { name: 'Home' });
    const slider = within(sheet).getByRole('slider', { name: 'How far from home trips begin' });
    expect(slider).toHaveAttribute('aria-valuetext', '48 km');
    fireEvent.pointerUp(slider);
    expect(api.chooseAway).not.toHaveBeenCalled();
    fireEvent.change(slider, { target: { value: '11' } });
    expect(sheet).toHaveTextContent('Trips begin100 km from home');
    fireEvent.pointerUp(slider);
    expect(api.chooseAway).toHaveBeenCalledExactlyOnceWith(100 / 1.609344);
  });
});

describe('Home in Settings', () => {
  it('says where home is and how far from it trips begin, and opens the sheet that sets both; nothing until the trips are known', async () => {
    answer = { data: undefined };
    const ui = <HomeGroup unit="miles" notify={vi.fn()} />;
    const { again } = inFrame(ui);
    expect(screen.queryByText('Home')).not.toBeInTheDocument();
    answer = { data: trips({ home: null }) };
    again(<HomeGroup unit="miles" notify={vi.fn()} />);
    // No photo says where it was taken: a home can still be set.
    await userEvent.click(screen.getByRole('button', { name: 'Home Not set · 30 miles' }));
    const sheet = screen.getByRole('dialog', { name: 'Home' });
    expect(within(sheet).getByRole('button', { name: /^Where most photos are taken/ })).toHaveTextContent(/^Where most photos are taken$/);
    fireEvent.keyDown(window, { key: 'Escape' });
    answer = { data: trips({ awayMiles: 100 }) };
    again(<HomeGroup unit="km" notify={vi.fn()} />);
    expect(screen.getByRole('button', { name: 'Home Bozeman, Montana · 161 km' })).toBeInTheDocument();
    again(<HomeGroup unit="miles" notify={vi.fn()} />);
    await userEvent.click(screen.getByRole('button', { name: 'Home Bozeman, Montana · 100 miles' }));
    expect(screen.getByRole('dialog', { name: 'Home' })).toBeInTheDocument();
    fireEvent.keyDown(window, { key: 'Escape' });
    expect(screen.queryByRole('dialog', { name: 'Home' })).not.toBeInTheDocument();
  });
});

describe('Renaming a trip', () => {
  it('names it as the person types, its folder too, and Escape puts the sheet away first', async () => {
    const { layer, onClose } = show();
    await userEvent.click(within(layer()).getByRole('button', { name: /^Glacier National Park/ }));
    await userEvent.click(within(layer()).getByRole('button', { name: 'Rename' }));
    const sheet = screen.getByRole('dialog', { name: 'Rename trip' });
    expect(sheet).toHaveTextContent('Its folder on the computer takes the name too, with the month before it.');
    expect(within(sheet).queryByRole('button', { name: /Use Trovolve/ })).not.toBeInTheDocument();
    const field = within(sheet).getByRole('textbox', { name: 'Name' });
    expect(field).toHaveValue('Glacier National Park');
    await userEvent.clear(field);
    await userEvent.type(field, 'Glacier with Sam{Enter}');
    expect(api.renameTrip).toHaveBeenCalledWith('gla', 'Glacier with Sam');
    expect(screen.queryByRole('dialog', { name: 'Rename trip' })).not.toBeInTheDocument();

    await userEvent.click(within(layer()).getByRole('button', { name: 'Rename' }));
    fireEvent.keyDown(window, { key: 'Escape' });
    expect(screen.queryByRole('dialog', { name: 'Rename trip' })).not.toBeInTheDocument();
    expect(onClose).not.toHaveBeenCalled();
  });

  it("gives a renamed trip Trovolve's name again, saves with Save, and says why it could not", async () => {
    answer = { data: trips({ trips: [trip({ name: 'Glacier with Sam' })] }) };
    const { layer, notify } = show();
    await userEvent.click(within(layer()).getByRole('button', { name: /^Glacier with Sam/ }));
    await userEvent.click(within(layer()).getByRole('button', { name: 'Rename' }));
    let sheet = screen.getByRole('dialog', { name: 'Rename trip' });
    api.renameTrip.mockRejectedValueOnce(new Error("A trip's name can be at most 60 letters."));
    await userEvent.click(within(sheet).getByRole('button', { name: 'Save' }));
    expect(notify).toHaveBeenCalledWith("A trip's name can be at most 60 letters.", 'error');
    sheet = screen.getByRole('dialog', { name: 'Rename trip' });
    await userEvent.click(within(sheet).getByRole('button', { name: 'Use Trovolve’s name: Glacier National Park' }));
    expect(api.renameTrip).toHaveBeenLastCalledWith('gla', null);
  });
});

describe('Library\'s Trips card on a tablet', () => {
  it('shows the latest trip\'s cover with how many there are and the latest\'s name, or that it is still finding them, and opens Trips', async () => {
    const onOpen = vi.fn();
    const { again } = inFrame(<TripsCard trips={undefined} onOpen={onOpen} />);
    expect(screen.getByRole('button', { name: 'Trips, Finding trips…' }).querySelector('img')).toBeNull();
    again(<TripsCard trips={trips()} onOpen={onOpen} />);
    await userEvent.click(screen.getByRole('button', { name: 'Trips, 2 trips · Yellowstone last' }));
    expect(onOpen).toHaveBeenCalledOnce();
  });
});

describe('Trips on a tablet (T4)', () => {
  it('lists the trips beside the map, the latest chosen in a card over it; another is chosen in the list or on the map, and opens beside the list', async () => {
    const { layer } = show('ios', { tablet: true });
    const list = within(layer()).getByRole('list', { name: 'Trips' });
    expect(within(list).getAllByRole('button')[0]).toHaveAttribute('aria-current', 'true');
    expect(within(layer()).getByRole('region', { name: 'Yellowstone' })).toHaveTextContent('Aug 9 – 12, 2026 · 388 photos');
    expect(layer()).toHaveTextContent('Grouped by place and date from photos taken more than 30 miles from home in Bozeman, Montana.');
    const map = within(layer()).getByRole('group', { name: 'Map' });
    expect(map).toHaveClass('absolute');
    expect(layer()).not.toHaveTextContent('Each pin is a trip');
    await userEvent.click(within(map).getByRole('button', { name: /^Glacier National Park/ }));
    expect(within(map).getByRole('button', { name: /^Glacier National Park/ })).toHaveAttribute('aria-pressed', 'true');
    const card = within(layer()).getByRole('region', { name: 'Glacier National Park' });
    await userEvent.click(within(card).getByRole('button', { name: 'Make a folder on Studio iMac' }));
    expect(api.makeTripFolder).toHaveBeenCalledWith('gla');
    await userEvent.click(within(card).getByRole('button', { name: 'Open trip' }));
    expect(within(layer()).getByRole('heading', { level: 2, name: 'Glacier National Park' })).toBeInTheDocument();
    await userEvent.click(within(layer()).getByRole('button', { name: 'Rename' }));
    expect(screen.getByRole('dialog', { name: 'Rename trip' })).toBeInTheDocument();
    await userEvent.keyboard('{Escape}');
    await userEvent.click(within(layer()).getByRole('button', { name: 'Back' }));
    expect(within(layer()).getByRole('group', { name: 'Map' })).toBeInTheDocument();
    await userEvent.click(within(list).getAllByRole('button')[0]);
    expect(within(layer()).getByRole('region', { name: 'Yellowstone' })).toBeInTheDocument();
    await userEvent.click(within(layer()).getByRole('button', { name: 'Set home' }));
    expect(screen.getByRole('dialog', { name: 'Home' })).toBeInTheDocument();
  });

  it('with no computer, the card only opens the trip; with no place in any photo, says why there are no trips', () => {
    answer = { data: trips({ computer: null }) };
    const { layer, again } = show('android', { tablet: true });
    expect(within(within(layer()).getByRole('region', { name: 'Yellowstone' })).getAllByRole('button').map(b => b.textContent)).toEqual(['Open trip']);
    answer = { data: trips({ home: null, trips: [] }) };
    again();
    expect(layer()).toHaveTextContent('None of your photos say where they were taken, so there are no trips yet.');
    expect(within(layer()).queryByRole('group', { name: 'Map' })).not.toBeInTheDocument();
  });
});
