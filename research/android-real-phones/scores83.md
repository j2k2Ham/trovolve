# Issue #83: Trovolve's Android route on real phones

Measured in Firebase Test Lab on 2026-12-22 with `Measure83` (the emulator's own probes from issues #73, #76 and #84, run
unchanged on the phone; see the top of `probe/src/androidTest/.../Measure83.java`), scored by `m83/score83.py` with
Trovolve's code at 6eb3e31, the commit every emulator measure of the decoder map used. The measures are `measures-83.zip`
on the pre-release `decoder-stand-in-set`, its `report.md` the whole scoring.

| | Pixel 5 | Galaxy S24 | Galaxy A03s |
|---|---|---|---|
| Android | 11 (API 30), Google's release build | 16 (API 36), Samsung's | 13 (API 33), Samsung's |
| Chip, memory | Qualcomm (Snapdragon 765G), 7.3 GB | Qualcomm SM8650, 6.9 GB | MediaTek MT6765, 2.7 GB |
| Run | 51160927742, all of it in 18 min | 51160927742, all of it in 27 min | 51160927742: 33 HEIC with hardware and twins in the 36 min; 51171628704: the 48-megapixel HEIC, all 179 pictures, and 58 HEIC through the fallback, in 38 min |

Scored together in run 51182865155. A virtual Android 14 phone in Test Lab (run 51148911394, scored in 51159406981)
checked the whole chain first.

## The questions of issue #83

**Has the phone the software HEVC decoder the reader asks for?** Yes, all three: `c2.android.hevc.decoder`, found by its
properties (software-only, not an alias), on Android 11 too, where GitHub's Android 11 emulator has none. It takes Main
and Main Still only, up to 4096 × 4096 (1920 × 1088 on the A03s). Beside it: Qualcomm's `c2.qti.hevc.decoder` (Main,
Main10, HDR10, up to 8192) on the Pixel 5 and S24; MediaTek's `c2.mtk.hevc.decoder` (Main, up to 2048) on the A03s.

**Does a HEIC read as on the emulator, to ADR 0003's bar?** Yes, exactly.
- The reader around the software decoder gives the very measures the emulator's reader gave (issue #73), signature, hash
  and sharpness, on every HEIC original measured: 68 of 68 on the Pixel 5 and S24, 68 of 68 on the A03s's second run.
- The maker's hardware decoder gives the software decoder's YCbCr sample for sample on every original compared (68 on the
  Pixel 5, 68 on the S24, 33 on the A03s).
- Over the 179 pictures through ADR 0003's route (the reader for HEIC, ImageDecoder the converting way for the rest),
  against Magick.NET (`STANDIN_REF=magick`, `STANDIN_SAME=0.40`), each phone: Magick.NET's verdict on all 15,931 pairs;
  every same-capture pair within 0.40 (worst 0.399 on the Pixel 5, 0.384 on the S24, 0.276 on the A03s); sharpness within
  1% (0.990 to 1.005 of Magick.NET's); the same four pictures blurry as through Magick.NET.
- The 204 nclx twins through the reader read exactly as their originals (12/1/6, 12/13/6) or as their values (1/13/6),
  and keep Magick.NET's verdict against their iPhone JPEGs: 59 of 59 for the P3 twins on the Pixel 5 and S24 (the A03s
  reached no JPEG in its first run, and no twin in its second). The 1/13/6 twins, read as their values, sit about 0.46
  from their JPEGs, near the 0.5 limit: 59 of 59 on the S24, 58 of 59 on the Pixel 5, whose JPEGs read darker (below).

