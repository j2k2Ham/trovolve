# Issue #87: WebP on Windows 11, and how common each format and colour description is

Measured on Jamie's PC (Windows 11 Home 10.0.26300, x64) on 2026-12-21, with the HEVC Video Extensions 2.5.55.0, the HEIF
Image Extensions 1.2.70.0 and the WebP Image Extensions 1.2.47.0. Trovolve's code at `6eb3e31`, as for #61 to #82.

## WebP, and the copies beside HEIC, on Windows

`StandIn measure` with `magick`, `wic`, `wicown` and `mfown` over the stand-in set with `made-copies.zip` and
`other-copies.zip` (237 pictures, the nclx twins aside), scored as #82 was (`STANDIN_REF=magick STANDIN_SAME=0.40`,
`score` and `other`). Every route read all 237. The measures, `score.md` and `other.md` are `measures-87.zip` on the
pre-release.

ADR 0003's route is `mfown` (HEIC through Trovolve's HEIF reader and Media Foundation; everything else through WIC with
Trovolve converting a matrix profile, WIC's transform for any other). `wicown` is the same with HEIC through WIC, the
fallback; `wic` is WIC alone.

| Route | Verdicts unlike Magick.NET's (of 27,966 pairs) | Same file vs Magick.NET, median (HEIC / JPEG / WebP) | Sharpness outside 10% |
|---|---|---|---|
| `mfown` (ADR 0003) | 64, every one holding a table-based copy (63 the perceptual one, 1 the relative one) | 0.026 / 0.013 / 0.014 | 0 of 237 |
| `wicown` | 64, the same pairs | 0.220 / 0.013 / 0.014 | 0 of 237 |
| `wic` | 141 | 0.266 / 0.215 / 0.229 | 0 of 237 |

- **WebP meets the bar through Windows' WebP extension.** The lossless copies (Display P3 profile, converted by
  Trovolve) read 0.014–0.023 from Magick.NET, the lossy ones (no profile) 0.000; every pair of a WebP with its original
  HEIC, the iPhone's JPEG and the other copies gets Magick.NET's verdict but those with the table-based copy; none of the
  WebP's same-capture pairs is over 0.40 (at most 0.058 lossless, 0.246 lossy, to the original). WIC alone reads the
  lossless copies up to 0.711 off and puts 2 lossy pairs over 0.40.
- **The copies beside HEIC:** with the originals now decoded on Windows (GitHub's had no HEVC extension), no pair of a
  HEIC with a copy in another profile or format differs from Magick.NET but those holding the table-based copies, the
  finding of #82 (#88). No same-capture pair holding a copy is over 0.40 on ADR 0003's route but not through Magick.NET.
- **TIFF:** Display P3 16-bit 0.084–0.135 from Magick.NET, every verdict Magick.NET's.

## How common each kind is

`count87/count.py` over Jamie's Phone Pictures, read only, every picture the scan takes in (`_Trovolve_Removed`
skipped), the format by the file's first bytes. The external disk was not connected; its count is still to do.

**5,578 pictures:**

| Format | Colour description | Pictures |
|---|---|---|
| HEIC (2,782) | ICC matrix, Display P3 | 2,523 |
| | nclx 12/1/6 | 237 |
| | nclx 2/2/6 | 2 |
| | no ICC, EXIF uncalibrated (every one a panorama, CustomRendered 6, no interoperability index) | 20 |
| JPEG (2,736) | ICC matrix, Display P3 | 1,446 |
| | ICC matrix, sRGB | 143 |
| | ICC built on tables: Apple's Wide Color Sharing Profile (ICC v4, input class, A2B0–A2B2) | 9 |
| | ICC grey: Apple's Generic Gray Gamma 2.2 | 3 |
| | no ICC, EXIF sRGB | 638 |
| | no ICC, EXIF uncalibrated (no interoperability index; 9 panoramas) | 188 |
| | no ICC, nothing said | 309 |
| PNG (58) | no ICC, sRGB chunk | 34 |
| | ICC matrix, Display P3 | 23 |
| | no ICC, nothing said | 1 |
| GIF (2) | no ICC | 2 |

None of: BMP, TIFF, WebP or AVIF; an Adobe RGB, ProPhoto RGB or other matrix profile; Adobe RGB by EXIF (R03); a file
whose contents are not what its extension says.

## The library's own table-based and grey profiles through Windows

The 9 JPEGs with Apple's Wide Color Sharing Profile and the 3 with its grey profile, copied to a scratch folder and
measured as above (counts and figures only here):

- **Table-based (9):** WIC's transform, which ADR 0003's route leaves such a profile to, reads them 0.435 from
  Magick.NET at the median and 0.942 at most (gradNorm 0.400 / 0.830); sharpness within 7.4%. So a real profile in a real
  library is read as far off as #82's made copies were, and a duplicate of one of them read through another route
  (its HEIC, or an sRGB copy) could split into a similar shot.
- **Grey (3):** every route reads them exactly as Magick.NET does (0.000).

## The tool

`count87/count.py <folder> …` prints only counts. It reads a JPEG's APP1 and APP2 segments, a PNG's chunks before
IDAT, a TIFF's first IFD, a WebP's chunks, a GIF's `ICCRGBG1012` extension, a BMP's V5 header and a HEIF's `meta` box
(the primary item's colour box, or its first tile's, and its EXIF item). A profile is a matrix one when it has `rXYZ`,
`gXYZ`, `bXYZ` and `rTRC`, and its family is the one whose D50 primaries it holds within 0.01. Checked on the stand-in
set, whose roles it reads as made: 68 HEIC, 74 JPEG, the PNG and 24 made copies in Display P3; the 12 stripped copies with no ICC;
5 each of Adobe RGB, ProPhoto RGB, ICC v4 sRGB and Adobe RGB by EXIF; 10 table-based; and the nclx twins as 12/1/6 and
1/13/6.
