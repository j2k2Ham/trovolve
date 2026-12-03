# Issue #76: the colour space Android 15, 16 and 17 report for an nclx HEIC, through the converting way

Run by `.github/workflows/research-nclx-android16.yml` with the tools in `nclx76/`, on GitHub's Android emulator
(`google_apis`, x86_64): run [47102774841](https://github.com/j2k2Ham/trovolve/actions/runs/47102774841), the tools at
ab8cefa. The measures are `measures-76.zip` on the pre-release.

- The 68 HEIC originals, their 204 nclx twins (`nclx/make_nclx.py`, checked against `nclx/NCLX-SHA256SUMS`) and the 59
  iPhone JPEGs, on API 35 (Android 15, AE3A.240806.043), 36 (Android 16, BE2A.250530.026.F3), 36.1 (Android 16 QPR2,
  BE4B.251210.005) and 37.0 (Android 17, CE2A.260420.051.A3).
- `Probe76.java` decodes three ways:
  - **conv**, issue #74's converting way: ImageDecoder, software memory, no colour space asked for, a post-processor that
    changes nothing, then Android's own conversion of the bitmap to sRGB;
  - **guard**: conv, then ADR 0003's guard on the result: when the header (`ImageInfo.getColorSpace()`) reports sRGB and
    the primary picture's colour box is nclx naming primaries 12, the values are taken as Display P3 and converted to
    sRGB. Here Android's `ColorSpace` conversion stands in for Trovolve's shared C# matrix conversion. If the decoder had
    already converted, this would convert twice, as Trovolve would;
  - **id**, today's way (sRGB asked for), on 36.1 and 37.0 only.
- It reads the primary's colour box as Trovolve's HEIF reader would (pitm, ipco, ipma), and says the header's and the
  bitmap's colour space for every HEIC, twice: once straight after boot and once after.
- `score76.py` scores against Magick.NET's measures of issue #70 (measures-70's `magick.jsonl`). The yardstick is ADR
  0003's rendering read by Magick.NET:
  - an original and a P3 twin (12/1/6, 12/13/6): Magick.NET's reading of the original. libheif decodes every twin to the
    original's very samples (issue #65), so this is Magick.NET given the Display P3 profile before its transform, as ADR
    0003 has the tests do;
  - a 1/13/6 twin: its values as they are, which is Magick.NET's own reading of the twin (it ignores an nclx box).

## The colour space each Android reports, through the converting way

The same on all four images, on both passes, for all 272 HEIC:

| | header | bitmap | the guard |
|---|---|---|---|
| originals (ICC Display P3) | Display P3 | Display P3 (Android converts it) | does nothing |
| 12/1/6 | sRGB | sRGB | converts |
| 12/13/6 | sRGB | sRGB | converts |
| 1/13/6 | sRGB | sRGB | does nothing (primaries 1) |

So CrabbyAvif on Android 16 and 17 ignores the nclx box exactly as the media server's HEIF decoder does on Android 11 to
15 (issue #72), whatever its source suggested. The header never says Display P3 for a twin, and the header and the
bitmap always agree, so the guard never converts twice.

## How each reads

Every picture's measures are byte for byte the same on API 35, 36, 36.1 and 37.0, through conv (347 of 347) and through
the guard (136 of 136). So one table holds for all four:

| converting way (affLuma median / max) | twin against its original, same way | against the yardstick | iPhone JPEG pairs: the yardstick's verdict / over 0.40 | sharpness against the yardstick |
|---|---|---|---|---|
| originals | | 0.047 / 0.178 | 59 of 59 / 0 | 0.998–1.001 |
| 12/1/6, no guard | 0.461 / 3.964 | 0.455 / 3.948, mean level −0.39 to +10.60 | 35 of 59 / 42 | 0.896–1.098 |
| 12/13/6, no guard | as 12/1/6 | as 12/1/6 | 35 of 59 / 42 | 0.896–1.098 |
| **12/1/6, with the guard** | **0.006 / 0.012** | **0.047 / 0.177**, mean level −0.15 to +0.10 | **59 of 59 / 0** | 0.998–1.001 |
| **12/13/6, with the guard** | as 12/1/6 with the guard | as 12/1/6 with the guard | **59 of 59 / 0** | 0.998–1.001 |
| 1/13/6 (the guard does nothing) | 0.461 / 3.964 | 0.037 / 0.131 | 59 of 59 (the verdict on its values) / 42 | 0.999–1.001 |

- With the guard, a P3 twin reads as its original does to within 0.012; 23 of 68 have the very same signature. The rest
  differ by rounding: Android converts the original from its ICC profile's curves, the guard from the Display P3
  `ColorSpace`.
- 1/13/6 reads as its values, as ADR 0003 wants. Its pairs with the iPhone JPEG keep the yardstick's verdict, though 42
  are over 0.40, as the yardstick's own are.

## Today's way, for comparison (sRGB asked for)

| | API 36.1 | API 37.0 |
|---|---|---|
| HEIC decoded | 8 of 272: the two panoramas and their twins; the rest "getPixels failed with error invalid input" (the gain map, issue #74), on a first pass and a retry | 272 of 272 |
| header / bitmap | originals Display P3 / sRGB; every twin sRGB / sRGB | the same |
| originals against Magick.NET | 0.945 (panoramas) | 0.455 / 3.948, verdict 35 of 59 |
| P3 twins against their originals | identical | identical (68 of 68) |

Asked for sRGB, Android 17 reads an ICC original as it reads an nclx twin: Display P3 values labelled sRGB (issue #74).
The guard, which fires only on the twins, could not repair the originals, so today's way stays broken there whatever
the guard does.

## Android 17's first pass

On API 37.0, 29 of the 68 1/13/6 twins failed in the first pass straight after boot ("getPixels failed with error
invalid input"): 29 of the first 33 files the pass decoded, which happened to be those twins. They all decoded in the second pass, and none failed while measuring. As
in issue #74, why is not known.

## Timing

Through `app_process` and `adb`, transfer included, a HEIC's median rose from 1.7–2.1 s through conv to 2.1–2.5 s with
the guard: the guard's second draw of a 12-megapixel bitmap costs about 0.35 s on the emulator. Trovolve's shared C#
conversion would take that place, and was not timed here.

## What it means for ADR 0003

On Android 15, 16, 16 QPR2 and 17, through the converting way:
- 12/1/6 and 12/13/6: the guard converts, once, and the result reads as the original (0.047 from Magick.NET, 59 of 59).
- 1/13/6: the guard does nothing, and the twin reads as its values.
- an ICC original: the guard does nothing, and Android's conversion reads as Magick.NET.

It never converts twice. The guard as decided holds for the converting way unchanged.

## Not checked

- Real phones, whose HEIF decoder may be the maker's own and may read the nclx box.
- ARM system images (no KVM on GitHub's arm64 runner).
- Trovolve's own C# conversion in the guard's place; Android's `ColorSpace` stood in for it.
- nclx HEIC with primaries other than 1 and 12, transfers other than 1 and 13, or limited range.
- Why Android 17 failed some HEIC on a first pass straight after boot.
