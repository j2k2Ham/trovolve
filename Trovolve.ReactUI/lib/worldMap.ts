import type { StyleSpecification } from 'maplibre-gl';
import type { MapDetailDto } from '../types';
import { kmPer, type DistanceUnit } from './distance';

// The map of the world: where things fall on it, how it is fitted to them, and how it is drawn. All of it is worked out
// here, so that pins are in the same places whether or not the device can draw the map under them.

/** A place on the earth. */
export interface MapPoint { readonly latitude: number; readonly longitude: number }

/** The part of the world shown: what is in the middle, and how far in. Each zoom shows half as much as the one before. */
export interface MapView extends MapPoint { readonly zoom: number }

/** How far in the map built into the program goes (Trovolve.Infrastructure/Map); past it, its lines are only drawn larger. */
export const BUILT_IN_ZOOM = 6;
/** How far past what the map itself knows a person may look, so that places a few miles apart can be told apart. */
export const LOOK_PAST = 4;
/** How far past it the map goes by itself, for a single place: near enough to name the towns around it. */
const FIT_PAST = 1;
/** The whole world at zoom 0 is this many pixels across. */
const WORLD_PIXELS = 512;
/** Round the equator, in kilometres. */
const WORLD_KM = 40075.017;
/** The map ends here, north and south, where it is as tall as it is wide. */
const LAST_LATITUDE = 85.0511;

/** How far in the map goes: the built-in one's zoom, or that of the closer map Trovolve hosts. */
export const zoomOf = (detail: MapDetailDto | undefined) => detail?.zoom ?? BUILT_IN_ZOOM;

// Where a place falls on the whole map (Web Mercator), from 0 to 1, west to east and north to south.
const across = (p: MapPoint) => (p.longitude + 180) / 360;
function down(p: MapPoint) {
  const latitude = Math.min(LAST_LATITUDE, Math.max(-LAST_LATITUDE, p.latitude)) * Math.PI / 180;
  return (1 - Math.asinh(Math.tan(latitude)) / Math.PI) / 2;
}
const latitudeAt = (y: number) => Math.atan(Math.sinh(Math.PI * (1 - 2 * y))) * 180 / Math.PI;

/** How far a place is from the middle of the view, in pixels, to the right and down. */
export function offsetIn(view: MapView, p: MapPoint): { x: number; y: number } {
  const pixels = WORLD_PIXELS * 2 ** view.zoom;
  return { x: (across(p) - across(view)) * pixels, y: (down(p) - down(view)) * pixels };
}

/** The closest view that takes in every place, with a margin so that none sits on the edge. */
export function fitView(points: readonly MapPoint[], size: { readonly width: number; readonly height: number }, padding: number, zoom: number): MapView {
  const xs = points.map(across), ys = points.map(down);
  const west = Math.min(...xs), east = Math.max(...xs), north = Math.min(...ys), south = Math.max(...ys);
  const fits = (pixels: number, span: number) => Math.log2(Math.max(64, pixels - 2 * padding) / (WORLD_PIXELS * span));
  // A single place spans nothing, which any zoom takes in: the least of these is then the last.
  const closest = Math.min(fits(size.width, east - west), fits(size.height, south - north), zoom + FIT_PAST);
  return { latitude: latitudeAt((north + south) / 2), longitude: (west + east) / 2 * 360 - 180, zoom: Math.max(0, closest) };
}

const SCALES = [0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000];

/** The longest round distance that takes no more than 110 pixels at the middle of the view, and how many it takes. */
export function scaleOf(view: MapView, unit: DistanceUnit): { distance: number; pixels: number } {
  const unitsPerPixel = WORLD_KM * Math.cos(view.latitude * Math.PI / 180) / (WORLD_PIXELS * 2 ** view.zoom) / kmPer(unit);
  const distance = SCALES.filter(s => s <= 110 * unitsPerPixel).pop() ?? SCALES[0];
  return { distance, pixels: distance / unitsPerPixel };
}

/** What the map's tiles are asked for by: a protocol of the page's own, answered by lib/mapLibrary.ts. */
export const MAP_PROTOCOL = 'trovolve-map';

/** The address the map's tiles are asked for at, saying where the closer map is when there is one. */
export const tilesAt = (detail: MapDetailDto | undefined) => `${MAP_PROTOCOL}://{z}/{x}/{y}${detail ? `?detail=${encodeURIComponent(detail.url)}` : ''}`;

/** The map's colours, by the names of their tokens in app/globals.css. */
export type MapColors = Record<'map' | 'map-water' | 'map-green' | 'map-ice' | 'map-border' | 'map-road' | 'map-text' | 'map-halo', string>;

