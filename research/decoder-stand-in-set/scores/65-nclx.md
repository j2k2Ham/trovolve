# nclx HEIC that may be public (#65, 2026-12-02)

ADR 0002 renders a HEIC whose colour box is nclx 12/1/6 (Display P3 primaries, the BT.709 transfer, the BT.601 matrix) as Display P3 with the sRGB curve, to be confirmed against ImageIO. The stand-in set could not confirm it: the primary picture of every HEIC in it carries an ICC profile.

## Which files in the ground truth are nclx

Read with `nclx/colour_boxes.py`, which finds the colour box tied to the primary picture through `ipma` (MetadataExtractor's `icc` flag is set by the auxiliary pictures' profiles, not the primary's). Counts only.

| Colour box of the primary picture | Files | What wrote them |
|---|---|---|
| nclx 12/1/6, full range | 237 | Photos' edited renders (`IMG_E…`), iPhone 15 Pro Max, iOS 17.1 (118), 17.1.1 (8), 17.2.1 (9), 17.3 (24), 17.3.1 (23), 17.4.1 (55) |
| nclx 2/2/6 (unspecified), full range | 6 | 4 pictures of 1920 × 884 with no EXIF date or software (iPhone 13 Pro Max 2, iPhone 16 Pro Max 2); 2 captures at half size (2856 × 2142), iPhone 17 Pro Max, iOS 27.0.1 |
| ICC profile | 3,698 | every other HEIC, originals and edits alike |
| none MetadataExtractor could read | 20 | |

- Edited renders from every other iOS version in the set (15.3.1 to 17.0.3, 18.5 to 18.6.2, 26.1 to 26.5, 27.0.1) carry an ICC profile: the 12/1/6 files come from iOS 17.1 to 17.4.1 alone. Of the 247 edited renders made on those versions, 237 are nclx and 10 ICC.
- Every 12/1/6 file also carries profiles on its auxiliary pictures (a 4,508-byte profile on one, and on 217 files 356-byte ones on five more), but none on the primary picture or its tiles.
- No camera original in the ground truth is nclx 12/1/6.

So a public 12/1/6 file from an iPhone would need an edit saved on iOS 17.1 to 17.4.1. Jamie's iPhone runs iOS 27, whose edits carry an ICC profile (the stand-in set's nine).

## Made: nclx twins of the stand-in set

`nclx/make_nclx.py` rewrites each of the set's 68 HEIC (59 captures and 9 edits) byte for byte, but for the primary picture's colour box: its Display P3 profile (536 bytes, shared by the grid and its tiles) becomes an nclx box. The HEVC data is untouched; the meta box shrinks by 529 bytes, and every item location past it moves back by as much. Three twins of each:

| Folder | nclx | What it tells |
|---|---|---|
| `12-1-6/` | P3 primaries, BT.709 transfer, BT.601 matrix | the colour box an iOS 17 edit wrote |
| `12-13-6/` | P3 primaries, sRGB transfer | what ADR 0002 says 12/1/6 means |
| `1-13-6/` | sRGB primaries and transfer | a control: a decoder that reads the box must desaturate it against the original |

204 files, checksums in `nclx/NCLX-SHA256SUMS`. They are made from the published set, so they are as public as it is, carry no location, and need no upload: anyone with the set makes them again.

```sh
python -I research/decoder-stand-in-set/nclx/make_nclx.py stand-in/originals nclx-twins
```

Each twin still pairs with its capture's JPEG in `iphone-jpeg/`, a duplicate pair with Display P3 on the JPEG's side.

## Checked on Jamie's PC

- **libheif (Magick.NET 15.1.0, `nclx/check.cs`):** all 204 twins decode at the original's size to exactly the original's samples (0 values differ), with no ICC profile attached.
- **Windows' HEIF decoder (WIC through WPF, profile ignored):** on four files, the 12/1/6 twin reads 8 to 13 levels lighter than the original in mean R, G and B, as #43 found for Apple's own nclx files (7 to 14); the 1/13/6 twin reads exactly as the original; the 12/13/6 twin is converted from P3 (about as light, its colours moved). So WIC treats the twins as it treated Apple's nclx files.

Not checked: ImageIO and Android on the twins (the next ticket); whether ImageIO also reads the colour description in the HEVC stream's VUI, which the twins keep from the original (the 1/13/6 control shows it).
