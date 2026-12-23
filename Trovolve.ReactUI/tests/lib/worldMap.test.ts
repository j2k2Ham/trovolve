import { validateStyleMin } from '@maplibre/maplibre-gl-style-spec';
import { afterEach, describe, expect, it } from 'vitest';
import { fitView, mapColors, mapFonts, mapStyle, offsetIn, scaleOf, tilesAt, zoomOf, type MapColors } from '../../lib/worldMap';

const butte = { latitude: 46.0038, longitude: -112.5348 }, glacier = { latitude: 48.68, longitude: -113.8 }, buxton = { latitude: 35.2677, longitude: -75.5424 };
const size = { width: 400, height: 300 };
const hosted = { url: 'https://maps.trovolve.example/world.pmtiles?v=1&x={z}', zoom: 11 };
const colors: MapColors = { map: '#1b2224', 'map-water': '#0c1215', 'map-green': '#1c2b27', 'map-ice': '#2c363a', 'map-border': '#5c6b70', 'map-road': '#3a474b', 'map-text': '#b9c3c7', 'map-halo': '#10171a' };

describe('Fitting the map to places', () => {
  it('takes in every place, clear of the edges, north up and east right', () => {
    const view = fitView([butte, glacier, buxton], size, 40, 6);
    const [b, g, x] = [butte, glacier, buxton].map(p => offsetIn(view, p));
    expect(g.y).toBeLessThan(b.y);
    expect(x.x).toBeGreaterThan(b.x);
    expect(x.y).toBeGreaterThan(b.y);
    for (const p of [b, g, x]) {
      expect(Math.abs(p.x)).toBeLessThanOrEqual(160.001);
      expect(Math.abs(p.y)).toBeLessThanOrEqual(110.001);
    }
    // It is as close as it can be: the widest of the two reaches its margin.
    expect(x.x).toBeCloseTo(160, 3);
  });

  it('puts a single place in the middle, no nearer than the map can name what is around it', () => {
    const view = fitView([butte], size, 40, 6);
    expect(view.zoom).toBe(7);
    expect(view.latitude).toBeCloseTo(butte.latitude, 6);
    expect(view.longitude).toBeCloseTo(butte.longitude, 6);
    // The closer map goes nearer.
    expect(fitView([butte], size, 40, 11).zoom).toBe(12);
  });

  it('never goes further out than the whole world, whatever the places or the room', () => {
    const view = fitView([{ latitude: 89, longitude: -179 }, { latitude: -89, longitude: 179 }], { width: 50, height: 50 }, 40, 6);
    expect(view.zoom).toBe(0);
    // Past the last latitude a map has, a place sits at its edge.
    expect(offsetIn(view, { latitude: 90, longitude: 0 }).y).toBeCloseTo(-256, 0);
  });
});

describe('The scale', () => {
  it('is the longest round distance that fits, in the person\'s unit', () => {
    const view = { ...butte, zoom: 6 };
    expect(scaleOf(view, 'miles')).toEqual({ distance: 50, pixels: expect.closeTo(94.75, 0) });
    expect(scaleOf(view, 'km').distance).toBe(50);
    expect(scaleOf({ ...butte, zoom: 0 }, 'km').distance).toBe(5000);
    for (const zoom of [0, 3, 6, 10, 15]) expect(scaleOf({ ...butte, zoom }, 'miles').pixels).toBeLessThanOrEqual(110);
  });

  it('is its shortest where nothing round fits', () => {
    expect(scaleOf({ latitude: 80, longitude: 0, zoom: 20 }, 'miles').distance).toBe(0.05);
  });
});

describe('How the map is drawn', () => {
  afterEach(() => { document.documentElement.removeAttribute('style'); document.body.removeAttribute('style'); });

  it('is a style MapLibre takes, of the built-in map or with the closer one past it', () => {
    const own = mapStyle(colors, ['DM Sans', 'sans-serif'], undefined), closer = mapStyle(colors, [], hosted);
    expect(validateStyleMin(own)).toEqual([]);
    expect(validateStyleMin(closer)).toEqual([]);
    expect(own.sources.world).toEqual({ type: 'vector', tiles: ['trovolve-map://{z}/{x}/{y}'], maxzoom: 6 });
    expect(closer.sources.world).toMatchObject({ maxzoom: 11 });
    // Nothing is fetched to draw it: no fonts, no pictures.
    expect(own.glyphs).toBeUndefined();
    expect(own.sprite).toBeUndefined();
    const towns = (style: typeof own) => style.layers.find(l => l.id === 'towns')!.layout as Record<string, unknown>;
    expect(towns(own)['text-font']).toEqual(['DM Sans', 'sans-serif']);
    expect(towns(closer)).not.toHaveProperty('text-font');
  });

  it('asks for its tiles by an address that says where the closer map is, only when there is one', () => {
    expect([zoomOf(undefined), zoomOf(hosted)]).toEqual([6, 11]);
    expect(tilesAt(undefined)).toBe('trovolve-map://{z}/{x}/{y}');
    // Its own braces are never taken for the tile's.
    expect(tilesAt(hosted)).toBe('trovolve-map://{z}/{x}/{y}?detail=https%3A%2F%2Fmaps.trovolve.example%2Fworld.pmtiles%3Fv%3D1%26x%3D%7Bz%7D');
  });

  it('takes its colours and fonts from the page', () => {
    for (const [name, value] of Object.entries(colors)) document.documentElement.style.setProperty(`--${name}`, ` ${value} `);
    document.body.style.fontFamily = '"DM Sans", system-ui, sans-serif';
    expect(mapColors()).toEqual(colors);
    expect(mapFonts()).toEqual(['DM Sans', 'system-ui', 'sans-serif']);
  });
});
