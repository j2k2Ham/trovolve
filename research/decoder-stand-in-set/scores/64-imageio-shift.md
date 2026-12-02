# Why ImageIO on GitHub's Mac read every picture 0.29 from every other decoder (issue #64, 2026-12-02)

`mac64/probe.swift` decodes each picture of the stand-in set (179) through ImageIO in five ways, and decodes known greys and
colours encoded as JPEG, PNG and HEIC. `.github/workflows/research-imageio-shift.yml` ran it on GitHub's Apple-silicon Mac
(macOS 26.7.2, an Apple M1 virtual machine) and its Intel Mac (macOS 15.7.9, also a virtual machine), and on the iPhone
simulator on the first. The measures are `measures-64.zip` on the pre-release.

| Probe | What it does |
|---|---|
| `thumb` | as Trovolve's `ImageIOPictureDecoder`: a thumbnail at full size with the transform, drawn in sRGB at high quality |
| `thumbnone` | the same, drawn with no interpolation |
| `thumbsw` | the same, with `kCGImageSourceUseHardwareAcceleration` false |
| `full` | `CGImageSourceCreateImageAtIndex`, drawn in sRGB, turned upright by the probe |
| `fullsw` | the same, with `kCGImageSourceUseHardwareAcceleration` false |

## It is JPEG only, and it is the hardware JPEG decoder

The same file against Magick.NET (affLuma, median):

| Decoder | HEIC (68) | JPEG (110) | PNG (1) | Max |
|---|---|---|---|---|
| Android emulator | 0.045 | 0.010 | 0.073 | 0.177 |
| Apple silicon: Trovolve's decoder, `thumb`, `thumbnone`, `full`, `fullsw` | 0.058 | 0.290–0.291 | 0.070 | 0.309 |
| Apple silicon: `thumbsw` | 0.058 | **0.059** | 0.070 | 0.292 |
| iPhone simulator: `thumb`, `full` | 0.048 | 0.059 | 0.070 | 0.190 |
| Intel: every probe | 0.045 | 0.046–0.059 | 0.070 | 0.250 |

- Issue #61 took the median over all pictures, most of them JPEG; HEIC was never shifted.
- On Apple silicon every JPEG but one (a low-detail picture) is 0.27–0.31 from Magick.NET, from 1.3 to 30.5 megapixels, all of
  them baseline 4:2:0. Their mean is about 0.4 of a grey level darker in each channel (software: within 0.05).
- Asking ImageIO not to use hardware brings JPEG to the simulator's reading; it works on the thumbnail call, which Trovolve
  uses, and not on `CGImageSourceCreateImageAtIndex`. The Intel Mac has no such decoder and reads alike every way.
- Not the cause: the colour profile (the made copies with none are shifted alike), the interpolation, the sRGB drawing
  (flat greys and colours come out within a level every way, on every machine).

## How long

Median per picture, the probe started once per picture (GitHub's Apple-silicon virtual machine, one at a time):

| | JPEG | HEIC |
|---|---|---|
| `thumb` (hardware) | 649 ms | 2,151 ms |
| `thumbsw` | 1,026 ms | 2,579 ms |

## Is the switch public?

No. `.github/workflows/research-imageio-headers.yml` searched the SDKs of Xcode 26.6 (macOS, iOS and the simulator, 26.5):
`kCGImageSourceUseHardwareAcceleration` is exported by ImageIO (in each SDK's `ImageIO.tbd`, beside
`kCGImageSourceThumbnailInterpolationQuality`), but declared in none of its public headers, and Apple documents no page for
it. It is private API that works today; WebKit passes it. Apple documents `kCGImageSourcePrioritizeQuality` (OS 27), which
asks for the best decode only of camera RAW, so it is no public way round.

## Not checked

- A real Mac: both of GitHub's Macs are virtual machines. The Apple-silicon one hands JPEG to the host's decoder through
  paravirtual drivers, so a real Apple-silicon Mac most likely reads the same, but that is not measured.
- A real iPhone, which has a hardware JPEG decoder too, while the simulator decodes in software: the simulator's measures
  may not be an iPhone's for JPEG.
