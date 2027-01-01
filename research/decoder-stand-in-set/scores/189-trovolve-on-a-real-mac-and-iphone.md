# Trovolve's own code on a real Mac and a real iPhone (issue #189, 2026-12-31)

`main` at 184d265, with the scoring added in #189. The steps are in `trovolve-verify`, `reference/real-devices.md`.

- **Mac:** a MacBook Air (M2, 8 GB), macOS 27.3 (26C62), by the lasting check itself.
- **iPhone:** an iPhone 18 Pro Max (iPhone19,3), iOS 27.3.1 (24C101), by the Trovolve app, in Release, under an id of its
  own. It read the public pictures as files of its own and was given no photos.

## Both break no bar

All 635 pictures, 10-bit, 4:2:2, 4:4:4 and HDR among them, and 126,756 pairs. Whole scores: [the Mac's](189/mac.md),
[the iPhone's](189/iphone.md).

| | Mac | iPhone |
|---|---|---|
| Bars broken | none | none |
| Verdicts different, each of a kind allowed | 6 | 5 |
| Furthest apart two files of one capture held to 0.40 | 0.398 | 0.393 |
| From Magick.NET at the median: HEIC, JPEG | 0.240, 0.239 | 0.238, 0.235 |
| Time for the set | 2 min 12 s, scoring included | 4 min 0 s, reading alone |

- The iPhone had 762 MB or more left before iOS would end the app, sampled every 20 ms.
- HDR on both is Apple's own rendering, about 1.0 from BT.2446 A, which ADR 0003 accepts. HDR only has to be read.
- **Two come close to 0.40**, both copies in another format or profile (a GIF, and ProPhoto or Adobe RGB).

## A 48-megapixel photo on the iPhone

An iPhone-shaped HEIC of 8064 × 6048 (made on a Mac from a stand-in photo): read in 0.6 and 0.7 s, with 2.9 GB or more
left ([each line](189/iphone-48-megapixels.txt)).

## A first scan on the iPhone is slower than the limit of 1.5 times

The app of today beside the last one with the decoders' old way (c2b2a72), both in Release, each scan a fresh install and
a whole first scan (read, measured, labelled, previews, matching) of pictures among the app's own files. In the order
before, today, today, before ([each line](189/iphone-scans.txt); `scan_iphone.sh` and `TimeScan.cs` are in `app/` on
`research/android-real-phones`):

| | Before | Today | Times |
|---|---|---|---|
| 68 HEIC, most of 24 megapixels | 3.3, 3.0 s | 7.6, 7.9 s | **2.5** |
| 110 JPEG, 36 of them made copies | 1.5, 1.5 s | 7.6, 7.8 s | **5.1** |

- **Likely why, not proved by a profile:** the old app had ImageIO decode each picture already small; today's decodes it
  whole and reduces it in shared code, so that every device measures alike (#182), and decodes no more than 50 megapixels
  at once.
- It comes to about 0.06 to 0.07 s more a picture. **A library in Photos is not this:** there each picture is first
  fetched out of Photos, which takes both apps as long and was not timed, so the ratio there should be smaller.

### Made quicker the same day

On `feature/iphone-first-scan`, one app given each limit in turn, there and back (limits in megapixels at once; each line:
[before](189/iphone-scans-more-at-once.txt), [after](189/iphone-scans-more-at-once-turned-on-every-core.txt) turning each
picture upright was shared out over the cores):

| At once | HEIC, one core | HEIC, every core | JPEG, one core | JPEG, every core |
|---|---|---|---|---|
| 50 (two photos) | 7.2, 7.1 s | 5.5, 5.2 | 7.0, 7.0 | 5.1, 5.2 |
| 75 (three) | 5.7, 5.8 | **4.4, 4.4** | 5.7, 5.8 | **4.4, 4.4** |
| 100 (four) | 5.4, 5.4 | 4.7, 4.4 | 5.2, 5.4 | 4.3, 4.2 |

- Three and every core are kept: 1.4 times for HEIC, 2.9 for JPEG, against the app from before.
- The finished code read all 635 pictures in 82 s with 1.25 GB or more left, and broke no bar: the same 5 verdicts.
- Nine of 114 HDR copies read one grey level at most from the first reading above, which took 4 minutes. The old code, run
  twice more, gave the new code's very readings. So it was the phone in that first run; why is not known.

## Not checked

- A first scan of a real photo library, and photos kept in iCloud.
- An iPad, another iPhone, another Mac, and macOS and iOS other than these.
- A photo straight from a 48-megapixel camera, and a camera's own 10-bit or HDR files.
