# What sets WIC's HEIC pixels apart once colour is converted alike (issue #67, 2026-12-02)

Measured on this PC on the stand-in set's 68 HEIC (all iPhone captures and edits: 4:2:0, 8 bits, grids of 512-pixel
tiles, an ICC profile and nclx 2/2/2, so the matrix unspecified), with WIC's colour converted by Trovolve as issue #63
found, and on test HEIC files with random 2 × 2 colour blocks written by ImageIO on GitHub's Mac (`heic67/synth.swift`,
qualities 0.9 and 0.97, 4:2:0; at best quality ImageIO keeps chroma whole). Tools in `score/`: `HeicDiff.cs`,
`LumaDiff.cs`, `Rebuild.cs`, `FitChroma.cs`, `Emulate.cs`, `Steps.cs`, `Tiles.cs`, `Phases.cs`; WicProbe's `wicownr`.

## The gap

The same file against Magick.NET (libheif), affLuma median: WIC with Trovolve's colour conversion 0.214 on HEIC, 0.012
on JPEG; Android 0.045 and the iPhone simulator 0.048 on HEIC. The gap is steady: about 0.2 grey levels across the
signature's cells in the lowest, middle and highest thirds of the set by contrast alike, so it is not affLuma magnifying
noise in flat pictures.

## What WIC does differently, as decoded and before any colour step

| | Finding |
|---|---|
| **Rounding** | WIC rounds each channel down where libheif rounds to nearest: 89% of channel values differ by 0 or −1, and luma is 0.50 lower at every brightness and colour. This is the "fixed bias" of issue #43. |
| **Chroma upsampling** | libheif repeats each chroma sample over its 2 × 2 block (100% of even blocks flat); WIC smooths between samples (86–92%). On the test files WIC's filter fits cleanly: at an even column, about 0.57 of its own sample, 0.10 of each side and 0.11 of the row above or below; at an odd column, about 0.42 of its own and 0.32 of the next, with a little from above or below. The other 11% of channel values, differing by more than 1, are these. |
| **Tiles** | No seam: the difference at tile edges is as elsewhere (1.34 against 1.29), and only 16–33% of the offset's spread across 64-pixel blocks lies between tiles. |
| **Rotation** | Not a cause: the chroma blocks line up at the top left for every rotation the files carry. |

The luma offset nevertheless varies across a picture (from −0.03 to −0.93 over 64-pixel blocks, flat ones too), and it
follows neither brightness, detail nor tiles.

## Can it be corrected after decoding? Not reliably

WIC's HEIF decoder hands back only 8-bit RGB (issue #43), so whatever its arithmetic dropped is gone. Tried on the
stand-in set (HEIC against Magick.NET, affLuma median / 90th percentile / max):

| | HEIC | Pixels exactly as libheif's |
|---|---|---|
| WIC, Trovolve's colour conversion | 0.214 / 0.274 / 0.493 | 42–52% of channel values |
| Rebuilt: luma from each channel's midpoint, chroma each block's mean, rounded to nearest | 0.223 / 0.272 / 0.475 | 64–88% |
| Rebuilt with only the rounding put right | 0.237 / 0.275 / 0.425 | 46–56% |
| Rebuilt undoing WIC's fitted filter | worse at pixel level than the block mean (0.27–0.71 mean difference), not measured further | 57–78% |

The rebuild brings single pictures much closer (an edit from 0.49 to 0.06, others by 0.1), but as many move further
away, so the median does not move. The reverse does not work either: libheif's pixels made into RGB as WIC is measured
to (rounded down, chroma smoothed, or both) stay 0.25 from WIC's on average, as far as libheif itself. WIC's arithmetic
is not known exactly enough to undo or to copy.

## What it means

- Within WIC the gap does not stop matching: on the ground truth (issue #63) every iPhone HEIC/JPEG pair is found, up to
  0.36 apart against the 0.5 limit, and one pair is over the 0.35 bar.
- The way to libheif's pixels on Windows is not after WIC but before it: HEVC decoding is exact by its standard, so the
  YCbCr Media Foundation's HEVC decoder (from the HEVC Video Extensions) gives should be libheif's, and Trovolve could
  turn it into RGB as the other platforms do. That needs a HEIF reader of Trovolve's own (the grid of tiles, the
  parameter sets, rotation and crop) around the system's decoder: not an HEVC decoder of its own.

## Not checked

- Media Foundation's YCbCr itself.
- Test files with nclx 2/2/2 like the iPhone's: ImageIO wrote nclx 2/2/6, which WIC reads with chroma scaled by about
  0.94 and luma off by 4 to 10 levels, so they were used for the filter's shape only.
- The ground truth with the rebuild, as the stand-in set showed no gain.
