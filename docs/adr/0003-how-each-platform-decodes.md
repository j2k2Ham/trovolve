---
status: accepted
---

# How each platform decodes, held to Magick.NET

Each platform decodes pictures with what its system offers, chosen so that a picture reads as Magick.NET reads it. Magick.NET stays in the tests only, as the yardstick every decoder is held to. Windows' own HEIC rendering (WIC) differed from every other decoder in two ways that no correction after decoding could close:
- its colour transform is Windows' older colour engine;
- its HEIF decoding rounds down and smooths chroma.

So on Windows, Trovolve takes over those two steps itself and leaves the HEVC decoding to Microsoft. Jamie decided this on 2026-12-02 (issues 63, 64, 67, 69 and 66), and the same day how an nclx HEIC is rendered where a decoder ignores its colour box (issues 70 and 71).

## The decision

- **Windows, HEIC:** Trovolve reads the HEIF file itself (the primary item, its grid of tiles, rotation and mirror). It feeds each tile to Media Foundation's HEVC decoder from Microsoft's HEVC Video Extensions (ADR 0001), and makes the YCbCr into RGB itself.
  - The conversion follows the matrix and range the HEIC names, and takes BT.601 when the HEIC names none, as libheif does.
  - An nclx HEIC is rendered by its colour primaries, as ImageIO renders it (issue 70). Primaries 12 (P3) are Display P3 with the sRGB curve, converted to sRGB, whatever the transfer. Primaries 1 or 2 (BT.709 or unspecified) are shown as their values. So are any other primaries, unmeasured.
  - A HEIC the reader cannot read falls back to WIC, its colour converted by Trovolve, and its record names WIC. Examples are a crop, 10-bit samples, transparency or a single image.
- **Windows, other pictures:** WIC decodes JPEG, PNG and the rest. Trovolve converts a matrix colour profile to sRGB itself (relative colorimetric, clipped), never through WIC's transform. A profile that is not a matrix profile falls back to WIC's transform.
- **Mac and iPhone:** ImageIO, with the system's own colour conversion. On Apple silicon every JPEG goes through the hardware decoder, about 0.29 from the software decoders. That is accepted as it is, as switching it off needs private API, and each record names the chip family ("ImageIO, Apple silicon").
- **Android:** the system's decoder, with the system's own colour conversion, but for an nclx HEIC whose box the decoder ignores. Android 14 takes an nclx file's values as sRGB, whatever its box says (issue 70).
  - Trovolve converts only when the decoder reports the source as sRGB (`ImageInfo.getColorSpace()`) and the box names P3 primaries. It treats the values as Display P3 and converts them to sRGB in shared code, with the same matrix conversion Windows uses.
  - Where a later Android, or a maker's decoder, reports Display P3, its own conversion stands, so nothing is converted twice.
- **The colour box is read in one place:** the HEIF reader of Trovolve's own is in Domain, as pure rules over bytes. Windows reads HEIC through it; Android and the tests read the colour box through it.
- **The yardstick:** for an nclx HEIC naming P3 primaries, the tests read the box through Trovolve's HEIF reader and give Magick.NET the Display P3 profile the stand-in originals carry (the one ImageIO gives such a file) before its transform, as libheif hands back no profile. The yardstick so stays independent of Trovolve's own conversion. Every decoder must meet three bars on the stand-in set, its 204 nclx twins among them:
  - Magick.NET's verdict on every pair;
  - every same-capture pair within 0.40;
  - sharpness within 10% of Magick.NET.

  How far a decoder reads the same file from Magick.NET is reported, not held to a bar, as pictures from two decoders are never compared by their pixels (ADR 0002).
- **The lasting check:** the tests download the public stand-in set from its pre-release by checksum and compare each decoder with Magick.NET's stored results. They run on:
  - Linux (Magick.NET);
  - GitHub's Windows 11 Arm64 machine (Media Foundation and WIC), where a missing HEVC extension fails the check;
  - macOS (ImageIO);
  - the iPhone simulator;
  - the Android emulator, at the oldest Android Trovolve supports (Android 11) and the newest.

## Considered options

- **Correcting WIC's HEIC after decoding** (ADR 0002 as first written): its bias could be added back. But WIC hands back only 8-bit RGB, after rounding down and smoothing chroma, and no correction of that output brings a HEIC within 0.21 of the other decoders.
- **WIC's own colour transform:** it pulls strongly saturated colours inward, inside sRGB too. Stripped copies of colourful Display P3 photos then read as similar shots through WIC, but as duplicates everywhere else.
- **ImageIO's software JPEG decoder on Apple silicon:** it reads as the other decoders do, at about 1.6 times the time. But `kCGImageSourceUseHardwareAcceleration` is in no public header, and App Review may refuse private API.
- **Holding every decoder to corrected WIC:** WIC was the one decoder the others all disagreed with.
- **For an nclx HEIC on Android, converting natively** (marking the bitmap Display P3 and copying it into sRGB through `ColorSpace.connect`): a second conversion beside Windows', tested only on the emulator.
- **For the yardstick, Trovolve's own conversion:** simpler, but the tests would then check Trovolve against itself.

## Consequences

- Through Media Foundation the ground truth finds 360 of 361 duplicates, as Magick.NET does; corrected WIC found 356. iPhone HEIC/JPEG pairs are at most 0.24 apart, with the same false matches. ADR 0002's figures from corrected WIC are superseded; its measures and limits stand.
- An nclx HEIC that Trovolve's reader cannot read falls back to WIC, which converts nclx its own way, 7 to 14 levels lighter (issue 43). That is accepted for these few files, under their WIC record: iOS 17's nclx edits are full renders the reader takes.
- There is no start-up check of a WIC bias. A PC no longer stops decoding HEIC when Windows updates its codecs.
- Trovolve carries a HEIF reader (about 200 lines) and a YCbCr conversion of its own on Windows. Whether Nokia's HEIF patents reach a reader of one's own is a question for the lawyer, beside ADR 0001's.
- Not yet measured:
  - colour profiles other than Display P3;
  - HEIF features beyond what an iPhone writes;
  - an nclx HEIC on Android 15 or 16, or on a real Android phone, whose HEIF decoder may be the maker's own;
  - an nclx HEIC with primaries other than 1, 2 and 12, or transfers other than 1 and 13;
  - JPEG on a real Apple-silicon Mac and a real iPhone (issue 68).
