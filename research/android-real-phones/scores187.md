# Issue #187 (and #185): the Trovolve app itself on real phones

Run in Firebase Test Lab on 2026-12-31 by `research-test-lab-app.yml`, with `main` at 6fc6c9e and `app/app.patch`: the
app's self-check, then 423 of the stand-in pictures read as a scan reads them (`app/pack.sh`: all but two of the three nclx
sets and two of every three captures' HDR copies), each phone's readings held to Magick.NET's by Trovolve's own tests. What
the phones wrote is in `app/results187.zip`.

| | Galaxy S24 (`e1q`) | Pixel 8a (`akita`) | Galaxy A16 (`a16`) |
|---|---|---|---|
| Android, chip | 16, Qualcomm SM8650 | 15, Tensor G3 | 15, MediaTek Helio G99 (MT6789) |
| Run | 53013413830, with the fix below | 53009690538, without it | 53009690538, without it |
| Self-check | passed | passed | passed |
| Ten-bit check picture, from what was measured | 0.0000 | 0.0000 | no decoder for ten bits |
| Names the app reads by | no "without ten bits" | the same | the same |
| Read | 378: 51 in ten bits, 42 of them HDR | the same | 323, none in ten bits |
| Waiting | 24 camera, 8 HDR (4:2:2), 12 TIFF | 22, 8, 12 | 33, 50, 12 |
| Bars broken, verdicts different | none, 0 | none, 0 | none, 1 within 2% of a limit |
| Time, most memory held | 92 s, 2.4 GB | 103 s, 2.8 GB | 213 s, 1.9 GB |

- **The S24 and the Pixel give the same signature, byte for byte, for every one of the 378 pictures both read.** The A16
  gives the same for HEIC, and others for 127 JPEGs, as its Android decodes JPEG otherwise: 0.019 from Magick.NET at the
  median and 0.248 at most, where the other two read 0.012 and 0.064.
- HDR copies read 0.151 (HLG) and 0.195 (PQ) from Magick.NET at the median, other ten-bit files 0.147 to 0.153.

## The app died on the S24 first

In run 53009690538 the app ended after 62 s and about 310 pictures, with no error of its own: Android had been ending other
apps for want of memory, up to the home screen. Two photos of 5712 × 4284 in ten bits, each coded in one piece, were in
Qualcomm's decoder at once. A frame of one takes about 75 MB there (rows of 8,704 bytes, 5,728 of them, and half as much
again for colour), and a codec keeps several. `DecodingRoom` lets two photos of 24 megapixels be decoded at once, which is
right for photos in small tiles. That Android ended the app for its memory is read from the log around it; no line says so.

With a HEIC in a piece of more than 12.5 megapixels decoded by itself, the same model read all 423. Two such pieces were in
the hardware together 3 times before and never after; at most 48.9 million pixels before and 24.5 after; and Android
ended apps in the background only.

## Not checked

- The S24 with the fix more than once, and the other two phones with it.
- A whole library scanned on a phone; a photo straight from a camera (the ten-bit files were made from iPhone photos).
- A newer MediaTek (Dimensity), and Android 11 to 14 and 17 on the ten-bit way.
