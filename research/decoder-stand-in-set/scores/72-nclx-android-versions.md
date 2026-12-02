# Issue #72: nclx HEIC on Android 11, 14, 15 and 16

Run: `research-nclx-android.yml`, GitHub's Android emulator (`google_apis`, x86_64) at API 30, 34, 35 and 36. Each decoded the stand-in set's 68 HEIC originals, their 204 nclx twins and the 59 iPhone JPEGs whole with `ImageDecoder` (`android/Decode.java`), and said the colour space it reports for each HEIC in `OnHeaderDecoded` (`ImageInfo.getColorSpace()`) and on the bitmap (`nclx/ColourOf.java`). The twins are scored by `StandIn nclx` against Magick.NET's measures of issue #70. The measures are `measures-72.zip` on the pre-release.

## The colour space each Android reports

The header's and the bitmap's agree on every file that decodes.

| | originals (ICC) | 12/1/6 | 12/13/6 | 1/13/6 |
|---|---|---|---|---|
| API 30 (Android 11) | Display P3, 68 | sRGB, 68 | sRGB, 68 | sRGB, 68 |
| API 34 (Android 14) | Display P3, 68 | sRGB, 68 | sRGB, 68 | sRGB, 68 |
| API 35 (Android 15) | Display P3, 68 | sRGB, 68 | sRGB, 68 | sRGB, 68 |
| API 36 (Android 16) | Display P3, 2 | sRGB, 2 | sRGB, 2 | sRGB, 2 |

On API 36, 66 of the 68 originals and their 198 twins fail to decode: "getPixels failed with error invalid input". The two that decode are the panoramas.

So every Android that decodes an nclx HEIC ignores its colour box and reports sRGB. ADR 0003's guard (convert when the header reports sRGB and the box names P3) takes the converting branch on every version measured.

## Each version against Magick.NET (affLuma, median / max)

| | iPhone JPEG (59) | other originals (16) | HEIC originals | sharpness of HEIC |
|---|---|---|---|---|
| API 30 | 0.010 / 0.022 | 0.010 / 0.073 | **0.676 / 2.214** (68) | **19–36% higher** |
| API 34 | 0.010 / 0.022 | 0.010 / 0.073 | 0.045 / 0.177 (68) | as Magick.NET |
| API 35 | identical to API 34 on every file | | | |
| API 36 | 0.010 / 0.022 | 0.010 / 0.073 | **0.737 / 0.945** (2 panoramas) | within 1% |

- **API 35** reads every file exactly as API 34 does, the same signature on all 347: twins, originals and JPEGs.
- **API 30 decodes HEIC differently**, not JPEG. The originals' mean levels move unevenly (red −0.6, blue −1.7 in the median, a channel of a single file from −7 to +9). Captures read 0.648 off in the median, edits 1.258. The panoramas, which have no gain map, are off too (0.40, 0.63). Sharpness reads 19–36% higher, over ADR 0003's 10%. Sizes match. Against the iPhone JPEGs, Magick.NET's verdict holds on 13 of 59 originals, and 53 of 59 are over 0.40.
- **API 36's two panoramas** read 0.53 and 0.95 off, red higher by 3.5 to 5.2 levels, sharpness within 1%.

## What the 66 files API 36 cannot decode have in common

Item types read from each original's `iinf`:
- The 66 that fail all carry an HDR gain map: a `tmap` item (ISO 21496-1), Apple's `urn:com:apple:photo:2020:aux:hdrgainmap` auxiliary images, and two or three grids. That covers the 57 captures and the 9 edits.
- The two panoramas that decode have one grid, no `tmap`, no auxiliary image.

That points at Android 16's gain-map path for HEIF, but this run does not prove it: only an emulator, and one image.

## Not measured

- Real phones, whose HEIF path may be the maker's own (and Android 16 on a real phone).
- Why API 30 decodes HEIC unlike the rest, and whether API 31–33 do the same.
- Whether API 36 fails on HEIC with a gain map on every system image (`google_apis_playstore`, ARM), or only this one.
