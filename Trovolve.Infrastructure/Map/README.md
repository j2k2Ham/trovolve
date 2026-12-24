# The map of the world

`world.pmtiles` is built into the assembly and read a part at a time by `BuiltInWorldMap`, for `GET /api/map`. Every
program draws its maps from it (Organize's suggested folders, a phone's Trips), so looking at a map asks no one for
anything. It goes to zoom 6, near enough to name a region's larger towns; the page draws its lines larger past that.

## Source and licence

[Protomaps](https://protomaps.com)' build of the world of 2026-12-22, `https://build.protomaps.com/20261222.pmtiles`
(its map layers, version 4), cut down by `build_map.py`. What is in it:

- [OpenStreetMap](https://www.openstreetmap.org/copyright)'s data, © OpenStreetMap contributors, under the
  [Open Database License](https://opendatacommons.org/licenses/odbl/1-0/). A map drawn from it must say
  "© OpenStreetMap" on it, linking to that page: `WorldMap.tsx` does.
- [Natural Earth](https://www.naturalearthdata.com/), in the public domain.
- Land cover (forest and ice) from [ESA WorldCover](https://esa-worldcover.org/) 2020, under
  [Creative Commons Attribution 4.0](https://creativecommons.org/licenses/by/4.0/).

All are credited in the notices (`tools/notices.mjs`).

## Making it again

With the [pmtiles program](https://github.com/protomaps/go-pmtiles/releases), and a build Protomaps still keeps
(<https://maps.protomaps.com/builds/>: the last week or so):

```sh
pmtiles extract https://build.protomaps.com/<yyyymmdd>.pmtiles world-whole.pmtiles --maxzoom=6
python3 build_map.py world-whole.pmtiles world.pmtiles
pmtiles verify world.pmtiles
```

The first is about 45 MB, the second 23. `build_map.py` keeps only the layers and details the page's style
(`Trovolve.ReactUI/lib/worldMap.ts`) reads: one it starts to use goes in its `KEEP` first. Change the dates here too.

## Closer zooms: switching on zoom 11

The program can take the zooms past 6 from a file Trovolve hosts, down to small towns, lakes and main roads. The zooms to
6 still come from the program, and so does the whole map when the hosted file cannot be reached.

1. Make the file. It is kept whole, not cut down (about 7.5 GB, an estimate):

   ```sh
   pmtiles extract https://build.protomaps.com/<yyyymmdd>.pmtiles world-11.pmtiles --maxzoom=11
   ```

2. Put it on storage that answers a request for part of a file (`Range`) and lets any page read it (CORS: origin `*`,
   method `GET`, the request header `Range`, and the answer's `ETag` header exposed): Cloudflare R2 or Amazon S3 do. A later
   file goes under a new name, as readers keep the list of the one they know.
3. **Say so first.** Whoever hosts the file is then sent the part of the map looked at, which may be where photos were
   taken, and the device's internet address. The privacy policy (`site/pages/privacy-policy.md`), the FAQ
   (`site/pages/support.md`) and the guide say no such thing is sent, so change them, and `Trovolve.iOS/PrivacyInfo.xcprivacy`
   with the App Store's and Google Play's privacy answers.
4. In `product.json`, set `mapDetailUrl` to the file's address (HTTPS) and `mapDetailZoom` to 11, and build. To go back,
   empty `mapDetailUrl`. Any zoom from 7 to 15 works the same way, each about twice to four times the size of the one before.
