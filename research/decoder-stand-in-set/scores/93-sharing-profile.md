# Issue #93: copies that carry Apple's sharing profiles

2026-12-21, on the MacBook Air (M2, macOS 27.3) and its iPhone 18 Pro Max simulator (iOS 27.3). Trovolve's code at
6e6bf24 on `feature/os-decoders`.

## What writes Apple's Wide Color Sharing Profile

ImageIO's public option `kCGImageDestinationOptimizeColorForSharing` (`sharing93/share.swift`), on macOS 27.3 and in iOS
27.3's simulator alike, over the stand-in set's 84 originals and the iPhone's 59 JPEGs:

| Source | Fits in sRGB | Colourful (beyond sRGB) |
|---|---|---|
| Display P3 JPEG or PNG | sRGB IEC61966-2.1 | **Apple Wide Color Sharing Profile** (17 of 59 iPhone JPEGs, the screenshot PNG) |
| Display P3 HEIC | sRGB IEC61966-2.1 | **Apple Poppy Output Profile** (12 of 68 HEIC; 13 on the Mac, one edit at the edge) |

Without the option every copy stays Display P3. The iPhone's Shortcut **Convert Image** (how `iphone-jpeg/` was made, #60)
writes Display P3, so it does not use the option.

- **Apple Wide Color Sharing Profile** is the library's (#88): ICC v4, input class, PCS XYZ, header intent perceptual; one
  `mAB` table for A2B0–A2B2: identity A curves, a 17³ 16-bit colour table, the sRGB curve as M curves (`para` 3, 2.4),
  a matrix whose primaries lie between sRGB and Display P3 and change with the picture, identity B curves; no matrix or
  TRC tags; 30,252 bytes. Not one per picture here: 18 copies carry 4 distinct profiles.
- **Apple Poppy Output Profile** is new: ICC v4, **output** class, the same build of `mAB` table for A2B0–A2B2, plus one
  `mBA` table for B2A0–B2A2; 60,140 bytes; 12 copies carry 3 distinct profiles. Jamie's library holds none yet. Trovolve's
  conversion of #88 reads A2B1 (relative colorimetric), which this profile has.

## Which ways of sharing on a real iPhone write them

2026-12-23, on Jamie's iPhone 18 Pro Max (iOS 27), the four originals of 3043, 3049, 3070 and 3125 put back on it
byte for byte (and their iPhone JPEGs), each way's result saved to Photos and copied to the Mac by cable with
ImageCaptureCore, which never converts for a Mac:

| Way | What arrives | Profile |
|---|---|---|
| Mail, **Large** | JPEG, half each side (2856 × 2142; 2016 × 1512) | **Apple Poppy Output Profile**, all four, one profile |
| Mail, **Actual Size** | JPEG, full size | Display P3 |
| Messages, saved from the conversation | the HEIC original, byte for byte | Display P3 (the original's) |
| The cable to a Mac, Transfer **Automatic** | the HEIC original, byte for byte, even when the Mac asks for converted pictures (`ICMediaPresentationConvertedAssets`) | Display P3 |
| The cable to a **Windows** PC, Transfer **Automatic** | the HEIC original, byte for byte | Display P3 (the original's) |

So Mail's Large writes Poppy into a JPEG, the blurred 3125 too (which ImageIO's option left in sRGB); its profile is
byte for byte the one the simulator wrote for 3049 and 3070. Mail offered no Image Size line under Cc/Bcc in iOS 27; it
asked on Send. Not tried: AirDrop (this Mac has no Apple Account), Mail's Small and Medium, a Shortcut with the option.

**The cable to Windows** (2026-12-23, Jamie's Windows 11 PC, the same iPhone with Transfer to Mac or PC on Automatic,
checked in Settings): the four originals, which the iPhone lists in DCIM as IMG_3287–3290, were copied through
Windows' own portable-device connection (Shell's `CopyHere` from This PC › Apple iPhone, the path Explorer and the
Photos app's import take). Each arrived as the HEIC original, byte for byte (the SHA-256 of `originals/` IMG_3043,
3049, 3070 and 3125), so no JPEG was made and no sharing profile written, as in the two transfers of #60. The cable to
a PC is therefore not where the library's 43 Wide Color Sharing JPEGs came from. Not tried: a PC without HEIF Image
Extensions, which the iPhone might treat otherwise.

## The copies

Made by `share.swift` in the simulator (iOS 27.3), quality 0.85, details kept from the source, full size: five in
the Wide Color Sharing Profile, of four iPhone JPEGs (3043 and 3049 single shots, 3070 one of two shots a moment apart,
3125 blurred) and the screenshot PNG (3148); three in the Poppy profile, of the HEIC of 3043, 3049 and 3070. In
`sharing-copies.zip` on the pre-release, as `other/sharing/`; `sharing93/SHARING-SHA256SUMS`. No location, owner or serial
number in any (`sharing93/private93.py`: check_set.py's markers, EXIF's GPS pointer, and the owner and serial tags).