**How long does a picture take, one at a time?** HEVC decoding of a 24-megapixel iPhone HEIC by the software decoder:
median 0.93 s on the Pixel 5, 0.95 s on the S24, 4.2 s on the A03s. The probe's YCbCr to RGB, in plain Java with doubles
(issue #73's), takes most of the rest: whole, 2.6 s, 5.3 s and 22 s; Trovolve's conversion is to be C# with SIMD (ADR
0003) and was not measured. A 24-megapixel iPhone JPEG through ImageDecoder, read out pixel by pixel in Java: 1.0 s,
0.97 s, 7.2 s. Reducing to 512 (Trovolve's `Pixels` in Java): 0.14 s, 0.17 s, 0.85 s.

**How much memory, and does a 48-megapixel HEIC fit?** It fits on all three, the 2.7 GB A03s included. An 8064 × 6048
iPhone-shaped HEIC (`m83/make48.py`, 192 tiles) through the reader: the HEVC decoder 3.3 s, 2.2 s and 10.1 s; whole 4.7 s,
7.3 s and 21 s; the process's resident memory at most 428, 441 and 351 MB, holding the YCbCr, the RGB whole (145 MB) and
the reduction in Java's heap (512 MB with `largeHeap` on each; Trovolve's C# arrays are in .NET's heap, which that limit
does not cover). Its measures against Magick.NET: perceptual hash 0 bits apart, sharpness ratio 1.000. The same file
through ImageDecoder decoded too, at 544 to 812 MB.

**What colour space does the maker's ImageDecoder report for the fallback?** As on the emulator (issues #72, #76): the
header says sRGB for every nclx twin, 12/x/6 included, and Display P3 for an ICC original and for every iPhone JPEG, on the
Pixel 5 and the S24, both passes; the bitmap the same. So ADR 0003's guard fires on the P3 twins only, converts once, and a
P3 twin then reads as its original (0.005 median). The A03s reported Display P3 for its 58 originals; it did not reach the
twins through the fallback.

## Beside the questions

- **Android 11 reads JPEG darker.** Through the converting way, every JPEG on the Pixel 5 (iPhone JPEGs, made copies,
  originals, all Display P3) reads 0.15 from Magick.NET (median; max 0.24), about 0.15 of a level darker in each channel,
  where the S24 and A03s read them at 0.01 to 0.02 (the A03s's worst 0.25). It meets the bar, but the HEIC and JPEG of one
  capture then sit up to 0.399 apart against 0.40. Not known: whether the decoder or the conversion to sRGB moves them, as
  every JPEG in the set carries Display P3.
- **The fallback for HEIC on Android 11 is as issue #73 found it**: on the Pixel 5 an ICC original reads 0.70 from
  Magick.NET (25 of 59 verdicts against its JPEG), an nclx P3 twin 1.01; the guard changes nothing there. On the A03s
  (Android 13, Samsung) 57 of 58 originals read as on the S24 (0.047 median) and one 0.63 off, a verdict changed. ADR
  0003's choice of the reader on every Android from 11 stands on real phones.
- **Issue #84's tiles** (Pixel 5 and S24; the A03s did not reach them): Qualcomm's hardware decoder decodes a Main10 4:2:0
  tile (`g420s`, Android CTS's 10-bit HEIC) but hands back 8-bit YUV_420_888, and refuses 4:2:2 and 4:4:4 (CodecException
  on the Pixel 5, a stalled output on the S24); it takes 5712-wide tiles on both and a 5712-wide single image on the S24.
  The software decoder takes only the 8-bit 4:2:0 tiles, and refuses anything wider than 4096 at configure, where
  GitHub's emulator's `OMX.google.hevc.decoder` took 5712. Whether the 8-bit samples from a Main10 tile are libheif's was
  not measured, nor ImageDecoder on cameras' 10-bit files on a real phone.

## Not checked

- The A03s's tiles and its fallback on the twins (out of time); any phone with an Exynos or Tensor chip; Android 12, 14,
  15 or 17 on a real phone.
- Trovolve's own C# reader and SIMD conversion on a phone, and a whole first scan against ADR 0003's 1.5 times.
- The phones' photo libraries: every picture was the stand-in set's, in the probe's own storage.
