import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import React from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { WorldMap } from '../../components/WorldMap';
import type { MapPoint } from '../../lib/worldMap';
import type { AboutDto } from '../../types';

const library = vi.hoisted(() => ({ loadMapLibrary: vi.fn() }));
vi.mock('../../lib/mapLibrary', () => library);
const api = vi.hoisted(() => ({ useAbout: vi.fn() }));
vi.mock('../../lib/apiClient', async importOriginal => ({ ...(await importOriginal<typeof import('../../lib/apiClient')>()), ...api }));

const butte = { latitude: 46, longitude: -112.5 }, glacier = { latitude: 48.7, longitude: -113.8 }, buxton = { latitude: 35.3, longitude: -75.5 };

/** MapLibre's map, as far as the page uses it: it keeps where it was told to look, and says when it moves. */
class FakeMap {
  static made: FakeMap[] = [];
  readonly heard = new Map<string, (e: { originalEvent?: Event; error?: Error }) => void>();
  readonly touchZoomRotate = { disableRotation: vi.fn() };
  readonly keyboard = { disableRotation: vi.fn() };
  readonly setStyle = vi.fn();
  readonly remove = vi.fn();
  readonly resize = vi.fn();
  readonly canvas = document.createElement('div');
  center: [number, number];
  zoom: number;
  constructor(readonly options: { container: HTMLElement; center: [number, number]; zoom: number; maxZoom: number; style: { sources: { world: { maxzoom: number } } }; locale: Record<string, string> }) {
    this.center = options.center;
    this.zoom = options.zoom;
    options.container.append(this.canvas);
    FakeMap.made.push(this);
  }
  on(event: string, heard: (e: { originalEvent?: Event; error?: Error }) => void) { this.heard.set(event, heard); }
  getCenter() { return { lng: this.center[0], lat: this.center[1] }; }
  getZoom() { return this.zoom; }
  getCanvasContainer() { return this.canvas; }
  jumpTo = vi.fn((to: { center: [number, number]; zoom: number }) => { this.look(to.center, to.zoom); });
  zoomTo = vi.fn((zoom: number) => { this.look(this.center, zoom); });
  /** Looks elsewhere, as after a drag by the person when `by` is the browser's event of it. */
  look(center: [number, number], zoom: number, by?: Event) {
    this.heard.get('movestart')?.({ originalEvent: by });
    this.center = center;
    this.zoom = zoom;
    this.heard.get('move')?.({ originalEvent: by });
  }
}

const about = (mapDetail: AboutDto['mapDetail']) => api.useAbout.mockReturnValue({ data: { mapDetail } });
const pins = (points: readonly (MapPoint & { name?: string })[]) => (at: Parameters<React.ComponentProps<typeof WorldMap>['children']>[0]) =>
  points.map((p, i) => { const spot = at(p); return spot && <button key={i} type="button" style={spot.style} data-across={spot.across.toFixed(2)}>{`Pin ${i}`}</button>; });
const show = (points: readonly MapPoint[], props: Partial<React.ComponentProps<typeof WorldMap>> = {}) =>
  render(<WorldMap label="Map" points={points} className="relative" {...props}>{props.children ?? pins(points)}</WorldMap>);
const group = () => screen.getByRole('group', { name: 'Map' });
/** The map once it is drawn and fitted to its places, which comes a moment after: moved before then, it would be fitted back. */
const drawn = async () => {
  await waitFor(() => {
    expect(group()).toHaveAttribute('data-map', 'drawn');
    expect(FakeMap.made.at(-1)!.jumpTo).toHaveBeenCalled();
  });
  return FakeMap.made.at(-1)!;
};
/** How far right of the middle a pin is, in pixels; the test browser writes one to the left as a subtraction. */
const left = (name: string) => {
  const [, sign, pixels] = /50% ([+-]) (-?[\d.]+)px/.exec(within(group()).getByRole('button', { name }).style.left)!;
  return Number(pixels) * (sign === '-' ? -1 : 1);
};

