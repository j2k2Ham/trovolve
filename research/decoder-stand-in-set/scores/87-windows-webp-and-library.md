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

`count87/count.py` over Jamie's Phone Pictures and the external disk's backup folder, read only, every picture the scan
takes in (`_Trovolve_Removed` skipped), the format by the file's first bytes.

### Phone Pictures, 5,578 pictures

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

### The external disk, 43,284 pictures

| Format | Colour description | Pictures |
|---|---|---|
| JPEG (42,671) | no ICC, EXIF sRGB | 36,335 |
| | no ICC, nothing said | 2,623 |
| | ICC matrix, sRGB | 1,898 |
| | ICC matrix, Display P3 | 1,711 |
| | no ICC, EXIF uncalibrated (none R03) | 47 |
| | ICC built on tables: Apple's Wide Color Sharing Profile, every one | 34 |
| | ICC matrix, Adobe RGB | 22 |
| | ICC grey | 1 |
| PNG (535) | no ICC, nothing said | 373 |
| | no ICC, sRGB chunk | 135 |
| | ICC matrix, Display P3 | 26 |
| | ICC matrix, Adobe RGB | 1 |
| GIF (6) | no ICC | 6 |
| not a picture (72, all named `.jpg`) | 7 Mac AppleDouble sidecars (`00 05 16 07`), 3 empty, 62 whose first bytes are no picture format | 72 |

None of: HEIC, BMP, TIFF, WebP or AVIF; a ProPhoto RGB or other matrix profile; Adobe RGB by EXIF (R03); nclx. 2 files
named `.png` hold JPEG. The 72 that are not pictures are refused by `PictureSignature` as unreadable, on every route.

### Together, 48,862 pictures

- **No TIFF, BMP or WebP at all**; 593 PNG and 8 GIF. HEIC only in Phone Pictures.
- **Matrix profiles** cover Display P3 (5,729), sRGB (2,041) and Adobe RGB (23); no ProPhoto RGB or other.
- **Table-based profiles: 43 pictures, 0.09%, every one Apple's Wide Color Sharing Profile**, the one kind #88 is about.
- **Grey profiles: 4.** **nclx: 239**, all in Phone Pictures. **Adobe RGB by EXIF alone: none.**

## The library's own table-based, grey and Adobe RGB profiles through Windows

Copied to a scratch folder (renamed by number) and measured as above; counts and figures only here:

| Pictures | Route | Same file vs Magick.NET, affLuma median / max | gradNorm median / max | Sharpness / Magick.NET |
|---|---|---|---|---|
| Apple's Wide Color Sharing Profile, Phone Pictures (9) | WIC's transform (ADR 0003's fallback) | 0.435 / 0.942 | 0.400 / 0.830 | 1.022–1.074 |
| Apple's Wide Color Sharing Profile, the disk (34) | WIC's transform | 0.822 / 1.234 | 0.546 / 0.938 | 1.013–1.094 |
| Adobe RGB, the disk (22 JPEG, 1 PNG) | Trovolve's matrix conversion | 0.018 / 0.084 | 0.029 / 0.087 | 0.999–1.000 |
| Adobe RGB, the disk | WIC alone | 0.277 / 1.049 | | 0.991–1.018 |
| Grey, Phone Pictures (3) | every route | 0.000 / 0.000 | | 1.000 |

- **Apple's own table-based profile is read as far off by WIC as #82's made copies were** (0.77–1.41): over the 0.5 limit
  for most of the 43, so a duplicate of one of them read another way (its HEIC, an sRGB copy sent by a messaging app)
  could split into a similar shot. No pair among the 43 themselves changes verdict (0 of 561 and 0 of 36), as each is a
  different capture.
- **Adobe RGB meets the bar** through Trovolve's conversion, as #82's copies did.

## The tool

`count87/count.py <folder> …` prints only counts. It reads a JPEG's APP1 and APP2 segments, a PNG's chunks before
IDAT, a TIFF's first IFD, a WebP's chunks, a GIF's `ICCRGBG1012` extension, a BMP's V5 header and a HEIF's `meta` box
(the primary item's colour box, or its first tile's, and its EXIF item). A profile is a matrix one when it has `rXYZ`,
`gXYZ`, `bXYZ` and `rTRC`, and its family is the one whose D50 primaries it holds within 0.01. Checked on the stand-in
set, whose roles it reads as made: 68 HEIC, 74 JPEG, the PNG and 24 made copies in Display P3; the 12 stripped copies with no ICC;
5 each of Adobe RGB, ProPhoto RGB, ICC v4 sRGB and Adobe RGB by EXIF; 10 table-based; and the nclx twins as 12/1/6 and
1/13/6.
