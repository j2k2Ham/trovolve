import { beforeEach, describe, expect, it, vi } from 'vitest';

vi.unmock('../../lib/mapLibrary');
const libre = vi.hoisted(() => ({ setWorkerUrl: vi.fn(), addProtocol: vi.fn() }));
vi.mock('maplibre-gl', () => libre);
const files = vi.hoisted(() => ({ made: [] as unknown[], getZxy: vi.fn() }));
vi.mock('pmtiles', () => ({ PMTiles: class { source: unknown; constructor(source: unknown) { this.source = source; files.made.push(source); } getZxy(...asked: unknown[]) { return files.getZxy(this.source, ...asked); } } }));

const HOSTED = 'https://maps.trovolve.example/world.pmtiles';
const at = (place: string, detail?: string) => ({ url: `trovolve-map://${place}${detail ? `?detail=${encodeURIComponent(detail)}` : ''}` });

describe('Where the map comes from', () => {
  beforeEach(() => {
    vi.resetModules();
    files.made.length = 0;
    files.getZxy.mockReset().mockResolvedValue({ data: new Uint8Array([1, 2]).buffer });
  });

  it('loads MapLibre once, with its worker beside the page and the map\'s own tiles', async () => {
    const { loadMapLibrary, readTile } = await import('../../lib/mapLibrary');
    const [one, two] = await Promise.all([loadMapLibrary(), loadMapLibrary()]);
    expect(one).toBe(two);
    expect(libre.setWorkerUrl).toHaveBeenCalledExactlyOnceWith(expect.stringContaining('maplibre-gl-worker'));
    expect(libre.addProtocol).toHaveBeenCalledExactlyOnceWith('trovolve-map', readTile);
  });

  it('reads the far zooms from the program and only closer ones from the hosted map', async () => {
    const { readTile } = await import('../../lib/mapLibrary'), stop = new AbortController();
    expect(new Uint8Array((await readTile(at('6/12/22', HOSTED), stop)).data)).toEqual(new Uint8Array([1, 2]));
    const [source, ...asked] = files.getZxy.mock.calls[0];
    expect(source.getKey()).toBe('built-in');
    expect(asked).toEqual([6, 12, 22, stop.signal]);
    expect(files.made).toHaveLength(1);

    await readTile(at('7/24/44', HOSTED), stop);
    await readTile(at('11/384/704', HOSTED), stop);
    expect(files.getZxy.mock.calls.slice(1).map(c => c[0])).toEqual([HOSTED, HOSTED]);
    // One reader for each file, which keeps what it has read of the file's list.
    expect(files.made).toHaveLength(2);
  });

  it('gives nothing for a tile the file has nothing in, as in the open sea', async () => {
    files.getZxy.mockResolvedValue(undefined);
    const { readTile } = await import('../../lib/mapLibrary');
    expect((await readTile(at('3/0/4'), new AbortController())).data.byteLength).toBe(0);
  });

  it('asks the program for a part of its map, and says why when it has none', async () => {
    const { readTile } = await import('../../lib/mapLibrary');
    await readTile(at('0/0/0'), new AbortController());
    const source = files.getZxy.mock.calls[0][0], { signal } = new AbortController();
    const asked = vi.fn().mockResolvedValueOnce(new Response(new Uint8Array([7, 8, 9]))).mockResolvedValueOnce(new Response('Say which part of the map: from, within it, and length.', { status: 400 }));
    vi.stubGlobal('fetch', asked);
    expect(new Uint8Array((await source.getBytes(127, 3, signal)).data)).toEqual(new Uint8Array([7, 8, 9]));
    expect(asked).toHaveBeenCalledExactlyOnceWith('http://localhost:7071/api/map?from=127&length=3', { signal });
    await expect(source.getBytes(-1, 3)).rejects.toThrow('Say which part of the map');
  });
});
