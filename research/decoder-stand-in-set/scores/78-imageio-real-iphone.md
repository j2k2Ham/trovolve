# ImageIO on a real iPhone (issue #78, 2026-12-21)

`mac64/probe.swift`'s decoding, its code unchanged, built into a small iPhone app (`ios78/`) and signed with a free
personal team, read the stand-in set (179 pictures) on a real iPhone 18 Pro Max (iPhone19,3), iOS 27.2.1 (24B156), over a
cable from the M2 MacBook Air of #68. The pictures were copied into the app's own Documents; the phone's photo library was
not touched. Two ways, each decoding one picture at a time: `thumb`, as Trovolve's `ImageIOPictureDecoder` decodes (a
thumbnail at full size with the transform, drawn in sRGB), and `thumbsw`, the same asking for no hardware
(`kCGImageSourceUseHardwareAcceleration` false). Each picture's RGB was copied back to the Mac and measured there by
`StandIn measure` with Trovolve's code at 9cc9548 on `feature/os-decoders`, then scored with `STANDIN_REF=magick` against
Magick.NET's measures from #68 (the same on the M2 as on Jamie's PC). `scores/` lines 1 and 3 say "corrected WIC", the
label `StandIn score` prints; the reference here is Magick.NET. The measures are `measures-78.zip` on the pre-release;
`mac64/by_format.py` makes the table below.

## The iPhone reads HEIC and JPEG shifted, alike, but not as the Mac does

The same file against Magick.NET (affLuma median, min–max; mean difference in R, G, B in grey levels):

| Decoder | HEIC (68) | JPEG (110) |
|---|---|---|
| Real iPhone: Trovolve's way, `thumb` | 0.238 (0.199–0.310); −0.68, −0.31, −0.64 | 0.235 (0.196–0.291); −0.65, −0.30, −0.63 |
| Real iPhone: `thumbsw` (no hardware asked) | 0.238, the same | **0.058** (0.023–0.190); +0.03, 0.00, +0.04 |
| Real M2 Mac (#68): Trovolve's decoder | 0.240 (0.003–0.312); −0.47, +0.25, −0.46 | 0.241 (0.009–0.291); −0.46, +0.24, −0.47 |
| Real M2 Mac (#68): `thumbsw` | 0.240, the same | 0.058, the same |

- As on the real Mac, **both formats are shifted alike** and asking for no hardware brings JPEG to the software reading but
  leaves HEIC as it is. With no hardware the iPhone's JPEG gives the Mac's very signature, on all 110.
- **The shift is not the Mac's.** The iPhone is darker in every channel, green least; the M2 is darker in red and blue and
  lighter in green. Trovolve's way on the iPhone reads 0.248 (HEIC) and 0.251 (JPEG) from Trovolve's way on the M2
  (median), the iPhone darker by −0.21, −0.56, −0.17. Both are about 0.24 from Magick.NET, from opposite sides in green.
- **Flat colours show it on the iPhone.** The probe's patches (known greys and colours encoded and read back) come out a
  level darker at grey 128, 192 and 240 through the iPhone's hardware: HEIC in every way (`thumb`, `thumbsw`, `full`,
  `fullsw`), JPEG in `thumb` only (`full` and both `sw` ways exact), PNG exact. On the M2 every way read them alike.

## Against ADR 0003's bar (Magick.NET in the tests)

Trovolve's way (`thumb`) on the real iPhone:

1. **Magick.NET's verdict on every pair:** 0 of 15,931 differ, so the margin at the limits (#79) is not needed. The two
   burst frames that differed on the M2 (gradNorm 2.00 against 1.99) are similar shots here. `thumbsw`: 0.
2. **Same-capture pairs within 0.40:** 0 of 167 over; max 0.266, median 0.127 (`thumbsw`: max 0.313, median 0.227).
3. **Sharpness within 10%:** every picture, within 1.3% (ratio 0.987–1.001); `thumbsw` within 1.1%. The same four
   pictures fall under the blurry limit of 170 as through Magick.NET.

The groups come out as through Magick.NET: the 50 HEIC/JPEG pairs duplicates, the 9 edited HEIC with their JPEG similar,
105 of 108 made copies duplicates and 3 similar, the 13 burst neighbours similar.

## How long

Decoding alone, in the app, one picture at a time, median: `thumb` HEIC 205 ms, JPEG 147 ms; `thumbsw` HEIC 160 ms, JPEG
121 ms. Each way ran once, `thumbsw` second, so the difference may be a warm cache, not the hardware. The whole set took
about 40 s a way on the phone, writing 11 GB, and 4½ minutes to copy back over the cable.

## Not checked

- Other iPhones and iOS versions; an iPad.
- Trovolve's own iPhone app decoding (`ImageIOAnalyzer` in `Trovolve.iOS`): the probe decodes as Trovolve's computer
  decoder does, which ADR 0003 names for the iPhone too.
- Whether the start-up check picture of ADR 0003 sees the difference: the patches suggest flat colours may on the iPhone,
  where the ADR expected only a real photo to.