describe('The map', () => {
  beforeEach(() => {
    FakeMap.made = [];
    library.loadMapLibrary.mockReset().mockResolvedValue({ Map: FakeMap });
    about(null);
  });

  it('shows what is on it in the same places before the map is drawn and once it is', async () => {
    show([butte, buxton]);
    expect(group()).toHaveAttribute('data-map', 'plain');
    expect(screen.queryByRole('button', { name: 'Zoom in' })).not.toBeInTheDocument();
    const before = [left('Pin 0'), left('Pin 1')];
    expect(before[0]).toBeLessThan(before[1]);
    const map = await drawn();
    expect([left('Pin 0'), left('Pin 1')]).toEqual(before);
    // Drawn inside the map's own element, so that a drag that starts on a pin moves the map.
    expect(map.canvas).toContainElement(screen.getByRole('button', { name: 'Pin 0' }));
    expect(map.options).toMatchObject({ maxZoom: 10, renderWorldCopies: false, dragRotate: false, attributionControl: false, locale: { 'Map.Title': 'Map' } });
    expect(map.touchZoomRotate.disableRotation).toHaveBeenCalled();
    expect(map.keyboard.disableRotation).toHaveBeenCalled();
    // Whose map it is, as its licence asks.
    expect(screen.getByRole('link', { name: '© OpenStreetMap' })).toHaveAttribute('href', 'https://www.openstreetmap.org/copyright');
  });

  it('moves what is on it with the map, and leaves out what has gone out of sight', async () => {
    show([butte, buxton]);
    const map = await drawn();
    act(() => map.look([butte.longitude, butte.latitude], 8, new Event('drag')));
    expect(left('Pin 0')).toBe(0);
    expect(screen.queryByRole('button', { name: 'Pin 1' })).not.toBeInTheDocument();
    // North or south of what is shown, too.
    act(() => map.look([butte.longitude, 0], 8, new Event('drag')));
    expect(screen.queryByRole('button', { name: 'Pin 0' })).not.toBeInTheDocument();
  });

  it('zooms by its buttons, as far as the map goes', async () => {
    show([butte]);
    const map = await drawn();
    await userEvent.click(screen.getByRole('button', { name: 'Zoom in' }));
    expect(map.zoomTo).toHaveBeenLastCalledWith(8);
    await userEvent.click(screen.getByRole('button', { name: 'Zoom out' }));
    expect(map.zoomTo).toHaveBeenLastCalledWith(7);
    act(() => map.look(map.center, 10, new Event('wheel')));
    expect(screen.getByRole('button', { name: 'Zoom in' })).toBeDisabled();
  });

  it('goes closer once Trovolve hosts a closer map', async () => {
    about({ url: 'https://maps.trovolve.example/world.pmtiles', zoom: 11 });
    show([butte]);
    const map = await drawn();
    expect(map.options.maxZoom).toBe(15);
    expect(map.options.style.sources.world.maxzoom).toBe(11);
  });

  it('goes back to the built-in map when the closer one cannot be reached, once', async () => {
    const said = vi.spyOn(console, 'warn').mockImplementation(() => {});
    about({ url: 'https://maps.trovolve.example/world.pmtiles', zoom: 11 });
    show([butte]);
    const map = await drawn(), lost = new Error('Failed to fetch');
    map.heard.get('error')!({ error: lost });
    map.heard.get('error')!({ error: lost });
    expect(said).toHaveBeenCalledWith('Part of the map could not be read.', lost);
    expect(map.setStyle).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ sources: { world: expect.objectContaining({ maxzoom: 6 }) } }));
    // It stays the built-in one when the theme changes.
    document.documentElement.classList.add('light');
    await waitFor(() => expect(map.setStyle).toHaveBeenCalledTimes(2));
    expect(map.setStyle.mock.lastCall![0].sources.world.maxzoom).toBe(6);
    document.documentElement.classList.remove('light');
  });

  it('is fitted again to other places, but not to the same ones once the person has moved it', async () => {
    const view = show([butte]);
    const map = await drawn();
    map.jumpTo.mockClear();
    act(() => map.look([0, 0], 3, new Event('drag')));
    const again = (points: readonly MapPoint[]) => view.rerender(<WorldMap label="Map" points={points} className="relative">{pins(points)}</WorldMap>);
    again([{ ...butte }]);
    expect(map.jumpTo).not.toHaveBeenCalled();
    again([glacier]);
    expect(map.jumpTo).toHaveBeenCalledOnce();
    expect(map.center[1]).toBeCloseTo(glacier.latitude, 5);
  });

  it('is fitted again as its room changes, until the person has moved it', async () => {
    let changed = () => {};
    vi.stubGlobal('ResizeObserver', class { constructor(tell: () => void) { changed = tell; } observe() {} disconnect() {} });
    const widths = vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(800);
    vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockReturnValue(600);
    show([butte, buxton], { unit: 'miles' });
    act(() => changed());
    // Twice the room, and a closer view of the same two.
    expect(left('Pin 1') - left('Pin 0')).toBeCloseTo(800 - 120, 0);
    const map = await drawn();
    const { zoom } = map;
    widths.mockReturnValue(400);
    act(() => changed());
    expect(map.resize).toHaveBeenCalledOnce();
    expect(map.zoom).toBeLessThan(zoom);
    act(() => map.look([0, 0], 3, new Event('drag')));
    act(() => changed());
    expect(map.resize).toHaveBeenCalledOnce();
    expect(map.zoom).toBe(3);
  });

  it('follows the theme, until it is put away', async () => {
    const view = show([butte]);
    const map = await drawn();
    document.documentElement.classList.add('light');
    await waitFor(() => expect(map.setStyle).toHaveBeenCalledOnce());
    view.unmount();
    expect(map.remove).toHaveBeenCalledOnce();
    document.documentElement.classList.remove('light');
    await act(async () => {});
    expect(map.setStyle).toHaveBeenCalledOnce();
  });

  it('is not drawn when it was put away before its library arrived', async () => {
    let arrive: (library: unknown) => void = () => {};
    library.loadMapLibrary.mockReturnValue(new Promise(done => { arrive = done; }));
    show([butte]).unmount();
    await act(async () => arrive({ Map: FakeMap }));
    expect(FakeMap.made).toEqual([]);
  });

  it('shows what is on it on a plain background where the device cannot draw the map', async () => {
    const said = vi.spyOn(console, 'warn').mockImplementation(() => {});
    library.loadMapLibrary.mockResolvedValue({ Map: class { constructor() { throw new Error('WebGL is not supported'); } } });
    show([butte, buxton]);
    await waitFor(() => expect(said).toHaveBeenCalled());
    expect(group()).toHaveAttribute('data-map', 'plain');
    expect(screen.getAllByRole('button').map(b => b.textContent)).toEqual(['Pin 0', 'Pin 1']);
    expect(screen.queryByRole('link')).not.toBeInTheDocument();
  });

  it('answers a click on the map itself, not on what is on it nor at the end of a drag', () => {
    const onPress = vi.fn();
    show([butte], { onPress, corner: <button type="button">Enlarge</button> });
    fireEvent.click(screen.getByRole('button', { name: 'Pin 0' }));
    fireEvent.click(screen.getByRole('button', { name: 'Enlarge' }));
    fireEvent.pointerDown(group(), { clientX: 10, clientY: 10 });
    fireEvent.click(group(), { clientX: 60, clientY: 10 });
    expect(onPress).not.toHaveBeenCalled();
    fireEvent.pointerDown(group(), { clientX: 10, clientY: 10 });
    fireEvent.click(group(), { clientX: 11, clientY: 10 });
    expect(onPress).toHaveBeenCalledOnce();
  });

  describe('two taps on it', () => {
    /** One event of a finger's, at a time and place of its own. */
    const event = (type: string, ms: number, x: number, on: HTMLElement) => {
      const e = new MouseEvent(type, { bubbles: true, clientX: x, clientY: 0 });
      Object.defineProperty(e, 'timeStamp', { value: ms });
      fireEvent(on, e);
    };
    const tap = (ms: number, { x = 0, to = x, click = true, on = group() }: { x?: number; to?: number; click?: boolean; on?: HTMLElement } = {}) => {
      event('pointerdown', ms, x, on);
      event('pointerup', ms + 50, to, on);
      if (click) event('click', ms + 60, to, on);
    };
    let onPressTwice: ReturnType<typeof vi.fn<() => void>>;
    beforeEach(() => {
      onPressTwice = vi.fn();
      show([butte], { onPressTwice, corner: <button type="button">Enlarge</button> });
    });

    it('count when one click is sent for both, as an iPad does', () => {
      tap(1000, { click: false });
      expect(onPressTwice).not.toHaveBeenCalled();
      tap(1070, { x: 12, to: 18 });
      expect(onPressTwice).toHaveBeenCalledOnce();
    });

    it('count when each has a click of its own, once for each two', () => {
      tap(1000); tap(1300);
      expect(onPressTwice).toHaveBeenCalledOnce();
      tap(1500);
      expect(onPressTwice).toHaveBeenCalledOnce();
      tap(1700);
      expect(onPressTwice).toHaveBeenCalledTimes(2);
    });

    it('count on a pin, and not on the buttons over the map', () => {
      const pin = screen.getByRole('button', { name: 'Pin 0' }), enlarge = screen.getByRole('button', { name: 'Enlarge' });
      tap(1000, { on: enlarge }); tap(1200, { on: enlarge });
      expect(onPressTwice).not.toHaveBeenCalled();
      tap(3000, { on: pin }); tap(3200, { on: pin });
      expect(onPressTwice).toHaveBeenCalledOnce();
    });

    it('do not count far apart in time or place, nor when either was a drag', () => {
      tap(1000); tap(1400);
      tap(3000); tap(3200, { x: 60 });
      tap(5000, { to: 30 }); tap(5200, { x: 30 });
      tap(7000); tap(7200, { to: 30 });
      expect(onPressTwice).not.toHaveBeenCalled();
    });
  });

  it('has a scale in the person\'s unit where one is asked for', () => {
    const view = show([butte], { unit: 'km' });
    expect(group()).toHaveTextContent(/\d+ km$/);
    view.unmount();
    show([butte]);
    expect(group()).not.toHaveTextContent(/km|mi/);
  });

  it('is plain while the service has not said whether there is a closer map', () => {
    api.useAbout.mockReturnValue({ data: undefined });
    show([butte]);
    expect(screen.getByRole('button', { name: 'Pin 0' })).toBeInTheDocument();
  });
});
