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