/** The map's colours in the theme and skin the page has now. */
export function mapColors(): MapColors {
  const style = getComputedStyle(document.documentElement), of = (name: string) => style.getPropertyValue(`--${name}`).trim();
  return {
    map: of('map'), 'map-water': of('map-water'), 'map-green': of('map-green'), 'map-ice': of('map-ice'), 'map-border': of('map-border'),
    'map-road': of('map-road'), 'map-text': of('map-text'), 'map-halo': of('map-halo'),
  };
}

/** The page's own fonts, by name, which the map's names are drawn with: no font is fetched for the map. */
export const mapFonts = () => getComputedStyle(document.body).fontFamily.split(',').map(f => f.trim().replace(/^["']|["']$/g, '')).filter(f => f !== '');

/**
 * How the map is drawn: land, water, green and ice, borders, roads, and the names of countries, regions and towns, in
 * English where they have an English name. What it reads of the built-in map's file is what build_map.py keeps.
 */
export function mapStyle(colors: MapColors, fonts: readonly string[], detail: MapDetailDto | undefined): StyleSpecification {
  const source = 'world', name: ['coalesce', ...unknown[]] = ['coalesce', ['get', 'name:en'], ['get', 'name']];
  const text = { 'text-color': colors['map-text'], 'text-halo-color': colors['map-halo'], 'text-halo-width': 1.4 };
  const font = fonts.length > 0 ? { 'text-font': [...fonts] } : {};
  return {
    version: 8,
    sources: { [source]: { type: 'vector', tiles: [tilesAt(detail)], maxzoom: zoomOf(detail) } },
    // The background is the sea, which the file leaves out where there is nothing else.
    layers: [
      { id: 'sea', type: 'background', paint: { 'background-color': colors['map-water'] } },
      { id: 'land', type: 'fill', source, 'source-layer': 'earth', filter: ['==', ['geometry-type'], 'Polygon'], paint: { 'fill-color': colors.map } },
      {
        id: 'cover', type: 'fill', source, 'source-layer': 'landcover', filter: ['in', ['get', 'kind'], ['literal', ['forest', 'glacier']]],
        paint: { 'fill-color': ['match', ['get', 'kind'], 'glacier', colors['map-ice'], colors['map-green']], 'fill-antialias': false },
      },
      { id: 'water', type: 'fill', source, 'source-layer': 'water', filter: ['==', ['geometry-type'], 'Polygon'], paint: { 'fill-color': colors['map-water'] } },
      { id: 'rivers', type: 'line', source, 'source-layer': 'water', filter: ['==', ['geometry-type'], 'LineString'], paint: { 'line-color': colors['map-water'], 'line-width': 1 } },
      {
        id: 'roads', type: 'line', source, 'source-layer': 'roads', minzoom: 5, filter: ['in', ['get', 'kind'], ['literal', ['highway', 'major_road']]],
        paint: { 'line-color': colors['map-road'], 'line-width': ['interpolate', ['linear'], ['zoom'], 5, 0.6, 10, ['match', ['get', 'kind'], 'highway', 2.4, 1.2]] },
      },
      {
        id: 'regions', type: 'line', source, 'source-layer': 'boundaries', minzoom: 3, filter: ['!=', ['get', 'kind'], 'country'],
        paint: { 'line-color': colors['map-border'], 'line-width': 0.7, 'line-dasharray': [3, 2], 'line-opacity': 0.7 },
      },
      { id: 'countries', type: 'line', source, 'source-layer': 'boundaries', filter: ['==', ['get', 'kind'], 'country'], paint: { 'line-color': colors['map-border'], 'line-width': 1.1 } },
      {
        id: 'towns', type: 'symbol', source, 'source-layer': 'places', minzoom: 4, filter: ['==', ['get', 'kind'], 'locality'],
        layout: { ...font, 'text-field': name as never, 'text-size': 11.5, 'text-max-width': 8, 'text-padding': 6, 'symbol-sort-key': ['-', ['get', 'population_rank']] }, paint: text,
      },
      {
        id: 'region-names', type: 'symbol', source, 'source-layer': 'places', minzoom: 3.5, maxzoom: 9, filter: ['==', ['get', 'kind'], 'region'],
        layout: { ...font, 'text-field': name as never, 'text-size': 12, 'text-letter-spacing': 0.08, 'text-max-width': 7, 'text-padding': 10 }, paint: { ...text, 'text-opacity': 0.75 },
      },
      {
        id: 'country-names', type: 'symbol', source, 'source-layer': 'places', maxzoom: 6.5, filter: ['==', ['get', 'kind'], 'country'],
        layout: { ...font, 'text-field': name as never, 'text-size': 13.5, 'text-max-width': 7, 'text-padding': 8, 'symbol-sort-key': ['-', ['get', 'population_rank']] }, paint: text,
      },
    ],
  };
}
