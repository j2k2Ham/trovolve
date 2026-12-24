import type * as MapLibre from 'maplibre-gl';
import { PMTiles, type Source } from 'pmtiles';
import { readMap } from './apiClient';
import { BUILT_IN_ZOOM, MAP_PROTOCOL } from './worldMap';

// MapLibre, which draws the map, and where its tiles come from. Loaded only when a map is first shown.

/** MapLibre's own library. */
export type MapLibrary = typeof MapLibre;

// The map built into the program, read a part at a time from the program itself.
const builtIn: Source = {
  getKey: () => 'built-in',
  getBytes: async (from, length, signal) => ({ data: await readMap(from, length, signal) }),
};
const files = new Map<string, PMTiles>();

// One reader for each file, as each keeps the file's own list of tiles once it has read it.
function fileAt(url: string): PMTiles {
  const file = files.get(url) ?? new PMTiles(url === '' ? builtIn : url);
  files.set(url, file);
  return file;
}

/**
 * One tile of the map, by the address the style asks for it at: from the map built into the program as far as that goes,
 * and past it from the closer map Trovolve hosts, so that only a close look asks anyone else for anything. Nothing is
 * there in the open sea.
 */
export async function readTile({ url }: { readonly url: string }, { signal }: AbortController): Promise<{ data: ArrayBuffer }> {
  const [place, detail = ''] = url.slice(`${MAP_PROTOCOL}://`.length).split('?detail=');
  const [z, x, y] = place.split('/').map(Number);
  const tile = await fileAt(z > BUILT_IN_ZOOM ? decodeURIComponent(detail) : '').getZxy(z, x, y, signal);
  return { data: tile?.data ?? new ArrayBuffer(0) };
}

let library: Promise<MapLibrary> | undefined;

/** Loads MapLibre, once however many maps ask for it, ready to draw Trovolve's map. */
export function loadMapLibrary(): Promise<MapLibrary> {
  library ??= import('maplibre-gl').then(loaded => {
    // Its work off the page's own thread is a file beside the page, as everything the page needs is.
    loaded.setWorkerUrl(new URL('maplibre-gl/dist/maplibre-gl-worker.mjs', import.meta.url).href);
    loaded.addProtocol(MAP_PROTOCOL, readTile);
    return loaded;
  });
  return library;
}
