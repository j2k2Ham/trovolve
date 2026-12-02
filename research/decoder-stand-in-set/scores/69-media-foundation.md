# Media Foundation's HEVC decoder and a HEIF reader of Trovolve's own (issue #69, 2026-12-02)

Measured on this PC (Windows 11, x64; HEVC Video Extensions 2.5.48, HEIF Image Extensions 1.2.65), on the stand-in set
and on the ground truth (counts only). The prototype is in `score/`: `HeifFile.cs` (the HEIF reader), `MfHevc.cs` (Media
Foundation's HEVC decoder through Vortice.MediaFoundation, MIT, in this research tool only), `MfDiff.cs`,
`GroundTruth69.cs`, and WicProbe's `mfown`.

## How it decodes

1. **The HEIF** (`HeifFile`, about 200 lines): the primary item (`pitm`), the items' types (`iinf`) and where their bytes
   are (`iloc`, versions 0 to 2, in the file or in `idat`), the grid's tiles in order (`iref` `dimg`) and its size, each
   tile's HEVC parameter sets (`hvcC`) and size (`ispe`), and the primary item's rotation (`irot`) and mirror (`imir`).
   Each tile becomes Annex B: its parameter sets, then its NAL units with start codes in place of their lengths. The crop
   (`clap`) is read but not applied; no file in either set has one.
2. **HEVC**: Media Foundation's synchronous (software) HEVC decoder, the one the HEVC Video Extensions install, found by
   `MFTEnumEx`, given each tile as one sample with a time of its own (it gives nothing for a second picture at the same
   time), drained until it asks for more input, then flushed. It hands back NV12.
3. **RGB as libheif makes it**: BT.601, full range, each chroma sample repeated over its 2 × 2 block, rounded to nearest;
   then the HEIF's rotation and mirror. Colour is then turned into sRGB by Trovolve as issue #63 found.

## As decoded: libheif's pixels

The stand-in set's 68 HEIC (grids of 45 to 70 tiles, rotated or not), against Magick.NET (libheif), as decoded:

| | Channel values exactly libheif's | affLuma |
|---|---|---|
| Media Foundation, made into RGB by Trovolve | 95.2–100% (most 97–99%) | at most 0.065 |
| WIC | 43% (median) | 0.214 (median) |

What differs is by one level, which is this prototype's floating-point conversion against libheif's integer arithmetic;
the HEVC decoding itself agrees, as its standard requires.

## Through the whole pipeline, on the stand-in set

| The same file (affLuma median / max) | HEIC vs Magick.NET | HEIC vs Android | HEIC vs simulator | JPEG vs Magick.NET |
|---|---|---|---|---|
| WIC, Trovolve's colour conversion | 0.214 / 0.493 | 0.214 / 0.493 | 0.213 / 0.493 | 0.012 / 0.047 |
| **Media Foundation, Trovolve's colour conversion** | **0.026 / 0.100** | **0.050 / 0.208** | **0.056 / 0.180** | 0.012 / 0.047 |

Against Magick.NET: 0 of 15,931 pairs with another verdict; same-capture pairs median 0.109 (Magick.NET 0.111), 1 of 167
over 0.35, the edited HEIC and its JPEG that every decoder puts there; sharpness within 0.1% on every picture.

## On the ground truth (counts only)

All 1,286 HEIC through Media Foundation, none failing (1,036 with an ICC profile, 232 nclx 12/1/6 rendered as Display P3
with the sRGB curve, 6 nclx 2/2/6 and 12 with no colour box as they are); every other picture as issue #63's run had it.
ADR 0002's matching:

| | Corrected WIC (#54) | WIC, Trovolve's colour (#63) | **Media Foundation** | Magick.NET |
|---|---|---|---|---|
| Duplicates found (of 361) | 356 | 356 | **360** | 360 |
| iPhone HEIC/JPEG pairs (248), median / max | 0.14 / 0.33 | 0.24 / 0.36 | **0.06 / 0.24** | 0.07 / 0.11 |
| Panorama pairs (9), median / max | 0.11 / 0.15 | 0.11 / 0.15 | **0.06 / 0.06** | |
| Made copies found (of 78) | 75 | 75 | **78** | |
| Similar pairs called duplicates (of 993) | 2 | 2 | 2 | 2 |
| Edited versions shown as similar (of 554) | 469 | 470 | 471 | |
| Random pairs called duplicates (of 20,000) | 1 | 2 | 2 | 2 |
| The same file vs Magick.NET, median / 90th | 0.222 / 0.519 | 0.192 / 0.324 | **0.023 / 0.245** | |
| Sharpness vs Magick.NET, 10th–90th percentile | 0.997–1.006 | 0.998–1.001 | 1.000–1.000 | |

The two random duplicates are the same as before: two copies made from one original with no capture time (a real
duplicate the truth does not label), and the pair at about 0.2 with one capture time already in ADR 0002.

## What it takes

- **Time**, the stand-in set's HEIC, one at a time: reading the HEIF 2 ms; Media Foundation's HEVC decoding 250–470 ms
  for 12 and 24 megapixels; WIC's whole decode 365–824 ms. The prototype's RGB conversion and turning add 240 ms to over
  a second, in plain C# a pixel at a time with a quarter turn done three times for `irot 3`; done in one pass, as
  Trovolve's own code would, it should be a small part of the decode. Not measured that way.
- **Without the extension** there is no HEVC decoder for Media Foundation either: `MFTEnumEx` finds none, which Trovolve
  can tell before trying, and the HEIC waits as issue #48 decided. On an N edition without the Media Feature Pack
  `mfplat.dll` is missing (issue #56): the call must not throw. Neither was tried here.
- **What Trovolve would own**: the HEIF reader (as above, plus `clap` and the auxiliary items it skips), Annex B, the
  calls to Media Foundation, and YCbCr to RGB. Not an HEVC decoder: the decoding is Microsoft's, from the extension.

## Not checked

- A HEIC with a crop (`clap`), a mirror, 10-bit samples, alpha, or a single image rather than a grid (the test files of
  issue #67 are single images, 4:4:4, and were not decoded this way).
- Media Foundation's hardware (asynchronous) decoder; only the software one was used.
- A PC without the extension, an N edition, Arm.
- The conversion done in one optimised pass, and its time.
