# Every route on other phones' and cameras' HEIF files (issue #84, 2026-12-21)

[What do HEIC and HEIF files from cameras other than an iPhone hold?](https://github.com/j2k2Ham/trovolve/issues/81) found,
by documentation and by taking files apart, that cameras write 10-bit HEVC, mostly 4:2:2, with an nclx box for sRGB, PQ or
HLG, often on the tiles only, and that by documentation no ADR 0003 route on Windows or Android reads them. This measures
it: whether each file decodes on each route, the error if not, and affLuma against Magick.NET's and ImageIO's reading of
the same file, and against the file's original and the iPhone's JPEG of it.

## The files

**54 camera-shaped files** made from four stand-in originals (3043, 3044 and 3049, the last two colourful, and 3137,
blurred) by [`make84.py`](make84.py): each original decoded by libheif, its colour turned into what the file names,
encoded by x265 tile by tile and put into a HEIF of the script's own writing, so that the grid, the colour box's place, the
brand and the profile are as cameras write them. The capture time is kept (the original's Exif, Orientation set to 1); no
file carries a location. On the pre-release `decoder-stand-in-set` as `cameras84.zip` with the four originals and their
iPhone JPEGs ([`CAMERAS-SHA256SUMS`](CAMERAS-SHA256SUMS)).

| Variant | Layout | Coding | Colour box |
|---|---|---|---|
| `g420s8` | grid of 512 tiles | 8-bit 4:2:0 (Main): iPhone-shaped | nclx 1/13/5 full (sRGB), grid and tiles |
| `g420s` | grid | 10-bit 4:2:0 (Main10: OPPO, Panasonic) | sRGB, grid and tiles |
| `g422s`, `g444s` | grid | 10-bit 4:2:2, 4:4:4 (Range Extensions: Canon, Sony, Fujifilm) | sRGB, grid and tiles |
| `g422s-t` | grid | 10-bit 4:2:2 | sRGB, **tiles only**, as every camera writes it |
| `g422pq-t` | grid | 10-bit 4:2:2 | BT.2100 PQ (9/16/9), tiles only: Canon's HDR PQ, the original's white at 203 cd/m² |
| `g422hlg-t`, `g420hlg-t` | grid | 10-bit 4:2:2 (Sony, Nikon), 4:2:0 (Panasonic) | BT.2100 HLG (9/18/9), tiles only, white at a signal of 0.75 |
| `i420s8`, `i420s`, `i422s`, `i444s` | one coded image, 3072 × 2304 (or 2304 × 3072) | 8-bit 4:2:0, 10-bit 4:2:0, 4:2:2, 4:4:4 | sRGB |
| `i420s8-big` | one image at full size, 5712 wide | 8-bit 4:2:0 | sRGB: size alone |
| `w420s8`, `w422s-t` | grid of two tiles 5712 × 2142 (wider than 4096, as Fujifilm's 3936 are wider than Media Foundation's documented limit) | 8-bit 4:2:0; 10-bit 4:2:2 | sRGB; tiles only |

x265 here marks 10-bit 4:2:0 as Range Extensions; the script rewrites the profile to Main10 in `hvcC`, the VPS and the SPS
(nothing else changes) and checks that libheif reads every file back. libheif reads each within 0.0012 (of 1) of what was
written.

**14 public samples**, fetched from their sources by [`fetch84.sh`](fetch84.sh) and checked by SHA-256 (not republished):
OPPO's 10-bit HEIC and the HeifWriter file from Android's CTS (Apache-2.0), the Samsung S25 Ultra file with a gain map
(libvips #5132), and 11 of MPEG's conformance files (BSD-3-Clause-Clear): one image (C002), a thumbnail as primary (C005),
alpha (C006), grids (C007, C022 cropped by its output size, C023, C024), `iden` with rotation (C008) and with `clap` too
(C014), `clap` (C013), and an overlay (C016).

## The routes

Every picture decoded whole and reduced by Trovolve's `Pixels`, with Trovolve's code at 6eb3e31, by `StandIn` at b415ec0
with [`standin.patch`](standin.patch) (`Shape.cs`: each file's structure and whether ADR 0003's reader takes it; `MfCap.cs`;
the `cameras` report).

| Name | Route | Where |
|---|---|---|
| `magick` | Magick.NET as the tests have it (Q8) | Jamie's PC; `magick-mac` the same on GitHub's Mac, 0.00 apart on every file |
| `mfown` | ADR 0003's reader prototype (#69) and Media Foundation, NV12 only, BT.601 full | Jamie's PC, Windows 11 with HEVC Video Extensions 2.5.55 and HEIF Image Extensions 1.2.70 |
| `mfcap` | the same reader, every tile offered to Media Foundation as it is: the output type keeping its depth and chroma (P010, Y210, Y410), the matrix and range of the colour box (BT.601 full when none), transfer left as it is | as above |
| `wic`, `wicown` | WIC as `WicPictureDecoder` does it; WIC with Trovolve's own profile conversion (ADR 0003's fallback) | as above |
| `windows-adr` | ADR 0003 on Windows: `mfown` where the reader takes the file, `wicown` otherwise | composed per file |
| `imageio` | Trovolve's `ImageIOPictureDecoder` | GitHub's macOS 26 (arm64) |
| `android-NN-mc` | #73's reader around MediaCodec, on the platform's software HEVC decoder (`Probe84.softwareHevc`, as ADR 0003 intends) | GitHub's emulator, API 30, 34, 36, 37 |
| `android-NN-conv` | ImageDecoder the converting way (#76's `Probe76 conv`): ADR 0003's fallback | as above |
| `android-NN-adr` | ADR 0003 on Android: `mc` where the reader takes the file, `conv` otherwise | composed per file |

ADR 0003's reader takes a grid of 8-bit 4:2:0 HEVC tiles with no crop or alpha; "a crop, 10-bit samples, transparency or
a single image" go to the fallback. Of the 54 camera-shaped files it takes the 4 `g420s8` and 2 `w420s8`; of the samples
Samsung's, HeifWriter's, C007 and C022.

Runs: GitHub run 50888001318 (Mac and Android) and the PC; every measure in `measures-84.zip` on the pre-release; the
whole per-file report in [`scores/cameras-report.md`](scores/cameras-report.md); Android's decoders, tile tries and
ImageDecoder's reasons in `scores/android-NN-*.txt`.

## What decodes

| Kind | Windows: MF behind the reader (`mfcap`) | WIC | ImageIO | Android 11 | Android 14, 16, 17 |
|---|---|---|---|---|---|
| 8-bit 4:2:0 grid (`g420s8`), Samsung, HeifWriter | yes | yes | yes | yes | yes |
| 10-bit 4:2:0 (`g420s`, `i420s`, OPPO) | yes (P010) | yes | yes | **no** | **no** |
| 10-bit 4:2:2, 4:4:4, grid or single, colour on grid or tiles | **yes** (Y210, Y410) | yes | yes | **no** | **no** |
| PQ, HLG | yes (code values) | yes (tone-mapped) | yes (tone-mapped) | **no** | **no** |
| 8-bit single image, 3072 wide | yes | yes | yes | yes | yes |
| 8-bit, 5712 wide (single, or two 5712 tiles) | yes | yes | yes | reader yes (OMX), ImageDecoder no | **no** (refused at configure) |
| 10-bit 4:2:2 tiles 5712 wide | yes | yes | yes | no | no |
| `iden` primary (C008, C014) | no (the prototype reader) | yes | yes | ImageDecoder yes, unrotated | 14 as 11; 16, 17 no |

- **Media Foundation** offers NV12, IYUV, P010, AYUV, YUY2, Y210 and Y410 for every HEVC input and decodes 10-bit 4:2:0,
  4:2:2 and 4:4:4 and 5712-wide tiles. Microsoft's page (2021: 4:2:0, Main/Main10, 4096 × 2304) is out of date. Through
  it every camera-shaped file reads 0.12–0.15 from Magick.NET, the gap #82 saw for every 10-bit or 16-bit picture, Magick.NET-Q8
  being the one at 8 bits; the 8-bit ones 0.02–0.03.
- **WIC** decodes every file, the samples included, and agrees with libheif on structure (C005's thumbnail as primary,
  C008's rotation, C013 and C014's crop).
- **Android's HEVC decoders on the emulator** (`c2.android.hevc.decoder`, `OMX.google.hevc.decoder`, goldfish's) advertise
  Main and Main Still only, and refuse every 10-bit, 4:2:2 and 4:4:4 tile; ImageDecoder says "invalid input" for each.
  Width: `c2.android.hevc.decoder` and goldfish's go to 4096; Android 11's emulator has **no `c2.android.hevc.decoder`**,
  only `OMX.google.hevc.decoder`, advertised to 2048 yet decoding 5712-wide tiles. On Android 17's emulator goldfish's decoder
  fails every tile, so a reader taking the first HEVC decoder listed fails there; the software one decodes.
- **ImageIO** reads every camera-shaped file, but takes a different picture from libheif and WIC on four samples: the
  coded image under C008 and C014's `iden` (no rotation or crop), the full image where C005's primary is the thumbnail,
  and another of HeifWriter's four images (13.7 apart); and composites C006's alpha differently (44.6).

## Against Magick.NET's verdicts

Camera-shaped files against their original HEIC and the iPhone's JPEG of it, 108 pairs:

| Route | Verdicts unlike Magick.NET's | Where |
|---|---|---|
| `mfcap` (MF behind the reader, any depth and chroma) | **0 of 108** | |
| `imageio` | 8 | PQ: similar (0.85–1.25) where Magick.NET's code values match nothing (3.7–7.0) |
| `windows-adr` | 24 | the 12 8-bit single images, through WIC's fallback: similar (0.76–4.60) where Magick.NET finds duplicates (0.11–0.16); PQ 8 and HLG 4, tone-mapped |
| `android-30-adr` | 8 of 20 decoded | the 8-bit single images, through ImageDecoder: Android 11's full-range misreading (#73), 1.02–1.37 |
| `android-34-adr`, `android-37.0-adr` | 0 of 16 decoded | |

Through Magick.NET every sRGB copy is a duplicate of its original (0.11–0.24); the HLG copies similar (1.6–3.0) and the
PQ copies not matched (3.7–7.0), as libheif does not tone-map. On PQ and HLG the yardstick is the outlier: ImageIO and WIC,
which tone-map, read them nearer their originals.

**Samsung's profile:** Trovolve's matrix conversion reads the S25 Ultra's "DCI-P3 D65 Gamut with sRGB Transfer" as Display
P3 (the same matrix to sRGB, 1.225 −0.225 0 …), and its reader route reads the file 0.02 from Magick.NET on Windows and
Android; its gain map is not touched. This file's profile has no stray bytes (632 declared and held); the S24's, with 2
after it, is not redistributable and was not measured. The conversion reads tags by their offsets, so bytes after the
profile should change nothing (from the code, not measured).

## Beside the bar

- **WIC reads an 8-bit single image differently from the same content as a grid:** 0.9–2.4 from Magick.NET (grid 0.25,
  10-bit single 0.29), with the same sharpness and no shift; the cause was not found. ADR 0003 sends single images to WIC.
- **No colour box:** libheif takes the range from the HEVC stream's VUI. HeifWriter's file says limited (5/6/6, full=0);
  read as limited it is 0.14 from Magick.NET, as full 0.38. A reader that assumes full range when the box is missing parts
  from the yardstick there. The MPEG files carry no colour in the stream either and read 0.24–0.40 from Magick.NET whatever
  the range; not explained.
- **The colour box on the tiles only:** Media Foundation's route found it there (Shape reads the primary, then the first
  tile); #76's ImageDecoder probe and #70's `PrimaryColour` read the primary only and report no box for such a file.
- **The scan does not take `.HIF`:** `MediaFiles` lists `.heic` and `.heif`; cameras name these files `.HIF`.
- Android 11's ImageDecoder decoded `w420s8` once in a try and not when measured; Android 17's ImageDecoder failed one
  `g420s8` of four (after a warm-up); ImageDecoder failed C005 and C008 on 16 and 17, and C023 on 16.

## Not established

- Real phones: a real Android phone's hardware decoder may take Main10 or 4:2:2 (the emulator has none), which
  [Measure Trovolve's Android HEIC route on a real Android phone](https://github.com/j2k2Ham/trovolve/issues/83) can record.
- Real camera files: none is openly licensed; these are made to cameras' shape from the stand-in originals, not by a camera,
  and do not have Sony's or Fujifilm's contradictory range and matrix.
- A PC without the HEVC extension, Windows on Arm, an N edition; ImageIO on a real Mac or iPhone.
- Which reading of PQ and HLG is right for matching: no yardstick tone-maps as ImageIO and WIC do.
