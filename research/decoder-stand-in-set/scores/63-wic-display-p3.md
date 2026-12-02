# Why WIC turns a Display P3 photo into sRGB unlike every other decoder (issue #63, 2026-12-02)

Measured on this PC (Windows 11, x64) on the stand-in set (179 pictures: the set and the made copies), and on the ground
truth (counts only; it stays on Jamie's PC).

## How it was measured

`score/WicProbe.cs` runs WIC as `WicPictureDecoder` does, with its colour step swapped:

| Probe | Colour step |
|---|---|
| `wic16` | WIC's colour transform at 16 bits a channel, as the branch does it (identical to `wic` on all 179 pictures) |
| `wic8` | WIC's colour transform at 8 bits a channel |
| `wicraw` | none: the picture's own values taken as sRGB |
| `wicown` | none from WIC: Trovolve reads the embedded ICC profile (primaries and tone curves) and converts to sRGB itself, clipping |
| `wicownc` | `wicown`, with WIC's HEIC bias (0.8, 0.25, 1.1) added first, as issue #54 decided |

Every picture in the set that carries a profile carries the same one: Apple's Display P3, ICC v4.0, a matrix profile whose
tone curve is the sRGB curve (`para` type 3), perceptual intent in its header. Its matrix to sRGB, read from the profile, is
the standard one (1.225 −0.225 0 / −0.042 1.042 0 / −0.020 −0.079 1.098).

`score/PixDiff.cs`, `score/Intents.cs` and `score/Grid.cs` compare pixels; `StandIn score` scores verdicts, with
`STANDIN_REF` naming the decoder held as the reference.

## What WIC does

WIC's colour transform is Windows' older colour engine (ICM, `mscms.dll`): from the picture's own values, its profile and
Windows' sRGB profile, `TranslateBitmapBits` gives WIC's pixels exactly (0.000 grey levels apart) on four photos. The
rendering intent changes nothing: perceptual, relative colorimetric and saturation give the same pixels (absolute is far off).

What the engine does differently, pixel by pixel on six colourful iPhone JPEGs (mean difference per channel, grey levels):

| Pixels | Share | WIC vs Trovolve's conversion | Trovolve's vs Magick.NET | WIC − Trovolve's, luma | Saturation, WIC / Trovolve's |
|---|---|---|---|---|---|
| Inside sRGB, saturation 0.0–0.3 | 54.6% | 0.15–0.23 | 0.01–0.02 | about 0 | the same |
| Inside sRGB, saturation 0.4–0.7 | 26.3% | 0.34–0.49 | 0.02 | +0.0 to +0.2 | about the same |
| Inside sRGB, saturation 0.8 | 4.9% | 1.10 | 0.03 | +0.82 | 0.827 / 0.848 |
| Inside sRGB, saturation 0.9+ | 3.9% | 3.18 | 0.04 | +3.06 | 0.892 / 0.954 |
| Outside sRGB by under 0.05 | 9.8% | 1.66 | 0.01 | +1.41 | 0.899 / 0.929 |
| Outside sRGB by more | 0.5% | 0.16–0.35 | 0.00–0.01 | about 0 | the same |

The engine pulls strongly saturated colours inward and lightens them, inside sRGB as well as just outside it, where every
other decoder converts by the matrix and clips. A colourful photo's luma pattern moves with it, which is what affLuma sees.

Ruled out:
- **The 16-bit path:** at 8 bits WIC is as far off (0.269 median from Magick.NET, against 0.224).
- **The tone curves:** greys and dull colours agree within 0.15 of a grey level.
- **The rendering intent:** three intents give identical pixels, and WIC's transform takes none.
- **A plain 3D table:** the exact conversion sampled on a grid of 9, 17, 33 or 65 and interpolated (trilinearly or
  tetrahedrally) does not reproduce WIC's pixels; how the engine works inside was not found, and the fix does not need it.

## Trovolve converting the profile itself

Scored on the stand-in set against Magick.NET:

| Decoder | Verdicts unlike Magick.NET's | Same-capture pairs over 0.35 | Same file vs Magick.NET (median / 90th / max) | Sharpness within 10% |
|---|---|---|---|---|
| ImageIO (GitHub's Mac) | 0 of 15,931 | 0 of 167 | 0.286 / 0.297 / 0.309 | all |
| iPhone simulator | 0 | 1 | 0.055 / 0.086 / 0.190 | all |
| Android emulator | 0 | 1 | 0.013 / 0.056 / 0.177 | all |
| WIC as on the branch | 15 | 13 | 0.224 / 0.346 / 0.847 | all |
| Corrected WIC (#54) | 15 | 12 | 0.227 / 0.344 / 0.847 | all |
| WIC, transform at 8 bits | 12 | 17 | 0.269 / 0.378 / 0.800 | all |
| **WIC, Trovolve's conversion** | **0** | **1** | **0.017 / 0.243 / 0.494** | all (0.997–1.006) |
| **… with the HEIC bias first** | **0** | **1** | **0.017 / 0.242 / 0.493** | all |

The one same-capture pair over 0.35 is the same edited HEIC and its JPEG through every decoder but ImageIO on the Mac.

What is left between WIC and the rest is in HEIC files only, and is WIC's HEIF decoding, not colour:

| The same file (affLuma median / max) | HEIC | JPEG |
|---|---|---|
| Android vs Magick.NET | 0.045 / 0.177 | 0.010 / 0.026 |
| iPhone simulator vs Magick.NET | 0.048 / 0.149 | 0.059 / 0.190 |
| iPhone simulator vs Android | 0.065 / 0.113 | 0.062 / 0.189 |
| WIC, Trovolve's conversion, vs Magick.NET | 0.214 / 0.493 | 0.012 / 0.047 |
| WIC, Trovolve's conversion, vs Android | 0.214 / 0.493 | 0.012 / 0.050 |

## On the ground truth (counts only)

1,703 pictures re-measured with Trovolve's conversion (`wicownc`); 328 kept corrected WIC's record (nclx HEIC, and pictures
with no ICC profile); 133 on a disk not connected kept their earlier record. Today's matching (ADR 0002: affLuma for the
same picture, gradNorm for similar, limits 0.5, 0.2, 2.0):

| | Corrected WIC (#54) | WIC with Trovolve's conversion |
|---|---|---|
| Duplicates found | 356 of 361 | 356 of 361 |
| Similar pairs called duplicates | 2 of 993 | 2 of 993 |
| Edited versions shown as similar | 469 of 554 | 470 of 554 |
| iPhone HEIC/JPEG pairs (257), affLuma median / max | 0.14 / 0.33 | 0.24 / 0.36 |
| Random pairs (20,000) called duplicates | 1 | 2 |
| The same file vs Magick.NET, affLuma median / 90th / 99th | 0.222 / 0.519 / 1.296 | 0.192 / 0.324 / 1.234 |
| Sharpness vs Magick.NET, ratio 10th–90th percentile | 0.997–1.006 | 0.998–1.001 |

The second random duplicate is two copies made from one original with no capture time (0.18 apart), which the truth
labels against their original but not against each other: a real duplicate. Of such unlabelled pairs within 0.2, Magick.NET
and Trovolve's conversion find 66, WIC's transform 45; none of them is two different pictures.

The HEIC/JPEG pairs move further apart because the JPEG now converts exactly while the HEIC still carries WIC's HEIF
decoding (above); every one is still found.
