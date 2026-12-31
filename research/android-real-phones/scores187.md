# Issue #187 (and #185): the Trovolve app itself on real phones

Run in Firebase Test Lab on 2026-12-31 by `research-test-lab-app.yml`, with `main` at 6fc6c9e and `app/app.patch`: the
app's self-check, then 423 of the stand-in pictures read as a scan reads them (`app/pack.sh`: all but two of the three nclx
sets and two of every three captures' HDR copies), each phone's readings held to Magick.NET's by Trovolve's own tests. What
the phones wrote is in `app/results187.zip`.

| | Galaxy S24 (`e1q`) | Pixel 8a (`akita`) | Galaxy A16 (`a16`) |
|---|---|---|---|
| Android, chip | 16, Qualcomm SM8650 | 15, Tensor G3 | 15, MediaTek Helio G99 (MT6789) |
| Run | 53016764030, with the fix below | 53009690538, without it | 53009690538, without it |
| Self-check | passed | passed | passed |
| Ten-bit check picture, from what was measured | 0.0000 | 0.0000 | no decoder for ten bits |
| Names the app reads by | no "without ten bits" | the same | the same |
| Read | 378: 51 in ten bits, 42 of them HDR | the same | 323, none in ten bits |
| Waiting | 24 camera, 8 HDR (4:2:2), 12 TIFF | 22, 8, 12 | 33, 50, 12 |
| Bars broken, verdicts different | none, 0 | none, 0 | none, 1 within 2% of a limit |
| Read by Android itself, matched only as identical files | 1 | 3 | 5 |
| Time, most memory held | 93 s, 3.0 GB | 103 s, 2.8 GB | 213 s, 1.9 GB |

- **The S24 and the Pixel give the same signature, byte for byte, for every one of the 378 pictures both read.** The A16
  gives the same for HEIC, and others for 127 JPEGs, as its Android decodes JPEG otherwise: 0.019 from Magick.NET at the
  median and 0.248 at most, where the other two read 0.012 and 0.064.
- HDR copies read 0.151 (HLG) and 0.195 (PQ) from Magick.NET at the median, other ten-bit files 0.147 to 0.153.

## The app died on the S24 first

In run 53009690538 the app ended after 62 s and about 310 pictures, with no error of its own: Android had been ending other
apps for want of memory, up to the home screen. Two photos of 5712 × 4284 in ten bits, each coded in one piece, were in
Qualcomm's decoder at once. A frame of one takes about 75 MB there (rows of 8,704 bytes, 5,728 of them, and half as much
again for colour), and a codec keeps several. `DecodingRoom` lets two photos of 24 megapixels be decoded at once, which is
right for photos in small tiles. That Android ended the app for its memory is read from the log around it (`evidence.txt` in the zip); no line says so.

Two forms of a fix were run, each once and each going through all 423, on the same model but another of its variants
(SM-S921U1, where the app had died on an SM-S921W):

| | Without | A piece over 12.5 megapixels by itself (53013413830) | A piece takes twice the room (53016764030), kept |
|---|---|---|---|
| Two large pieces in the hardware together | 3 times | never | never |
| Most pixels in the hardware at once | 48.9 million | 24.5 million | 24.5 million |
| Other apps Android ended | 51, the home screen last | 55, all in the background | 43, all long unused |

The first form still let three photos of 12 megapixels in one piece be decoded together, which the review found. The phone is
short of memory either way.

## Not checked

- The other two phones with the fix, and photos of about 12 megapixels in one piece several at once.
- A whole library scanned on a phone; a photo straight from a camera (the ten-bit files were made from iPhone photos).
- A newer MediaTek (Dimensity), and Android 11 to 14 and 17 on the ten-bit way.
