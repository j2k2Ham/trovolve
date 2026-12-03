# Issue #73: why Android 11 decodes an iPhone HEIC unlike every other decoder

Runs: `research-android11-heic.yml`, GitHub's Android emulator (`google_apis`, x86_64):
- [47009211509](https://github.com/j2k2Ham/trovolve/actions/runs/47009211509) (d2faa77): API 30, 31, 32, 33 and 34;
- [47011434314](https://github.com/j2k2Ham/trovolve/actions/runs/47011434314) (2ea3b31): API 30 again, for the second colour step, and API 36.

The tools are in `android11/`:
- `Probe.java`, run through `app_process` as `android/Decode.java` is:
  - a HEIF reader of Trovolve's own in Java, ported from `score/HeifFile.cs`;
  - each tile decoded by the system's HEVC codec through `MediaCodec`;
  - the codec's YCbCr compared, pixel by pixel, with ImageDecoder's output for the same file.
- `measure.sh`.
- `score73.py`, which scores against Magick.NET's measures from issue #70.
- `vui.py`, which reads what each HEIC's HEVC stream says of its colour.

## What the files say

Every HEIC original of the stand-in set says BT.601 (matrix 6) and full range (`video_full_range_flag` 1). It says so in the VUI of its HEVC stream and in its nclx boxes. libheif, and so Magick.NET, reads it that way.

## What Android 11 to 13 do

The system's HEVC codec gives the same YCbCr as libheif on every version. Trovolve's own reading of it (below) matches Magick.NET to within rounding. Each codec reports full range (`color-range=1`), but `color-standard=85`:

| API | codec `app_process` gets | color-standard | color-range |
|---|---|---|---|
| 30 | OMX.google.hevc.decoder | 85 | 1 (full) |
| 31, 32 | c2.android.hevc.decoder | 85 | 1 |
| 33 | c2.goldfish.hevc.decoder | 85 | 1 |
| 34 | c2.goldfish.hevc.decoder | 10 on 4 files, 85 on 2 | 1 |
| 36 | c2.goldfish.hevc.decoder | 85 | 1 |

What 85 means, read from the AOSP source (`ColorUtils`):
- Android has no code for P3 primaries (ISO 12). The codec's colour aspects are therefore "primaries unspecified, matrix BT.601", and they do not fit a named standard.
- `wrapColorAspectsIntoColorStandard` packs them into an extended standard: 64 + 0 + 3 × 7 = 85.
- This decoding was not printed by the device.

`ColorConverter` (android11-release and android12-release alike) picks libyuv's full-range `J420To…` only when the standard is exactly BT601_625 or BT601_525. Everything else falls through to `I420To…`, which is BT.601 limited range.

**The fit confirms it.** ImageDecoder's pixels were fitted on (Y, Cb, Cr, 1), unclipped pixels only, on six pictures. The fits on API 30, 31, 32 and 33 agree:

| | luma | offset |
|---|---|---|
| API 30–33, measured | 1.160–1.181 | −18.5 to −21.2 |
| limited range predicts | 1.164 | −18.6 |
| full range predicts | 1 | 0 |

**The second step is a conversion from Display P3 to sRGB**, done before the pixels are handed over, whatever colour space is asked for. Each candidate pipeline below was applied to the codec's YCbCr and compared with ImageDecoder's pixels on API 30, six pictures. The figures are the share of channel values that match exactly, and the mean difference.

| Candidate | ImageDecoder, own space | ImageDecoder, sRGB target |
|---|---|---|
| full range | 2–5%, 7.3–10.7 | 2–5%, 7.3–10.7 |
| limited range | 12–43%, 1.4–4.5 | 12–45%, 1.4–4.5 |
| full range, then P3 to sRGB | 3–6%, 6.7–9.3 | 4–6%, 6.7–9.3 |
| **limited range, then P3 to sRGB** | **73–82%, 0.19–0.30** | **84–92%, 0.10–0.18** |
| limited range, P3 to sRGB twice | 11–39%, 1.9–7.2 | 11–42%, 1.9–7.2 |

So with the sRGB target Trovolve asks for, Android 11–13 give limited-range BT.601 converted once from Display P3 to sRGB. The values that differ, differ by about a level: libyuv's fixed-point arithmetic.

Asked for its own space, ImageDecoder gives the same sRGB pixels but labels the bitmap Display P3. API 34 does the same (its fits' chroma terms are the sRGB-converted ones), so this label is not what sets Android 11–13 apart.

**Ruled out:**
- Tiles and rotation: MediaCodec's tiles, placed by the grid and turned by `irot`, line up pixel for pixel.
- BitmapFactory: it gives ImageDecoder's very pixels (100% on the 4 unrotated pictures), but does not apply `irot`.

The 19–36% higher sharpness is the limited-range stretch: 1.164² is 1.355, less where pixels clip. 3.8–26% of pixels have a channel at 0–1 or 254–255.

## From which version Android reads as Magick.NET does: Android 14 (API 34)

68 HEIC originals and the 59 iPhone JPEG pairs, against Magick.NET:

| | affLuma median / max | mean level R, G, B | sharpness / Magick.NET | Magick.NET's verdict vs iPhone JPEG | over 0.40 |
|---|---|---|---|---|---|
| API 30, ImageDecoder | 0.691 / 2.214 | −0.57, +0.03, −1.65 | 1.194–1.355 | 25 of 59 | 53 |
| API 31, ImageDecoder | identical to API 30 | | | 25 of 59 | 53 |
| API 32, ImageDecoder | identical to API 30 | | | 25 of 59 | 53 |
| API 33, ImageDecoder | identical to API 30 | | | 25 of 59 | 53 |
| **API 34, ImageDecoder** | **0.045 / 0.177** | +0.00, −0.01, +0.06 | 0.998–1.001 | **59 of 59** | 0 |
| API 36, ImageDecoder | 2 of 68 decode (#74) | | | | |

On API 34 the fit is full range: luma 0.995–1.010, offset within ±0.9. This holds even for the two files whose codec still reports 85, so the change in Android 14 is in the platform's conversion, not in what the codec reports. JPEGs read 0.010 from Magick.NET on every version.

## What Trovolve could do

| | affLuma median / max | sharpness / Magick.NET | verdict | over 0.40 |
|---|---|---|---|---|
| **Own HEIF reader + MediaCodec, API 30, 31, 32, 33, 34 and 36 alike** | **0.027 / 0.089** | **0.999–1.001** | **59 of 59** | **0** |
| ImageDecoder, limited range undone afterwards (API 30) | 1.107 / 3.056 | 0.737–1.012 | 9 of 59 | 59 |
| ImageDecoder, P3 to sRGB and then the limited range undone (fix2, API 30) | 0.736 / 2.027 | 0.879–1.000 | 29 of 59 | 51 |

- **A HEIF reader of Trovolve's own around MediaCodec** gives the same measures on every version from 30 to 36, as Media Foundation does on Windows (#69). It converts as libheif does: BT.601 full range, each chroma sample repeated, rounded, then Display P3 to sRGB by the matrix.
- **On API 36 it decodes all 68 HEIC**, the 66 with an HDR gain map among them, which ImageDecoder there fails on (#74). It decodes only the main grid and ignores the gain map, as Trovolve wants.
- **Correcting ImageDecoder's pixels afterwards does not work**, even with both steps known. The limited-range stretch and the P3-to-sRGB step clip highlights, shadows and saturated colours, which cannot be recovered.

**Cost on the emulator**, per 12-megapixel picture (`analyse`; emulator CPU, so only roughly what a phone would see):

| | API 30 | API 31–32 | API 33 | API 34 |
|---|---|---|---|---|
| ImageDecoder to sRGB | 371–1,747 ms | 575–2,266 ms | 535–4,995 ms | 397–3,580 ms |
| MediaCodec, every tile | 206–842 ms | 241–1,442 ms | 3,157–7,247 ms (goldfish codec) | 449–1,227 ms |
| Trovolve's conversion to sRGB (Java, per pixel, not optimised) | 440–829 ms | 524–1,922 ms | 603–2,983 ms | 435–2,459 ms |

## Side finding for #74

On API 36 one of the two HEIC that ImageDecoder can decode (the panorama, no gain map) does not read as a consistent conversion:
- its sRGB pixels match the full-range reading on 73% of values;
- the rest are far off, a mean difference of 13.7, and the green differences pile up at both ends.

This looks like regions misdecoded or misplaced rather than a wrong matrix. It is left to #74.

## Not checked

- Real phones: their HEVC codecs are mostly hardware and may report colour differently, and some makers ship their own HEIF path.
- `google_apis_playstore` and ARM system images.
- Which codec ImageDecoder itself uses inside the media service. `app_process`'s `MediaCodec` got the codecs above, which may differ.
- HEIC with crops, mirroring, 10 bits or a single image through the own reader. None is in the set.
- The nclx twins through the own reader.
- The speed of an optimised conversion, and the speed on a phone.
