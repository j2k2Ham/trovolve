# Issue #161: 10-bit and wide HEIF on real phones

Measured in Firebase Test Lab on 2026-12-23 with `Measure161` (`probe/src/androidTest/.../Measure161.java`), in run
51284691936 of `research-test-lab-161.yml`, scored in the same run by `m161/score161.py` with Trovolve's code at c7bc09b
(its `ImageFingerprint`, `Pixels` and `PhotoMatcher` identical to those of #84's 6eb3e31) and StandIn bd069e9 with
#92's patch. The measures are `measures-161.zip` on the pre-release `decoder-stand-in-set`: what each phone wrote
(records, codecs, log), StandIn's measures of each route, and `report.md`, the whole scoring with
`cameras-report.md` and `hdr-report.md`.

| | Galaxy S24 | Galaxy A35 | Pixel 8a | Galaxy A16 |
|---|---|---|---|---|
| Android | 16 (API 36), Samsung's | 16 (API 36), Samsung's | 15 (API 35), Google's | 15 (API 35), Samsung's |
| Chip | Qualcomm SM8650 | Samsung Exynos 1380 (s5e8835) | Google Tensor G3 | MediaTek Helio G99 (MT6789) |
| Maker's HEVC decoder | `c2.qti.hevc.decoder`: Main, Main10, HDR10, HDR10+; to 8192; lists P010 | `c2.exynos.hevc.decoder`: Main, Main10, HDR10, HDR10+; to 8192; lists P010 | `c2.exynos.hevc.decoder`: the same, to 7680 | `c2.mtk.hevc.decoder`: Main only, to 2560; no P010 |
| Android's software decoder | Main, Main Still, to 4096 | the same | the same | the same, to 1920 × 1088 as listed |
| Run | all 93 files in 7.7 min | all 93 in 15.8 min | the app died at 13.6 min (below): 3 of 4 captures, 6 of 19 HDR captures | all 93 in 2.1 min |

The files, 93: #84's camera-shaped files made from four stand-in photos (54 of `cameras84.zip`: 10-bit 4:2:0, 4:2:2 and
4:4:4, grids and single images, 8-bit tiles and a single image wider than 4096, and HLG and PQ), Android CTS's 10-bit
HEIC (OPPO's), and #92's PQ and HLG copies of 19 stand-in captures with a gain map (every third, 38 files).

Four routes, each file through each:

- **hw**: Trovolve's HEIF reader around the maker's hardware decoder, asked for flexible YUV (what a decoder hands back
  by default, 8-bit on every phone here).
- **hw10**: the same, asked for P010 (`COLOR_FormatYUVP010`) on a 10-bit stream, where the decoder lists it.
- **sw**: the same around Android's software decoder, ADR 0003's route today.
- **conv**: ImageDecoder the converting way, ADR 0003's fallback.

The reader's routes make YCbCr into RGB on the phone (`Tone161`): by the file's colour box, else the stream's; P3 to
sRGB as ADR 0003 does; PQ and HLG through #92's BT.2446 A (checked in each build against `curves92.py`: 99.4% of values
exact, none more than two levels apart). Each picture was then reduced to 512 on the phone by `Pixels83` (Trovolve's
`Pixels` in Java) and measured with Trovolve's code. Each is held to Magick.NET's reading of the same file (an HDR copy to
Magick.NET's through BT.2446 A, #92's yardstick) and to ADR 0003's bar: Magick.NET's verdict against the original and
its iPhone JPEG, same-capture pairs within 0.40, sharpness within 10%.

## The questions of issue #161

**Does the maker's hardware decoder, behind Trovolve's reader, decode 10-bit 4:2:0 and 8-bit wider than 4096?**

- **Qualcomm, Exynos and Tensor: yes, every one.** 10-bit 4:2:0 grids of 512 tiles, 10-bit single images
  (3072 × 2304), the OPPO file, 8-bit tiles 5712 wide, an 8-bit single image of 5712 × 4284, and every PQ and HLG copy
  (single images of 5712 × 4284). The S24 and the A35 decoded all 55 such files, the Pixel 8a all 26 it reached.
- **MediaTek's Helio G99: no.** Its decoder takes Main only and nothing over 2560, so it refuses every 10-bit file and
  every file wider than that; it decodes only the 8-bit 512 tiles, which the software decoder already reads.
- **No decoder anywhere decodes 4:2:2 or 4:4:4**, hardware or software, on any of the four (the output stalls or the
  decoder fails), as on the S24 and Pixel 5 in issue 83.

**How far do its samples read from libheif's reading (Magick.NET)?**

