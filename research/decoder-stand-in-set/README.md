# The decoder stand-in set

About 60 photos taken on purpose to measure the Mac, iPhone and Android decoders against corrected WIC and Magick.NET (wayfinder map #41, ticket #60; how they are measured: #57; scored: #61). The ground-truth set from Jamie's library stays on Jamie's PC; this set is of nothing private and may be public.

- **Taken:** 2026-12-01, on an iPhone 18 Pro Max, iOS 27.2.1, with location off.
- **Where:** the photos are not in git. They are one zip on the pre-release [`decoder-stand-in-set`](https://github.com/j2k2Ham/trovolve/releases/tag/decoder-stand-in-set): `decoder-stand-in-set.zip`, 155 files and `SHA256SUMS`, 567 MB.

```sh
gh release download decoder-stand-in-set --repo j2k2Ham/trovolve --pattern decoder-stand-in-set.zip
unzip decoder-stand-in-set.zip -d stand-in
python -I research/decoder-stand-in-set/check_set.py stand-in
```

## What is in it

| Folder | What | Files |
|---|---|---|
| `originals/` | Copied from the iPhone over a cable, as the iPhone holds them | 59 HEIC, 9 edited HEIC (`IMG_E…`) with their 9 `.AAE`, 15 JPEG, 3 MOV, 1 PNG |
| `iphone-jpeg/` | A JPEG the iPhone made from each HEIC capture, edited ones as edited, named by the capture (`IMG_3043.JPEG` is `IMG_3043.HEIC`'s) | 59 JPEG |

`iphone-jpeg/` was made on the iPhone by a Shortcut: **Select Photos**, **Convert Image** to JPEG with **Preserve Metadata**, at the Shortcut's own quality, then **Save to Photo Album**. **Transfer to Mac or PC: Automatic** would have been the natural way, but the iPhone sent this Windows 11 PC the originals under Automatic too. Each JPEG carries its HEIC's capture time to the millisecond and Display P3; the edited ones are the edited picture (3045, 3046, 3050 and 3051 were turned upright in the edit, so they are 4284 × 5712).

### The roles

| Role | Files |
|---|---|
| Single shots, not edited | 3043, 3044, 3049, 3052, 3056 |
| Edited (original HEIC, `IMG_E…` HEIC and `.AAE`) | 3045, 3046, 3047, 3050, 3051, 3053, 3054, 3055, 3057 |
| Panoramas (EXIF CustomRendered 6) | 3058, 3059 |
| Two shots a moment apart (similar, not duplicates) | 3060/3061, 3062/3063, 3064/3065, 3066/3067, 3068/3069, 3070/3071, 3072/3073, 3074/3075 |
| A video | 3076 (MOV, 1.7 s, 4K) |
| A burst, 14 JPEG frames with one burst id | 3077–3090 |
| Live Photos (HEIC and MOV) | 3091, 3093 |
| Sharp shots on their own | 3094, 3095, 3109, 3112, 3113, 3136 |
| Blurred, then sharp, of the same scene | 3137→3138, 3139→3140, 3141→3142, 3143→3144, 3145→3146 and 3147 |
| Blurred, with the sharp shot paired by eye (not confirmed by the photographer) | 3127→3130, 3126→3132, 3125→3134, 3124→3111 |
| A screenshot (the Calculator) | 3148 (PNG) |
| A JPEG with no capture date | 3025 |

Every HEIC capture paired with its file in `iphone-jpeg/` is a duplicate pair: one capture saved twice (ADR 0002).

## Checked before publishing

- **No location in any file:** no EXIF GPS directory, no XMP or IPTC place, no QuickTime ISO 6709 position or location key (`check_set.py`, reading every byte). The same check found a location in 57 of 60 HEIC and 12 of 15 MOV files from a library taken with location on.
- **Nothing that names a person:** no owner, artist, serial number or comment but the screenshot's own "Screenshot". The files say the make, model, iOS version, lens and capture time; XMP in 3072 and 3073 holds only the capture time and the focus area.
- **Every JPEG matches its HEIC:** the same capture time to the millisecond, every one; read with `metadata/` (MetadataExtractor 2.9.3, one line per tag).

## The made copies

`made-copies.zip` on the same pre-release: 36 copies of 12 captures, made from the HEIC by Magick.NET as the ground truth's were (`StandIn make`): recompressed (quality 70, details kept), resized (half, quality 85, details kept) and stripped (turned into sRGB, 1600 px, quality 78, every detail removed, as messaging apps send). Checked for location like the rest; `MADE-SHA256SUMS`.

## Every decoder scored (#61, 2026-12-01)

The 179 pictures (videos and sidecars aside) measured as Trovolve measures them, every picture decoded whole and reduced by Trovolve's own `Pixels`, then judged by the measures of ADR 0002. Trovolve's code at `6eb3e31` on `feature/os-decoders`.

| Decoder | Where | How |
|---|---|---|
| Magick.NET, WIC, corrected WIC | Jamie's PC (Windows 11, HEVC Video Extensions) | `StandIn measure` |
| ImageIO on a Mac | GitHub's macOS 26.7 (arm64) | Trovolve's `ImageIOPictureDecoder`; `ios/decode.swift` built for the Mac gives the very same pixels |
| ImageIO on the iPhone simulator | the same Mac, iPhone 17 Pro simulator (Xcode 26.6) | `ios/decode.swift` built for the simulator, run by `simctl spawn` |
| Android's ImageDecoder | GitHub's Android 14 emulator (x86_64) | `android/Decode.java` through `app_process`, whole, software, sRGB |

Every decoder read all 179. The full report is `scores/61-every-decoder.md`; the measures are `measures-61.zip` on the pre-release.

**Against the bar of #57:**

1. **The same verdict as corrected WIC on every pair:** no decoder meets it, and the reason is WIC. Of 15,931 pairs, ImageIO (Mac and simulator), Android and Magick.NET each differ from corrected WIC on the same 15, and agree with one another on all of them. 12 are the stripped copies of three colourful photos: a duplicate through every other decoder (affLuma 0.18–0.26), a similar shot through WIC (0.53–0.82). The other 3 are an edited version just over or under the similar limit (gradNorm 1.96 against 2.0–2.1).
2. **Every same-capture pair within 0.35:** ImageIO on the Mac 0 of 167 over (max 0.341); the simulator, Android and Magick.NET 1 over each, the same pair (an edited HEIC and the iPhone's JPEG of it, 0.37–0.40); corrected WIC 12 over, the stripped copies above.
3. **The nclx files no further off than the rest:** not measurable. Every HEIC in the set carries an ICC profile (Display P3); iOS 27.2's edits do too. The set has no nclx 12/1/6 file.
4. **Sharpness within 10% of Magick.NET:** every decoder, on every picture (Android and the simulator within 0.5%, the Mac 1.1%, WIC 7.8%). The same four pictures fall under the blurry limit through every decoder.

**The same file through two decoders** (affLuma, median / max): Android and Magick.NET 0.013 / 0.18; the simulator and Magick.NET 0.055 / 0.19; WIC and every other decoder about 0.23 (the Mac 0.30) / 0.85–0.89, the worst a colourful photo with a Display P3 profile, while on the same picture with no profile (its stripped copy) WIC reads as Magick.NET and Android do (0.000); ImageIO on the Mac about 0.29 from every other decoder on every picture, profile or none (0.28–0.31), but none on the simulator on the same machine.

## WIC and Display P3 (#63, 2026-12-02)

WIC's colour transform is Windows' older colour engine (ICM), which pulls strongly saturated colours inward and lightens
them, inside sRGB as well as just outside it, where every other decoder converts by the profile's matrix and clips; the
rendering intent, the 16-bit path and the tone curves are not the cause. With Trovolve converting the embedded profile
itself, WIC gives Magick.NET's verdict on all 15,931 pairs, the same file 0.017 from Magick.NET (median, from 0.224), and on
the ground truth the same counts as corrected WIC (356 of 361 duplicates, 2 of 993 similar pairs called duplicates). What
is left is WIC's HEIF decoding: a HEIC 0.21 from every other decoder (median), a JPEG 0.012. In `scores/63-wic-display-p3.md`.

## ImageIO's shift on the Mac (#64, 2026-12-02)

The Mac's 0.29 is JPEG only: Apple silicon's hardware JPEG decoder, which ImageIO uses for every JPEG on GitHub's
Apple-silicon Mac (a virtual machine handing JPEG to the host's decoder). HEIC reads as everywhere else; the Intel Mac and
the iPhone simulator decode JPEG in software and agree with the rest. Asking for no hardware
(`kCGImageSourceUseHardwareAcceleration`, private API) on the thumbnail call reads as the simulator does, at about 1.6 times
the time per JPEG. In `scores/64-imageio-shift.md`.

## WIC's HEIC (#67, 2026-12-02)

With colour converted alike, WIC still reads a HEIC 0.21 from the others (a JPEG 0.012). As decoded, WIC rounds each
channel down where libheif rounds to nearest, and smooths chroma between samples (a 3 × 3 filter, fitted on test HEIC
with random colour blocks) where libheif and the others repeat each sample; tiles and rotation play no part. No
correction of WIC's 8-bit output closes the gap: rebuilt pixels match libheif's far more often, but the median affLuma
does not move. libheif's pixels on Windows would need the YCbCr of Media Foundation's HEVC decoder, converted by
Trovolve. In `scores/67-wic-heic.md`.

## Media Foundation (#69, 2026-12-02)

A HEIC read by a HEIF reader of Trovolve's own, its tiles decoded by Media Foundation's HEVC decoder (from the HEVC Video
Extensions) and made into RGB as libheif does, gives libheif's pixels (95–100% of values exactly, the rest by one level).
Through the whole pipeline a HEIC reads 0.026 from Magick.NET (from WIC's 0.214), with Magick.NET's verdict on every
stand-in pair; on the ground truth 360 of 361 duplicates (Magick.NET 360), iPhone HEIC/JPEG pairs at most 0.24 apart, the
same false matches. HEVC decoding takes 250–470 ms a picture, against WIC's 365–824 ms whole. In
`scores/69-media-foundation.md`.

## nclx twins (#65, 2026-12-02)

The ground truth's 237 nclx 12/1/6 HEIC are all Photos' edits saved on iOS 17.1 to 17.4.1; no camera original is nclx, and
iOS 27's edits carry an ICC profile. So the set's own 68 HEIC are rewritten with the primary picture's Display P3 profile
replaced by an nclx box, the HEVC data untouched: 12/1/6 (as iOS 17 wrote), 12/13/6 (P3 with the sRGB curve) and 1/13/6 (a
control). libheif decodes all 204 to the original's very samples; WIC reads the 12/1/6 twins 8 to 13 levels lighter, as it
did Apple's nclx files. In `scores/65-nclx.md`.

## nclx twins through every decoder (#70, 2026-12-02)

ImageIO (the Mac and the simulator) reads the colour box, not the HEVC stream's VUI, and gives a 12/1/6 twin the very Display P3
profile of the original: every 12/1/6 and 12/13/6 twin reads exactly as its original, the 1/13/6 control as sRGB. ADR 0002's
rendering is ImageIO's. Android's ImageDecoder (API 34) and Magick.NET as the tests have it ignore an nclx box and take the
values as sRGB, even 12/13/6, so 24 of 59 HEIC/JPEG duplicates become similar shots through them. Media Foundation with the
rendering added reads every twin as the original. In `scores/70-nclx-decoders.md`; the measures are `measures-70.zip` on the
pre-release.

## Files here

- `SHA256SUMS`, `MADE-SHA256SUMS`: each file of the set and of the made copies by its path in the zip.
- `fetch.sh`: fetches both zips from the pre-release and checks them.
- `check_set.py`: checks an unpacked set against `SHA256SUMS` and for any location.
- `metadata/`: prints every metadata tag of every file in a folder (`dotnet run -c Release -- <folder>`).
- `score/`: `StandIn`, which makes the copies, measures a decoder and scores them (`-p:TrovolveCode=<a checkout of feature/os-decoders>`); on Windows also WIC's colour step swapped (`WicProbe.cs`: `wic16`, `wic8`, `wicraw`, `wicown`, `wicownc`), and `pixdiff`, `intents` and `grid` to compare its pixels (#63). `STANDIN_REF` names the decoder `score` holds the rest to.
- `groundtruth63/`: the ground truth's measures again with Trovolve's own colour conversion (#63); the ground truth stays on Jamie's PC.
- `ios/decode.swift`, `android/Decode.java`, `android/measure.sh`: the platforms' own decoders, as Trovolve calls them.
- `mac64/probe.swift`: ImageIO's decoding paths and known colour patches (#64), run by `.github/workflows/research-imageio-shift.yml`; `research-imageio-headers.yml` looks for the hardware key in the SDKs.
- `heic67/synth.swift`: test HEIC with random 2 × 2 colour blocks, written on GitHub's Mac (`research-heic-synth.yml`), for fitting WIC's chroma upsampling (#67); `score/` has the comparisons (`heicdiff`, `lumadiff`, `rebuild`, `fitchroma`, `emulate`, `steps`, `tiles`, `phases`; WicProbe's `wicownr`, with `STANDIN_CHROMA`).
- `score/HeifFile.cs`, `score/MfHevc.cs`: the HEIF reader and Media Foundation's HEVC decoder (#69, Vortice.MediaFoundation in this tool only); `mfdiff`, `gt69` and WicProbe's `mfown` measure them.
- `nclx/`: `make_nclx.py` makes the nclx twins from the set (`NCLX-SHA256SUMS`), `check.cs` decodes them through libheif against the originals (`dotnet run check.cs -- <originals> <twins>`), `colour_boxes.py` names the colour box of each HEIC's primary picture (#65); `colour_of.swift` and `ColourOf.java` print the colour space ImageIO and Android give each picture, `measure-android.sh` runs the emulator's part, and `score/NclxScore.cs` (`StandIn nclx`) scores the twins (#70, `.github/workflows/research-nclx.yml`).
- `other82/`: issue #82's copies in other colour profiles and formats: `Program.cs` makes them (Magick.NET Q16),
  `OTHER-SHA256SUMS` and `check_other.py` check them, `measure-android.sh` measures them on the emulator; `StandIn other`
  scores them (`.github/workflows/research-other-profiles.yml`). `StandIn` reads TIFF, GIF, BMP and WebP too.
- `count87/count.py`: how many pictures of each format and colour description a library holds, counts only (#87).
- `scores/`: what each scoring found.
- `.github/workflows/research-decoder-stand-in-set.yml`: the Mac, simulator and emulator runs.

When the decoders are built the set moves into `Trovolve.Tests` as the lasting decoder check (#57).

## ImageIO on a real Mac (#68, 2026-12-20)

On a real MacBook Air (M2, macOS 27.3) ImageIO reads HEIC and JPEG alike about 0.24 from Magick.NET (red and blue darker,
green lighter), where GitHub's VM shifted JPEG only; asking for no hardware fixes JPEG and not HEIC. Against ADR 0003's bar,
Trovolve's decoder differs from Magick.NET on 1 of 15,931 pairs (two burst frames at gradNorm 1.99 and 2.00), keeps every
same-capture pair within 0.40 (max 0.293) and sharpness within 0.6%. In `scores/68-imageio-real-mac.md`.

## ImageIO on a real iPhone (#78, 2026-12-21)

On a real iPhone 18 Pro Max (iOS 27.2.1), through `mac64/probe.swift`'s decoding in a small app (`ios78/`), ImageIO reads
HEIC and JPEG alike about 0.24 from Magick.NET, as the M2 does, but from the other side in green, so the iPhone and the M2
read the same file about 0.25 apart; asking for no hardware fixes JPEG, not HEIC. Against ADR 0003's bar Trovolve's way
differs from Magick.NET on 0 of 15,931 pairs, keeps every same-capture pair within 0.40 (max 0.266) and sharpness within
1.3%. Flat colours read a level darker through the iPhone's hardware. In `scores/78-imageio-real-iphone.md`.

## Other colour profiles and formats (#82, 2026-12-21)

58 copies of five originals (`other-copies.zip` on the pre-release, made by `other82/`): JPEG in Adobe RGB, ProPhoto RGB,
ICC v4 sRGB, the ICC's table-based v4 sRGB (relative and perceptual) and Adobe RGB marked by EXIF alone; TIFF in Adobe RGB
(8-bit) and ProPhoto RGB (16-bit); GIF, BMP, TIFF at 8 and 16 bits and WebP lossy and lossless. Scored with the rest of the
set through every route of ADR 0003 against Magick.NET. The matrix profiles, in JPEG and TIFF, and GIF, BMP and WebP meet
the bar on every route that decodes them, Trovolve's own conversion on Windows reading them within 0.073 of Magick.NET.
Two things do not: WIC's transform, Windows' fallback for a profile that is not a matrix one, reads the table-based profile
0.8–1.4 from Magick.NET and splits 52 pairs; and Apple's hardware JPEG splits a BMP from the stripped JPEG of the same
capture at the 0.2 limit for two files with no capture time (GitHub's Mac, the M2, once the simulator). No Android decodes
TIFF; GitHub's Windows has no WebP codec. No decoder, Magick.NET included, reads R03, so an EXIF-only Adobe RGB copy is a
similar shot everywhere. In `scores/82-other-profiles.md`; the measures are `measures-82.zip` on the pre-release.

## WebP on Windows 11, and the library's formats and profiles (#87, 2026-12-21)

On Jamie's PC, with the HEVC, HEIF and WebP extensions, ADR 0003's Windows route reads the WebP copies 0.014 from
Magick.NET at the median (0.023 at most) and differs from Magick.NET on 64 of 27,966 pairs, every one holding a
table-based copy (#82's finding); HEIC 0.026, JPEG 0.013. Phone Pictures and the external disk (48,862 pictures,
counted by `count87/count.py`, counts only) hold HEIC, JPEG, 593 PNG and 8 GIF, no TIFF, BMP or WebP; Display P3
and sRGB profiles mostly, 23 Adobe RGB (read 0.018 from Magick.NET by Trovolve's conversion), 239 nclx, none by EXIF's
R03; 43 JPEGs (0.09%) carry a table-based profile, every one Apple's Wide Color Sharing Profile, which WIC's transform
reads 0.44 (Phone Pictures) and 0.82 (the disk) from Magick.NET at the median, 1.23 at most. In `scores/87-windows-webp-and-library.md`; the measures are
`measures-87.zip` on the pre-release.

## Apple's sharing profiles (#93, 2026-12-21)

ImageIO's public option `kCGImageDestinationOptimizeColorForSharing` writes Apple's Wide Color Sharing Profile, the
library's one table-based profile (#88), into a colourful Display P3 JPEG or PNG, on macOS 27.3 and iOS 27.3 alike; a
colourful HEIC gets a new table-based profile instead, Apple Poppy Output Profile (ICC v4, output class, the same `mAB`
A2B tables plus `mBA` B2A tables); anything within sRGB becomes sRGB. Eight copies made so in the iOS simulator (five
Wide Color Sharing, three Poppy), and four by Mail, are `sharing-copies.zip` on the pre-release (`other/sharing/`,
`sharing93/SHARING-SHA256SUMS`, no location, owner or serial number), each a duplicate of its original through
Magick.NET (affLuma 0.160–0.317). On a real iPhone (2026-12-23) Mail's **Large** writes Poppy into a half-size JPEG; Mail's Actual Size, Messages and the cable to a Mac keep Display P3 (Messages and the cable the HEIC itself). Four Mail copies join the eight (`mail-large`), each a duplicate through Magick.NET (0.242–0.308). AirDrop and the cable to Windows are not tried. In
`scores/93-sharing-profile.md`; `sharing93/` has the tool and the profile readers.