## Each copy through Magick.NET, as the lasting check will

`StandIn measure magick` and `StandIn other` with `STANDIN_SAME=0.40` (`other/sharing` is now one of the set's folders;
`Other` finds a PNG original too). affLuma, every one a duplicate of its original and of the iPhone's JPEG:

| Copy | Profile | To its original | To the iPhone's JPEG |
|---|---|---|---|
| IMG_3043 | Wide Color Sharing | 0.279 | 0.284 |
| IMG_3049 | Wide Color Sharing | 0.317 | 0.313 |
| IMG_3070 | Wide Color Sharing | 0.246 | 0.249 |
| IMG_3125 | Wide Color Sharing | 0.251 | 0.254 |
| IMG_3148 (PNG original) | Wide Color Sharing | 0.160 | |
| IMG_3043 | Poppy | 0.286 | 0.293 |
| IMG_3049 | Poppy | 0.298 | 0.306 |
| IMG_3070 | Poppy | 0.243 | 0.245 |
| IMG_3043 | Poppy, Mail Large | 0.292 | 0.294 |
| IMG_3049 | Poppy, Mail Large | 0.308 | 0.307 |
| IMG_3070 | Poppy, Mail Large | 0.242 | 0.247 |
| IMG_3125 | Poppy, Mail Large | 0.250 | 0.253 |