- **Asked for P010, the decoder hands back 10-bit samples, and the three makers give the very same measures**, byte for
  byte, on every file all three decoded (the 13 camera-shaped and OPPO 10-bit files, the 38 HDR copies). Against Magick.NET:
  0.146 (10-bit grid), 0.151 (10-bit single image), 0.143 (OPPO), median; within the 0.12–0.15 #84 reported for Media
  Foundation behind the reader on the same kinds, the gap a Q8 yardstick leaves on every 10-bit picture (#82).
- **Asked for flexible YUV, it hands back 8-bit, and each maker reduces 10 bits to 8 its own way**: 0.198 on Qualcomm,
  0.25–0.26 on Exynos and Tensor, and the A35 and the Pixel 8a (both `c2.exynos`) differ from each other on every 10-bit
  file. Measures of one 10-bit file would then differ by phone.
- **8-bit files read as through the software decoder**: 0.019–0.028 from Magick.NET, the same measures on every phone,
  the wide files included.
- **To the bar: every route on every phone gives Magick.NET's verdict on every pair it can judge** (each 10-bit and wide
  file against its original and its iPhone JPEG; PQ and HLG camera files left out, as Magick.NET reads their code values),
  same-capture pairs within 0.157 through P010 and 0.27 at most through any route, sharpness 0.993 to 1.009 of Magick.NET's.

**Does ImageDecoder, the converting way, decode the 10-bit, 4:2:2, 4:4:4 and wide files, and to the bar?**

- **Not 4:2:2 or 4:4:4 on any phone.**
- **10-bit and wide, by phone:**

  | | 10-bit grid | 10-bit single | OPPO 10-bit | wide 8-bit tiles | wide 8-bit single | PQ, HLG copies |
  |---|---|---|---|---|---|---|
  | S24 | yes (0.26) | **no** | yes (0.26) | **no** | **no** | **no** |
  | A35 | yes (0.26) | yes (0.25) | yes (0.26) | yes (0.07) | yes (0.07) | yes, far off (below) |
  | Pixel 8a | **no** | **no** | yes (0.14) | yes (0.07) | yes (0.07) | **no** |
  | A16 | **no** | **no** | **no** | yes (0.22) | **no** | **no** |

  ("invalid input" for each refusal.) What it decodes meets the bar, but which files it decodes is the maker's: the two
  Android 16 Samsungs disagree on half the kinds.
- On the A16 (MediaTek) every picture it decodes, the 8-bit tiles too, reads 0.22 from Magick.NET where the other three
  read 0.07–0.10; within the bar.

**PQ and HLG, for #92's mapping:**

- **Through the reader with P010 and BT.2446 A on the phone, an HDR copy reads 0.130 (PQ) and 0.075 (HLG) from
  Magick.NET's BT.2446 A rendering**, median, and keeps #92's verdicts: of 19 captures, 1 a duplicate of its original and
  18 similar shots, none unmatched (#92: 1 / 56 / 0 of 57); a PQ and an HLG copy of one capture 0.045 apart, all 19
  duplicates (#92 through Magick.NET: 0.095). Identical on the S24, the A35 and the Pixel 8a.
- With 8-bit samples (flexible YUV) the same verdicts, but 0.16–0.26 from the yardstick and 0.18–0.23 between a capture's
  PQ and HLG copies.
- **ImageDecoder draws an HDR copy into sRGB on the A35 only**, its own way: 3.50 (PQ) and 2.28 (HLG) from BT.2446 A, and
  16 of 19 PQ copies then match their original not at all, as #92 found for HDR taken without tone mapping. The S24, the
  Pixel 8a and the A16 refuse them.

## Times

A 24-megapixel 10-bit grid, whole (decoding, YCbCr to RGB in plain Java, P3 or tone mapping), median: S24 2.9 s
(decoder 1.0 s), Pixel 8a 4.1 s (1.5 s), A35 5.2–5.4 s (1.7–1.9 s): the same as the software decoder on the 8-bit grid on
the same phone (2.9, 4.1, 5.3 s). P010 costs no more than 8-bit. A PQ copy, a single image of 24 megapixels, with BT.2446 A
in Java lookup tables: 3.7–3.9 s on the S24, 5.5–6.1 s on the Pixel 8a, 7.0–7.5 s on the A35. Trovolve's conversion is to
be C# with SIMD (ADR 0003) and was not measured.

## Beside the questions

- **The Pixel 8a's app died** at 13.6 minutes, on a 4:4:4 single image, after the Exynos decoder had stalled on it twice:
  a SIGSEGV in the probe's own copy into a codec's buffer (`Measure161.planes`, `ByteBuffer.put`), a buffer whose memory
  had gone with its codec. It is the probe's fault, not the decoder's, but it shows what Trovolve's reader must keep to:
  touch a codec's buffers only while that codec runs, and give a stalled decoder up whole. Test Lab counted the run as
  failed; what the phone had written came back.
- **The A16's software decoder** lists 1920 × 1088 at most, yet decoded the 3072 × 2304 8-bit single images, as in issue
  83 the A03s's took the stand-in set's tiles.
- **The hardware decoders report a 10-bit stream's standard, range and transfer (HLG, ST 2084) on their output**, as
  the colour box says; the probe read the box first.

## Not checked

- 4:2:2 or 4:4:4 on any phone beyond these four; a MediaTek Dimensity (a newer MediaTek with Main10); Android 12, 13, 14
  or 17 on these routes.
- Real cameras' and phones' own 10-bit files beyond OPPO's (the camera files are made from stand-in photos, #84).
- Trovolve's own C# reader and SIMD conversion on a phone; a whole first scan.
- The Pixel 8a's last two captures and 13 of its HDR captures (the app died first).
