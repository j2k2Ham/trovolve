# The nclx twins through every decoder (#70, 2026-12-02)

ADR 0002 renders a HEIC whose colour box is nclx 12/1/6 as Display P3 with the sRGB curve, to be confirmed against ImageIO. The
nclx twins of #65 (each of the set's 68 HEIC with its Display P3 profile replaced by an nclx box, the HEVC data untouched) were
measured beside the originals and the iPhone's JPEGs, 347 pictures through each decoder, none failing:

| Decoder | Where | How |
|---|---|---|
| ImageIO on a Mac | GitHub's macOS 26 (arm64) | Trovolve's `ImageIOPictureDecoder` at `6eb3e31` |
| ImageIO on the iPhone simulator | the same Mac | `ios/decode.swift`, by `simctl spawn` |
| Android's ImageDecoder | GitHub's Android 14 emulator (API 34, x86_64) | `android/Decode.java`, software, sRGB |
| Magick.NET (libheif) | Jamie's PC | Trovolve's `MagickPictureDecoder` at `6eb3e31`, as the tests have it |
| Media Foundation | Jamie's PC (HEVC Video Extensions) | #69's HEIF reader and decoder (`mfown`), with ADR 0002's rendering added: nclx with P3 primaries (12/x/6) converted from Apple's Display P3 profile |

The colour space each decoder gives the picture before Trovolve draws it in sRGB: `nclx/colour_of.swift` (ImageIO) and
`nclx/ColourOf.java` (Android). The scores: `StandIn nclx <set> <measures>` (`score/NclxScore.cs`); the measures are on the
pre-release as `measures-70.zip`.

## What the HEVC streams themselves say

The VUI of the primary picture's HEVC stream (read by a parser written for this, not kept): the camera originals say 12/1/6 in
54 files (3 not parsed, as their SPS carries scaling lists), while their colour box is a Display P3 profile; the 9 edits and
the 2 panoramas say 2/2/6, unspecified. So a decoder that read the stream rather than the box would read the camera twins
alike whatever the box says, and the edits and panoramas as it reads an unspecified stream.

## The colour space each decoder gives

| | original (ICC) | 12/1/6 | 12/13/6 | 1/13/6 |
|---|---|---|---|---|
| ImageIO, Mac and simulator | Display P3 | **Display P3** (the same 536-byte profile) | Display P3 | sRGB |
| Android, API 34 | Display P3 | **sRGB** | **sRGB** | sRGB |

Every one of the 68 files of each kind alike.

## The pixels

A. **Twin against the original through the same decoder** (signature mean level, affLuma):

| | 12/1/6 | 12/13/6 | 1/13/6 (control) |
|---|---|---|---|
| ImageIO, Mac | 68 of 68 identical | 68 of 68 identical | differs: affLuma median 0.46, max 4.14; up to 10.9 levels |
| ImageIO, simulator | 68 of 68 identical | 68 of 68 identical | differs alike |
| Media Foundation with ADR 0002's rendering | 68 of 68 identical | 68 of 68 identical | differs alike |
| Android, API 34 | **differs** (as 1/13/6) | **differs** (as 1/13/6) | differs alike |
| Magick.NET as built | **differs** (as 1/13/6) | **differs** (as 1/13/6) | differs alike |

So ImageIO reads the colour box, not the stream's VUI (the 1/13/6 control, and the edits and panoramas with no VUI colour),
and takes 12/1/6 as Display P3 with the sRGB curve, as it takes 12/13/6 and the original's profile. Android and Magick.NET
ignore an nclx box altogether and take the values as sRGB, even 12/13/6, which names Display P3 exactly.

B and C. **Against ADR 0003's bars** (the yardstick: Magick.NET's reading of the original, which is the ADR's rendering of the
twin, as libheif decodes every twin to the original's samples; against the capture's iPhone JPEG, 59 pairs, both files
through the same decoder):

| Decoder, 12/1/6 twin | vs Magick.NET's original, affLuma median / max | Magick.NET's verdict vs the JPEG | over 0.40 | affLuma vs the JPEG, median / max |
|---|---|---|---|---|
| ImageIO, Mac | 0.058 / 0.292 (originals the same) | 59 of 59 | 0 | 0.288 / 0.301 (the hardware JPEG's shift, #64) |
| ImageIO, simulator | 0.048 / 0.149 (originals the same) | 59 of 59 | 0 | 0.078 / 0.374 |
| Media Foundation | 0.026 / 0.100 (originals the same) | 59 of 59 | 0 | 0.056 / 0.382 |
| Android, API 34 | 0.455 / 3.948 (originals 0.045 / 0.177) | **35 of 59** | **42** | 0.457 / 4.253 |
| Magick.NET as built | 0.454 / 3.942 | **35 of 59** | **42** | 0.461 / 4.253 |

Where the twin is read as the original, it is no further from Magick.NET than the original is, and sharpness stays within 1.1%.
Where the box is ignored, 24 of the 59 HEIC/JPEG duplicates become similar shots (affLuma 0.50–1.58); sharpness moves up to 10.4% (0.896–1.098).

## What this answers

- **ImageIO renders an nclx 12/1/6 HEIC as Display P3 with the sRGB curve**, the very profile of an original, on the Mac and
  the simulator. ADR 0002's rendering is ImageIO's. It reads the colour box, not the HEVC stream's VUI.
- **Android (API 34) does not**: it ignores an nclx box and takes the values as sRGB. ADR 0003's "the system's decoder and
  colour conversion" would lose nclx HEIC's duplicates on Android.
- **Magick.NET as the tests have it does not either**: libheif hands back no profile for an nclx box and Magick.NET treats the
  values as sRGB. As the yardstick it would hold ImageIO and Media Foundation to the wrong rendering of an nclx file.
- **Media Foundation with the rendering added** meets every bar, as the originals do.

Not measured: Android 15 or 16, or a real phone (whose HEIF path may be the vendor's); a real Mac or iPhone; nclx 2/2/6 twins
(ADR 0002 shows them as they are); transfers other than 1 and 13.