Same-capture pairs holding a copy: 32 (the four Mail copies among them, 2026-12-23), none over 0.40. Through ImageIO
on this Mac (unchanged by #88) the copies read 0.043–0.255 from Magick.NET (its hardware JPEG, #68), sharpness within
0.3%, and every verdict of the 174 pairs holding a copy is Magick.NET's. Windows' own table conversion (#88) is not built yet; the lasting check will hold it to these.

The full output follows (2026-12-23, the twelve copies).

# Issue #82: other profiles and formats

12 copies; decoders: imageio, magick. Same-capture pairs held to 0.40; verdicts to Magick.NET's.


## imageio

| Copy | Decoded | Note | Same file vs Magick.NET (affLuma) | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG: affLuma, verdict (Magick.NET's) |
|---|---|---|---|---|---|---|
| sharing/IMG_3043.mail-large.jpg | 2856x2142 |  | 0.043 | 1.003 | 0.297, duplicate (duplicate, 0.292) | 0.301, duplicate (duplicate, 0.294) |
| sharing/IMG_3043.poppy-ios.jpg | 5712x4284 |  | 0.179 | 1.001 | 0.278, duplicate (duplicate, 0.286) | 0.278, duplicate (duplicate, 0.293) |
| sharing/IMG_3043.wcs-ios.jpg | 5712x4284 |  | 0.174 | 1.000 | 0.272, duplicate (duplicate, 0.279) | 0.274, duplicate (duplicate, 0.284) |
| sharing/IMG_3049.mail-large.jpg | 2142x2856 |  | 0.215 | 1.000 | 0.284, duplicate (duplicate, 0.308) | 0.284, duplicate (duplicate, 0.307) |
| sharing/IMG_3049.poppy-ios.jpg | 4284x5712 |  | 0.200 | 1.001 | 0.275, duplicate (duplicate, 0.298) | 0.283, duplicate (duplicate, 0.306) |
| sharing/IMG_3049.wcs-ios.jpg | 4284x5712 |  | 0.205 | 1.000 | 0.291, duplicate (duplicate, 0.317) | 0.290, duplicate (duplicate, 0.313) |
| sharing/IMG_3070.mail-large.jpg | 2142x2856 |  | 0.255 | 1.000 | 0.243, duplicate (duplicate, 0.242) | 0.243, duplicate (duplicate, 0.247) |
| sharing/IMG_3070.poppy-ios.jpg | 4284x5712 |  | 0.246 | 1.000 | 0.241, duplicate (duplicate, 0.243) | 0.237, duplicate (duplicate, 0.245) |
| sharing/IMG_3070.wcs-ios.jpg | 4284x5712 |  | 0.249 | 1.000 | 0.242, duplicate (duplicate, 0.246) | 0.242, duplicate (duplicate, 0.249) |
| sharing/IMG_3125.mail-large.jpg | 1512x2016 |  | 0.242 | 0.999 | 0.239, duplicate (duplicate, 0.250) | 0.244, duplicate (duplicate, 0.253) |
| sharing/IMG_3125.wcs-ios.jpg | 3024x4032 |  | 0.226 | 1.000 | 0.246, duplicate (duplicate, 0.251) | 0.245, duplicate (duplicate, 0.254) |
| sharing/IMG_3148.wcs-ios.jpg | 1320x2868 |  | 0.056 | 1.000 | 0.173, duplicate (duplicate, 0.160) |  |

| Kind | Decoded | Same file vs Magick.NET, median / max | Sharpness ratio, min–max | Same-capture pairs over the limit | affLuma to the original, max |
|---|---|---|---|---|---|
| mail-large.jpg | 4 of 4 | 0.242 / 0.255 | 0.999–1.003 | 0 of 8 | 0.297 |
| poppy-ios.jpg | 3 of 3 | 0.200 / 0.246 | 1.000–1.001 | 0 of 6 | 0.278 |
| wcs-ios.jpg | 5 of 5 | 0.205 / 0.249 | 1.000–1.000 | 0 of 9 | 0.291 |

Same-capture pairs holding a copy: 32; over 0.40 here but not through Magick.NET 0, the reverse 0; over through both 0.
Copies whose sharpness is not within 10% of Magick.NET's: 0.

Pairs holding a copy, verdict unlike Magick.NET's: 0 of 174 (0 within 2% of a limit).

## magick

| Copy | Decoded | Note | Same file vs Magick.NET (affLuma) | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG: affLuma, verdict (Magick.NET's) |
|---|---|---|---|---|---|---|
| sharing/IMG_3043.mail-large.jpg | 2856x2142 |  | 0.000 | 1.000 | 0.292, duplicate (duplicate, 0.292) | 0.294, duplicate (duplicate, 0.294) |
| sharing/IMG_3043.poppy-ios.jpg | 5712x4284 |  | 0.000 | 1.000 | 0.286, duplicate (duplicate, 0.286) | 0.293, duplicate (duplicate, 0.293) |
| sharing/IMG_3043.wcs-ios.jpg | 5712x4284 |  | 0.000 | 1.000 | 0.279, duplicate (duplicate, 0.279) | 0.284, duplicate (duplicate, 0.284) |
| sharing/IMG_3049.mail-large.jpg | 2142x2856 |  | 0.000 | 1.000 | 0.308, duplicate (duplicate, 0.308) | 0.307, duplicate (duplicate, 0.307) |
| sharing/IMG_3049.poppy-ios.jpg | 4284x5712 |  | 0.000 | 1.000 | 0.298, duplicate (duplicate, 0.298) | 0.306, duplicate (duplicate, 0.306) |
| sharing/IMG_3049.wcs-ios.jpg | 4284x5712 |  | 0.000 | 1.000 | 0.317, duplicate (duplicate, 0.317) | 0.313, duplicate (duplicate, 0.313) |
| sharing/IMG_3070.mail-large.jpg | 2142x2856 |  | 0.000 | 1.000 | 0.242, duplicate (duplicate, 0.242) | 0.247, duplicate (duplicate, 0.247) |
| sharing/IMG_3070.poppy-ios.jpg | 4284x5712 |  | 0.000 | 1.000 | 0.243, duplicate (duplicate, 0.243) | 0.245, duplicate (duplicate, 0.245) |
| sharing/IMG_3070.wcs-ios.jpg | 4284x5712 |  | 0.000 | 1.000 | 0.246, duplicate (duplicate, 0.246) | 0.249, duplicate (duplicate, 0.249) |
| sharing/IMG_3125.mail-large.jpg | 1512x2016 |  | 0.000 | 1.000 | 0.250, duplicate (duplicate, 0.250) | 0.253, duplicate (duplicate, 0.253) |
| sharing/IMG_3125.wcs-ios.jpg | 3024x4032 |  | 0.000 | 1.000 | 0.251, duplicate (duplicate, 0.251) | 0.254, duplicate (duplicate, 0.254) |
| sharing/IMG_3148.wcs-ios.jpg | 1320x2868 |  | 0.000 | 1.000 | 0.160, duplicate (duplicate, 0.160) |  |

| Kind | Decoded | Same file vs Magick.NET, median / max | Sharpness ratio, min–max | Same-capture pairs over the limit | affLuma to the original, max |
|---|---|---|---|---|---|
| mail-large.jpg | 4 of 4 | 0.000 / 0.000 | 1.000–1.000 | 0 of 8 | 0.308 |
| poppy-ios.jpg | 3 of 3 | 0.000 / 0.000 | 1.000–1.000 | 0 of 6 | 0.298 |
| wcs-ios.jpg | 5 of 5 | 0.000 / 0.000 | 1.000–1.000 | 0 of 9 | 0.317 |
