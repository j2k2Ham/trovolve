# Issue #189: the Trovolve app scored on three real phones, and its first scans timed

Run in Firebase Test Lab on 2027-01-01 by `research-test-lab-app.yml` (run 53111857673), with the app of `184d265`, which has
issue #187's fix. First scans are timed against the app of `c2b2a72`, before the decoders changed. What the phones wrote is in
`app/results189.zip`.

**It does not pass.** Android ended the app on the Galaxy S24 part way through the pictures, and JPEG scans on the other two
took 3.3 and 3.4 times as long as before, where about twice is accepted.

| | Galaxy S24 (`e1q`) | Pixel 8a (`akita`) | Galaxy A16 (`a16`) |
|---|---|---|---|
| Android, chip, memory | 16, Qualcomm SM8650, 7.3 GB | 15, Tensor G3, 7.7 GB | 15, MediaTek Helio G99, 5.8 GB |
| Stand-in pictures | **ended by Android after 338 of 423** | 423 gone through in 117 s | 423 in 200 s |
| Read | not scored | 378 | 323 |
| Bars broken, verdicts different | not scored | none, 0 of 71,253 | none, 1 of 52,003, within 2% of a limit |
| Most memory held | 3.7 GB swapped out as it was ended | 3.2 GB | 2.0 GB |
| A 48-megapixel HEIC | read, once the app had started again; memory not kept | read, 0.95 GB | read, 0.94 GB |
| First scan, 68 HEIC, before | not run | 62.7 and 66.7 s | 61.7 and 62.9 s |
| First scan, 68 HEIC, now | not run | 29.5 and 32.1 s: **0.5 times** | 48.4 and 48.5 s: **0.8 times** |
| First scan, 110 JPEG, before | not run | 8.4 and 8.6 s | 17.6 and 16.7 s |
| First scan, 110 JPEG, now | not run | 29.7 and 27.2 s: **3.3 times** | 57.7 and 58.6 s: **3.4 times** |

Each scan was run twice, the two apps in turns. The phones were warm by the end (heat 1 on the Pixel, 2 on the A16).

## The S24

- Android's log names the app and why: "device is low on swap … and thrashing". It ended 79 other processes in the run, most of them just before.
- It came in a run of HDR photos of 24 megapixels, each coded in one piece. By the codecs' own log **only one of them was in
  the hardware at a time**, so issue #187's fix did what it was made for, and was not enough: 3.7 GB is far more than one such
  photo takes. Memory is kept from one photo to the next.
- **What keeps it is not proven.** The first place to look is `MediaCodecs.Copied`, which borrows each plane from .NET's shared
  pool of arrays (`ArrayPool<byte>.Shared`), some 50 MB and more for such a photo: that pool keeps what it is given back, for
  each core and thread. The large arrays of finished photos that .NET has not yet cleared up are another.
- The Pixel, with the same photos, held 3.2 GB, so it may not be far from the same.
- On 2026-12-31 the same fix went through all 423 on another variant of this phone (`SM-S921U1`; this one is an `SM-S921W`).

## Not checked

- The S24's readings, its first scans and a second run of it.
- A real photo library; a photo straight from a camera; a newer MediaTek.

## The memory fixed, and quicker ways for JPEG tried (2027-01-01, later)

Run 53168467237, with `6971448` on `research/android-jpeg-trials`: the fix (`MediaCodecs` reads a picture where the codec has it,
not through .NET's shared pool of arrays) and ways of reading JPEGs switched by `app/trials.txt`.

- **The Galaxy S24, the same model and build as was ended, read all 423 pictures**, holding at most 1.7 GB. No bar broken, 0
  verdicts different. The A16 held 1.8 GB; no bar broken, 1 different, within 2% of a limit.
- First scans of 110 JPEG, in seconds, each way twice, the second time in the opposite order:

| | S24 | | A16 | |
|---|---|---|---|---|
| The app before the decoders changed | 4.8, 5.4 | | 20.8, 16.7 | |
| As it is | 14.6, 21.1 | 3.5 times | 80.0, 55.1 | 3.6 times |
| One pass, never a second whole picture | 15.5, 19.2 | 3.4 | 70.6, 56.7 | 3.4 |
| One pass, room for 75 megapixels | 15.5, 14.4 | 2.9 | 53.4, 55.1 | 2.9 |
| One pass, room for 100 | 16.0, 15.6 | 3.1 | 53.2, 54.8 | 2.9 |
| One pass, room for 150 | 12.8, 13.3 | 2.6 | 53.0, 54.4 | 2.9 |
| Room for 100 alone | 15.2, 16.2 | 3.1 | 54.0, 54.1 | 2.9 |
| **Decoded by Android at half size** | 9.5, 9.7 | **1.9** | 23.6, 23.9 | **1.3** |

- "As it is" varied most from one turn to the next, so the gains of the ways between are uncertain.
- HEIC on the S24 takes 21 s for 68. The old app reads 2 of them there, so there is nothing to hold that to. More room made HEIC no quicker.
- **Half size scored** on virtual phones of Android 11 and 14 (runs 53174260521, 53174257611; the trial wrote down half the
  size, put right before scoring): the same measures on both, 0 of 52,003 verdicts different, but 23 pictures smaller than
  3,000 pixels up to 31% less sharp, over the bar of 10%. With only photos of 3,000 pixels or more halved (125 of them, the
  rest taken from the A16's whole readings) no bar is broken.
- Not checked: half size scored on a real phone, or on other Androids.
