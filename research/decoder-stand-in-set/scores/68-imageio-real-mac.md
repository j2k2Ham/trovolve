# ImageIO on a real Apple-silicon Mac (issue #68, 2026-12-20)

`mac64/probe.swift` and Trovolve's own `ImageIOPictureDecoder` (StandIn's `imageio`, the code of #64) read the stand-in set
(179 pictures) on a real Mac: a MacBook Air, Apple M2, 8 GB, macOS 27.3, Xcode 27.3, no hypervisor
(`kern.hv_vmm_present` 0), with Apple's own JPEG, scaler and video drivers (`AppleJPEGDriver`, `AppleM2ScalerCSCDriver`,
`AppleAVD`). Magick.NET was measured again on the same Mac and reads every picture exactly as on Jamie's PC (0.000 on all
179). The measures are `measures-68.zip` on the pre-release; `mac64/by_format.py` makes the table below.

## Both JPEG and HEIC are shifted on a real Mac

The same file against Magick.NET (affLuma median, min–max; mean difference in R, G, B in grey levels):

| Decoder | HEIC (68) | JPEG (110) |
|---|---|---|
| Real M2: Trovolve's decoder, `thumb`, `full`, `fullsw` | 0.240 (0.003–0.312); −0.47, +0.25, −0.46 | 0.237–0.241 (0.009–0.291); −0.46, +0.24, −0.47 |
| Real M2: `thumbsw` (no hardware asked) | 0.240, the same | **0.058** (0.023–0.190); +0.03, 0.00, +0.04 |
| GitHub's Apple-silicon VM (#64): `thumb` | 0.058; +0.03, −0.02, +0.05 | 0.291; −0.36, −0.46, −0.41 |
| iPhone simulator (#61) | 0.048 | 0.058 |

- On a real Mac **HEIC is shifted as much as JPEG**, by the same amount and in the same way: red and blue about half a level
  darker, green a quarter lighter. GitHub's VM decoded HEIC in software and only JPEG in hardware, darker in every channel.
  One shift for both formats points to a colour conversion they share in hardware (the scaler's YCbCr to RGB), not the
  JPEG decoder alone; that is inferred, not measured.
- `kCGImageSourceUseHardwareAcceleration` false on the thumbnail call still brings JPEG to the software reading (0.000 from
  the simulator's on every JPEG), but **does nothing for HEIC**. No probe way reads a real Mac's HEIC as the others do.
- Flat greys and colours, encoded and read back every way, still come out within a level (`patches`), as on GitHub.

## Against ADR 0003's bar (Magick.NET in the tests)

Trovolve's decoder on the real M2:

1. **Magick.NET's verdict on every pair:** 1 of 15,931 differ. Two burst frames (similar to Magick.NET, gradNorm 1.99)
   are not matched (2.00), on the similar limit of 2.0. With no hardware asked (`thumbsw`), 0 differ. GitHub's VM: 0.
2. **Same-capture pairs within 0.40:** 0 of 167 over; max 0.293, median 0.134 (Magick.NET itself 0.392 at most, as the
   HEIC and its JPEG are shifted alike here).
3. **Sharpness within 10%:** every picture, within 0.6%.

## How long

In-process, four at a time, median per picture: Trovolve's ImageIO decoder HEIC 447 ms, JPEG 303 ms; Magick.NET on the same
Mac HEIC 1,260 ms, JPEG 666 ms. The probe started once per picture: `thumb` JPEG 267 ms, `thumbsw` 264 ms (on GitHub's VM
649 and 1,026 ms), so on a real Mac the software JPEG costs nothing measurable.

## Not checked

- A real iPhone: no device here. A real iPhone has the same kind of hardware, so it most likely reads both formats shifted
  as this Mac does; not measured.
- Other Apple-silicon chips (M1, M3 and later) and other macOS versions.
