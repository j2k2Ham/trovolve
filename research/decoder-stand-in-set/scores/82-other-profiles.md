# Other colour profiles and the other formats (issue #82, 2026-12-21)

ADR 0003's bar (Magick.NET's verdict on every pair, a pair within 2% of a limit allowed to differ at most 1 in 1,000;
same-capture pairs within 0.40; sharpness within 10%) had been met on HEIC, JPEG and one PNG, all in sRGB or Display P3.
This measures the profiles and formats the scan also takes in.

## The copies

58 copies of five originals, made on the M2 Mac by `other82/Program.cs` (Magick.NET Q16, relative colorimetric, no black
point compensation, from each original's own Display P3 profile), on the pre-release as `other-copies.zip`
(`other82/OTHER-SHA256SUMS`; `other82/check_other.py` finds no location in any). Sources: the HEIC 3043, 3044 and 3049
(3044 and 3049 the colourful ones), 3137 (blurred) and the burst's JPEG 3080.

| Folder | Kind | Sources | Size |
|---|---|---|---|
| `other/profiles` | JPEG, quality 92, EXIF kept: Adobe RGB (1998) (`adobe`), ProPhoto RGB (macOS's ROMM RGB, v4, `prophoto`), ICC v4 sRGB (matrix, Compact-ICC-Profiles, CC0, `srgb-v4`), the ICC's own table-based v4 sRGB (`sRGB_v4_ICC_preference.icc`, mAB/mBA tables, Lab PCS) written relative colorimetric (`lut`) and perceptual (`lut-perceptual`), and Adobe RGB marked by EXIF alone (colour space uncalibrated, interoperability index R03, no ICC; `adobe-exif`) | all five | whole |
| `other/profiles` | TIFF, Zip, with an EXIF directory carrying the capture time: Adobe RGB at 8 bits (`adobe-8`), ProPhoto RGB at 16 bits (`prophoto-16`) | 3044, 3080 | half |
| `other/formats` | GIF (sRGB, 256 colours, Floyd-Steinberg, no profile), BMP (sRGB, 24-bit BITMAPINFOHEADER), TIFF sRGB 8-bit with its profile (`srgb-8`), TIFF Display P3 16-bit (`p3-16`), WebP lossy (quality 85, sRGB, no profile), WebP lossless (Display P3 kept). EXIF kept where the format holds it (TIFF, WebP); GIF and BMP carry no capture time | 3043, 3044, 3137, 3080 | half |

The `lut` copies were asked for as relative colorimetric; every decoder reads such a file by the profile's perceptual
table (its header's intent), which puts it 4–6 grey levels darker than it was written, so `lut-perceptual` separates
the profile's own effect from the decoders'.

## The routes

Every picture of the set (237: the 179 of #61 and the 58 copies), decoded whole and reduced by Trovolve's `Pixels`, with
Trovolve's code at 6eb3e31 (`.github/workflows/research-other-profiles.yml`, run 50843056412), scored by `StandIn score`
(`STANDIN_REF=magick`, `STANDIN_SAME=0.40`) and `StandIn other`.

| Name | Route |
|---|---|
| `magick` | Magick.NET as the tests have it, on GitHub's Windows (the same on GitHub's Mac and the M2: 0.000 apart on every file) |
| `wicown` | ADR 0003 on Windows: WIC decodes, Trovolve converts a matrix ICC profile itself, anything else goes to WIC's transform (`WicProbe` `wicown`). Windows Server 2025 (10.0.26100) |
| `wic` | WIC alone, as `WicPictureDecoder` at 6eb3e31 does |
| `imageio` | Trovolve's `ImageIOPictureDecoder` on GitHub's macOS 26.7.3 (arm64, Xcode 26.6); `imageio-swift` the same |
| `ios-simulator` | `ios/decode.swift` on an iPhone 17 Pro simulator |
| `imageio-m2` | Trovolve's decoder on the real M2 MacBook Air (macOS 27.3) |
| `android-NN-adr` | ADR 0003 on Android 11, 14 and 16: the converting way (`Probe76 conv`) for every file but a HEIC, which is #73's measure through Trovolve's own reader around MediaCodec at the same code; Android 17 `android-37-conv` (#76: the converting way reads a HEIC as Magick.NET does there). `-id` is today's way |

GitHub's Windows has neither the HEVC nor the WebP extension: WIC read no HEIC (68) and no WebP (8, "component not
found", 0x88982F8B), so there the copies are judged against the iPhone's JPEG of each capture and the burst's JPEG 3080.
No Android, 11 to 17, decodes TIFF ("invalid input"): 12 of 12 fail.

## Against the bar

Pairs holding a copy (12,035 where everything decodes):

| Route | Verdict unlike Magick.NET's | of them within 2% of a limit | Same-capture pairs over 0.40 where Magick.NET's is within | Sharpness outside 10% |
|---|---|---|---|---|
| `wicown` (Windows, ADR 0003) | 52 of 6,775 | 0 | 0 (51 the other way) | 0 |
| `wic` (WIC alone) | 92 of 6,775 | 3 | 69 | 0 |
| `imageio` (GitHub's Mac) | 3 | 2 | 0 | 0 |
| `ios-simulator` | 1 | 1 | 0 | 0 |
| `imageio-m2` (real M2) | 4 | 2 | 0 | 0 |
| `android-30-adr` | 2 of 9,269 | 0 | 1 (0.405, two copies) | 0 |
| `android-34-adr`, `android-36-adr`, `android-37-conv` | 0 of 9,269 | – | 0 | 0 |

Every pair, copies or not (27,966): `wicown` 52, `imageio` 3, `ios-simulator` 1, `imageio-m2` 5 (one the burst pair of
#68), Android's ADR routes 2 (API 30) and 0. Sharpness: every copy within 10% on every route (WIC's fallback on the
table-based profile 1.008–1.091, the rest within 2%); the same four pictures under the blurry limit of 170 as through
Magick.NET.

**What differs:**

1. **The table-based profile on Windows.** WIC's transform, the fallback for any profile that is not a matrix one, reads
   the `lut` and `lut-perceptual` copies 0.77–1.41 from Magick.NET (median 0.77 and 1.03), where ImageIO (0.25–0.36) and
   Android (0.10–0.21) stay close. All 52 of `wicown`'s differing pairs hold a `lut-perceptual` copy: WIC reads it 0.28–0.40
   from its original, a duplicate; Magick.NET, ImageIO and Android 0.58–1.07, a similar shot. Android 11's two and one of
   the M2's are pairs holding a `lut-perceptual` copy too, at 0.45–0.48 against Magick.NET's 0.55–0.65.
2. **Apple's hardware JPEG against a lossless copy, with no capture time on either side.** A BMP (read in software) and
   the stripped JPEG of the same capture (read by the JPEG hardware) are 0.195 and 0.199 apart through Magick.NET, under
   the 0.2 limit for two files with no capture time; GitHub's Mac reads them 0.28 and 0.31, the M2 0.25 and 0.28, the
   simulator 0.22 (one of them). The JPEG shift of #64 and #68 cancels between two JPEGs, not between a JPEG and another
   format. One pair of each two is within 2% of the limit; the other (0.195) is not.
3. Within 2% of a limit only: the EXIF-only Adobe RGB copy of 3080 against the burst frame 3085 (gradNorm 2.006 and 1.98).

**Met on every route that decodes them:** Adobe RGB, ProPhoto RGB and ICC v4 sRGB, in JPEG and in TIFF at 8 and 16 bits;
GIF, BMP, WebP lossy and lossless, TIFF in sRGB and Display P3. Trovolve's own matrix conversion on Windows reads them
0.000–0.073 from Magick.NET (WIC alone 0.06–1.00, ProPhoto worst, as ICM does with Display P3 in #63). A 16-bit TIFF
reads 0.13 from Magick.NET on every route that reads it, Magick.NET-Q8 being the one at 8 bits. Android 11 reads ICC JPEGs
0.17–0.24 from Magick.NET (14 and later 0.01–0.07), with the same verdicts.

## What no decoder treats as a duplicate

Through Magick.NET and every other decoder alike (so the bar holds, but the copy is not found as one):

- **Adobe RGB marked by EXIF alone:** no route reads R03. Magick.NET, WIC (its EXIF colour context is not Adobe RGB for an
  uncalibrated colour space), ImageIO and Android all take the values as sRGB: 1.47–3.26 from the original, a similar shot.
- **The table-based profile:** `lut` 1.86–3.81 from the original through every decoder (similar, or not matched for 3044);
  `lut-perceptual` 0.58–1.07 but for WIC's 0.28–0.40.
- **A GIF of a colourful photo:** 256 colours put 3044's GIF 0.535 from its original through every decoder, a similar shot;
  the other three GIF 0.23–0.36, duplicates.

## Not measured

- WebP through Windows' WebP Image Extensions, and HEIC through Media Foundation, beside these copies: GitHub's Windows has
  neither. A Windows 11 PC has the WebP extension built in.
- How many pictures in Jamie's library carry each kind of profile: not run on Jamie's PC.
- What Android names each profile (`Probe76 try` stops at its HEIF box reader on a JPEG); its measures are unaffected.
- Real devices other than the M2; Android on a phone.
