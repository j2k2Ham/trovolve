# Issue #74: why Android 16's emulator fails on an iPhone HEIC with a gain map

Run by `.github/workflows/research-android16-gainmap.yml` with the tools in `android16/`:
- `strip_items.py` makes three copies of each of the stand-in set's 68 HEIC with items taken out of the meta box, the
  HEVC data untouched (`check_items.py` checks every kept item points at the original's bytes; Magick.NET reads all 204
  exactly as the originals): `notmap` without the ISO 21496-1 `tmap` item (Apple's own gain-map image kept, as iOS 14–17
  wrote it), `nogain` without the `tmap` and the gain-map image, `bare` with only the primary picture, its thumbnail and
  Exif. Once no `tmap` item is left, the `tmap` brand in `ftyp` becomes `mif1` in place.
- `Probe16.java` decodes on the emulator through `app_process` several ways; `measure.sh` records what each image says,
  logs and decodes; `score16.py` scores against Magick.NET's measures of issue #70; `matrix_check.py` tests what explains
  the colours.

Runs: [47009438794](https://github.com/j2k2Ham/trovolve/actions/runs/47009438794) (seven system images),
[47012569786](https://github.com/j2k2Ham/trovolve/actions/runs/47012569786) (the ways of decoding, the stripped copies
corrected), [47009039099](https://github.com/j2k2Ham/trovolve/actions/runs/47009039099) (ARM: no KVM). The measures are
`measures-74.zip` on the pre-release.

## Not the emulator's image: Android 16 itself

Every Android 16 image decodes 2 of the 68 HEIC as Trovolve does (ImageDecoder, software memory, sRGB asked for):

| image | build | as Trovolve decodes |
|---|---|---|
| 34 `google_apis` | Android 14 | 68 |
| 35 `google_apis` | Android 15, AE3A.240806.043 | 68 |
| 36 `google_apis` | Android 16, BE2A.250530.026.D1 | 2 |
| 36 `google_apis_playstore` (user build, release keys) | Android 16, BE2A.250530.026.D1 | 2 |
| 36 `default` (AOSP, no Google apps) | Android 16, BE2A.250530.026.D1 | 2 |
| 36.1 `google_apis` | Android 16 QPR2, BE4B.251210.005 | 2 |
| 37.0 `google_apis` | Android 17, CE2A.260420.051.A3 | 68 (26 and 37 on a first pass straight after boot in the two runs, 68 on a second) |

No ARM image could be run: GitHub's arm64 Linux runner has no `/dev/kvm`, and an x86_64 host cannot run an arm64 image
of these versions. No real Android 16 phone was available.

## The route changed: CrabbyAvif in the app's own process

- Through Android 15, Skia's HEIF codec asks the media server's HEIF decoder (`libheif.so`): the logcat shows the HEVC
  decoder created in the media server's process.
- On Android 16 the HEVC decoder is created in the app's own process through the NDK's MediaCodec. AOSP's
  `android16-release` registers Skia's CrabbyAvif codec ahead of its HEIF codec, and CrabbyAvif is built with its `heic`
  feature, under which `heic`, `heix` and `mif1` count as its own brands. So every iPhone HEIC goes to CrabbyAvif.
- Android 17's image has no `libheif.so` at all; HEIC is again decoded in the app's own process. `media.avif.crabbyavif`
  is unset on every image.

## It fails on the gain map, which the HEVC decoder cannot read

- Apple's gain map is a grid of HEVC tiles in **Format Range Extensions (profile 4), monochrome (4:0:0)**; the picture
  itself is Main Still Picture, 4:2:0.
- On Android 16 CrabbyAvif decodes the picture's tiles, then the gain map's: Android's software HEVC decoder stops with
  "Fatal error in decoder 0x40da", and the emulator's own HEVC decoder fails on the header the same way.
- hwui's ImageDecoder extracts the gain map after the picture and treats its failure as the decode's: "getPixels failed
  with error invalid input". BitmapFactory and BitmapRegionDecoder try the same gain map, fail, and drop it silently:
  they decode all 68 on every Android 16 image.
- **The copies prove it.** Without the `tmap` item (Apple's own gain-map image still there), without the gain map at
  all, and bare, all 68 decode on Android 16 and 16 QPR2, every one. Only the ISO gain map, which iOS 18 and later
  write, sets it off: a HEIC from iOS 14–17, with Apple's gain-map image alone, would decode.
- The first run's copies kept the `tmap` brand with no `tmap` item, and CrabbyAvif refused them at once ("Failed to
  create image decoder with message 'invalid input'"); the brand is now rewritten.
- Android 17 decodes the picture's tiles only, never the gain map's (the logcat of three HEIC): no bitmap carries a gain map, and nothing fails on it.
- No public or hidden setter of ImageDecoder turns the gain map off (`methods.txt`: only Bitmap's gain-map members).
  Two public settings skip it, as hwui's source says: a post-processor (`setPostProcessor`) and
  `MEMORY_POLICY_LOW_RAM`. Both decode all 68 on Android 16; LOW_RAM decodes opaque pictures to RGB_565 and reads 0.23
  from Magick.NET even on Android 15, so it is no use.

## Why the panoramas, and every HEIC on Android 17, read differently

When sRGB is asked for, the CrabbyAvif route labels the picture's Display P3 values as sRGB instead of converting them.

| ImageDecoder, against Magick.NET (68 HEIC) | Android 15 | Android 16 and 16 QPR2 | Android 17 |
|---|---|---|---|
| sRGB asked for (as Trovolve does) | 0.045 / 0.177, verdict 59 of 59 | 2 decode: 0.53, 0.95 | **0.455 / 3.948**, verdict **35 of 59**, 42 over 0.40 |
| sRGB asked for, with a post-processor | 0.045 / 0.177 | 68 decode: 0.455 / 3.948, 35 of 59 | 0.455 / 3.948, 35 of 59 |
| **the decoder's own colour space, with a post-processor, then converted to sRGB by Android** | 0.047 / 0.178, 59 of 59 | **0.047 / 0.178, 59 of 59**, 0 over 0.40 | **0.047 / 0.178, 59 of 59** |

(affLuma median / max; the verdict is Magick.NET's against the capture's iPhone JPEG, read through the same image.)

- Asked for nothing, the bitmap comes back labelled Display P3 with the right values; Android's own conversion
  afterwards (drawing it into an sRGB bitmap) reads within 0.002 of Android 15. On Android 15 the same way reads 0.047
  too, so it is one way for every version.
- `matrix_check.py` on the signatures: Magick.NET's reading with its Display P3 values taken as sRGB explains the
  sRGB-asked readings (Android 17: 0.455 down to 0.209 median, mean levels within 0.15; the panoramas on Android 16:
  0.213 / 0.254, mean levels within 0.05). Another YCbCr matrix or range (BT.709, BT.2020, limited) makes it worse.
- Sharpness through the converting way is within 0.2% of Magick.NET.
- The decode takes about as long either way on the emulator (median 650 ms against 661–687 ms).

## What this means for Trovolve

Today's Android analyzer (ImageDecoder, software, `setTargetColorSpace(sRGB)`) decodes none of an iOS 18+ HDR HEIC on
Android 16, and on Android 17 decodes it with colours that break Magick.NET's verdict on 24 of 59 pairs. The way
measured to work on 15, 16, 16 QPR2 and 17 alike:
1. ImageDecoder, software memory, **no target colour space**, and a post-processor that changes nothing (so Android 16
   does not extract the gain map);
2. Android's own conversion of the decoded bitmap to sRGB afterwards (as ADR 0003's guard already converts nclx).

BitmapFactory also decodes every one, but it does not turn the picture upright, its gain-map failure is silent, and its
colours were the sRGB-labelled ones (+2.06 blue as on Android 17); its measures here are not upright and are not scored.

Should a HEIC still fail on some phone (a decoder that refuses the picture itself, not the gain map), the PC route of
issue 48 fits: byte-for-byte copies and the iPhone's HEIC and JPEG paired by metadata, the rest waiting with a note.
That is Jamie's decision.

## Not checked

- A real Android 16 or 17 phone: its HEVC decoder is the maker's hardware one first, which may read a monochrome
  Range Extensions gain map, or may refuse the picture itself.
- ARM system images (no KVM on GitHub's arm64 runner).
- MediaMetadataRetriever and ExifInterface on HEIC: both need an app's Context, which `app_process` lacks.
- The nclx twins through the converting way on Android 16 and 17, and the colour space CrabbyAvif reports for them.
- Why Android 17 failed some HEIC on a first pass straight after boot (42 of 68 in one run, 31 in the other) and none on
  a second.
