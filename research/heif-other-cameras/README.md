# What HEIC and HEIF files from cameras other than an iPhone hold

Research for issue #81 of the map #41 (decoding pictures without Magick.NET), gathered 2026-12-21. ADR 0003 (branch `feature/os-decoders`) gives Trovolve its own small HEIF reader for what an iPhone writes:
- a grid of 8-bit HEVC tiles;
- rotation (`irot`);
- an ICC `prof`, or nclx 12/1/6, 12/13/6 or 1/13/6.

It hands the HEVC data to Media Foundation on Windows and to `c2.android.hevc.decoder` on Android. Anything else falls back to WIC or ImageDecoder. This note asks what other makers write, and which of it falls outside that shape.

Sources are makers' manuals and help pages, the Android, Microsoft and Apple documentation, AOSP source, and the issue trackers of libheif, libvips and Immich. Beside them, **11 real files were taken apart here**, box by box, with the scripts in [`tools/`](tools/):
- 9 attached to public issues by their owners, from Samsung (2), Xiaomi, Canon (2), Fujifilm (2) and Sony (2);
- 2 from Android's CTS: an OPPO phone's file and a HeifWriter file.

The scripts read the brands, items, references and each item's properties, the grid, the `colr` box and ICC header, the `hvcC` profile, chroma and bit depth, and the colour signalling in the HEVC SPS's VUI. Each file was also decoded through ImageIO on a Mac (macOS 27.3) to see what Apple's decoder makes of it. No file was decoded on Windows or Android here.

Where a claim rests on one file, one report or inference, it says so. "Samples" means the files in [Files taken apart](#files-taken-apart).

## Short answer

- **Phones** (Samsung, Xiaomi, OPPO, and Android's own camera stack) write the same overall shape as an iPhone:
  - a grid of 512 × 512 HEVC tiles, 4:2:0;
  - `irot` for rotation;
  - an ICC profile or no colour box.

  The differences:
  - **Samsung** (S24, S25 Ultra) adds an ISO 21496-1 gain map. It is a second grid marked `urn:com:samsung:photo:2024:aux:hdrgainmap`, with a `tmap` derived item and a `tmap` brand. The primary stays 8-bit, so a reader that decodes only the primary is unaffected. Its ICC profile, "DCI-P3 D65 Gamut with sRGB Transfer", is a v4 matrix profile with Display P3's primaries and the sRGB curve.
  - **OPPO's** 10-bit file (Main10, ICC Display P3) falls outside on bit depth.
  - **Pixel phones** write JPEG and Ultra HDR JPEG. No source found says the Pixel Camera app writes HEIC.
- **Cameras** (Canon, Sony, Fujifilm, Nikon, Panasonic) all write 10-bit HEVC. All the camera samples are **4:2:2** (HEVC Range Extensions, `hvcC` profile 4) under the major brand `heix`. Sony also offers 4:2:0 10-bit, and Panasonic documents 4:2:0 10-bit.
  - Colour is nclx, never ICC, in every camera sample:
    - Canon writes BT.2100 PQ (9/16/9, full range); HEIF on Canon comes with HDR PQ.
    - Sony and Fujifilm write sRGB with a BT.601 matrix (1/13/5) when HLG is off. Sony's HLG still mode is BT.2100 (BT.2020 gamut).
    - Nikon writes HEIF only in its HLG tone mode, BT.2100.
    - Panasonic offers SDR or HDR (HLG, BT.2100) HEIF.
  - Tiles are large (2048 × 1024 up to 3936 × 2592) in 2 × 2, 3 × 3 or 4 × 3 grids. The colour box is on the tiles only, not on the grid item.
- **Nothing found** writes `clap` or `imir` on a primary image, alpha, depth maps, or AVC in HEIF:
  - JPEG appears only as **thumbnail items**, in Sony and Fujifilm files.
  - Depth and alpha in HEIF from Android phones were not established either way.
- **Falls outside an iPhone-shaped reader:** every camera file, on 10-bit, 4:2:2 and PQ or HLG; and 10-bit phone files such as OPPO's. Even with a reader that took them:
  - **Media Foundation's** documented HEVC decoder takes Main, Main Still Picture and Main10 at 4:2:0 only, up to 4096 × 2304.
  - **Android's software decoder** takes 8-bit Main and Main Still Picture at 4:2:0 only, up to 4096 × 4096.
  - **WIC is not documented to read 10-bit or 4:2:2** at all. Zoner's help page says Microsoft's extension does not cover "most 10-bit HIF files, 4:2:2 or 4:4:4 chroma subsampling, HDR". Adobe says Canon HIF is not supported through Windows' codecs. So on Windows, camera HEIF probably has **no route** in Trovolve's current plan. That is inference from vendors' statements, not tested.
  - **ImageIO** on macOS 27.3 decoded every camera sample here at 10 bits, in the right colour space (Canon as BT.2100 PQ), and found Samsung's ISO gain map.
- **Two kinds of file contradict themselves**, which matters to any reader and to the Magick.NET (libheif) yardstick:
  - In both Sony files and both Fujifilm files, the `colr` box and the HEVC bitstream disagree on range, and for Fujifilm on the matrix too.
  - A Xiaomi file has no `colr` box and a bitstream that says identity matrix (RGB), though its data is YCbCr. libheif renders it green; ImageIO on macOS 27.3 renders it black. The file may have been re-encoded by an app.

## What an iPhone-shaped reader takes (ADR 0003)

| Feature | Taken | Otherwise |
| --- | --- | --- |
| Primary item | `grid` of `hvc1` tiles | A single coded image falls back |
| Bit depth, chroma | 8-bit, 4:2:0 | 10-bit falls back; 4:2:2 is not named in the ADR (below) |
| Transform | `irot` (the prototype reads `imir` too) | `clap` falls back |
| Colour | ICC `prof`, or nclx 12/1/6, 12/13/6, 1/13/6 | Other nclx: values shown as they are |
| Decoder | Media Foundation (Windows), `c2.android.hevc.decoder` (Android) | WIC, ImageDecoder |

## Files taken apart

All were inspected with [`tools/heifinfo.py`](tools/heifinfo.py) (boxes, with [`tools/sps.py`](tools/sps.py) for the SPS) and decoded with [`tools/imageio.swift`](tools/imageio.swift) on macOS 27.3.

"Tiles" is the first tile's `hvcC` and size. "colr" is the box, and the item it sits on. "SPS" is the VUI's colour description and `video_full_range_flag`, given as primaries/transfer/matrix.

| Maker, model (Exif) | Source | Brands | Primary | Tiles | colr | SPS | Other items | ImageIO, macOS 27.3 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Samsung Galaxy S24 | [libheif #1612](https://github.com/strukturag/libheif/issues/1612) | heic, mif1, tmap | grid 6 × 8 → 4000 × 3000 | Main, 4:2:0, 8-bit, 512 × 512 | ICC "DCI-P3 D65 Gamut with sRGB Transfer" on grid and tiles; the box is 634 bytes, the profile's header says 632 | 5/6/6 full | 512 × 384 thumbnail; gain-map grid 2 × 2 → 1000 × 750, nclx 2/2/2 full, `auxC urn:com:samsung:photo:2024:aux:hdrgainmap`; `tmap` item (primary + gain map); 2 `mime` items | Decoded 8-bit; ISO gain map 1000 × 750 found |
| Samsung Galaxy S25 Ultra | [libvips #5132](https://github.com/libvips/libvips/issues/5132) | heic, mif1, tmap | grid 6 × 8 → 4000 × 3000, `irot` 270 | Main Still Picture, 4:2:0, 8-bit, 512 × 512 | As S24, 632 bytes, consistent | 5/6/5 full | As S24 | Decoded 8-bit; ISO gain map found; Orientation 6 |
| Xiaomi "2203121C" | [libheif #1189](https://github.com/strukturag/libheif/issues/1189) | heic, mif1 | grid 9 × 5 → 2304 × 4448 | Main Still Picture, 4:2:0, 8-bit, 512 × 512 | **none** | **0/6/0 limited (matrix 0 = identity)** | none | **All black** (max 0); the reporter says macOS 13.4.1 and Windows 11 Photos showed it correctly, libheif green |
| OPPO Find X3 Pro | AOSP CTS [`heifimage_10bit.heic`](https://android.googlesource.com/platform/cts/+/refs/heads/main/tests/tests/graphics/res/raw/heifimage_10bit.heic) | heic, mif1 | grid 6 × 8 → 4096 × 3072 | **Main10, 4:2:0, 10-bit**, 512 × 512 | ICC "Display P3" (v4, `wtpt` D65) on **tiles only** | 5/13/5 full | none | Decoded 10-bit, Display P3 |
| (Android HeifWriter) | AOSP CTS [`heifwriter_input.heic`](https://android.googlesource.com/platform/cts/+/refs/heads/main/tests/tests/graphics/res/raw/heifwriter_input.heic) | heic, mif1 | 4 grids 3 × 4 → 1920 × 1080 | Main, 4:2:0, 8-bit, 512 × 512 | none | 5/6/6 limited | 4 images in one file | Decoded, count 4 |
| Canon EOS-1D X Mark III | [libheif #219](https://github.com/strukturag/libheif/issues/219) | heix, mif1 | grid 2 × 2 → 5472 × 3648, `irot` 0 | **RExt, 4:2:2, 10-bit**, 2752 × 1856 | nclx **9/16/9 full** (BT.2020, PQ) on **tiles only** | 9/16/9 full | 2 HEVC thumbnails (320 × 214, 1620 × 1080), 4:2:2 10-bit | Decoded 10-bit, BT.2100 PQ |
| Canon EOS R10 | [libheif #1183](https://github.com/strukturag/libheif/issues/1183) | heix, mif1, miaf, MiHA | grid 4 × 3 → 6000 × 4000, `irot` 90 | RExt, 4:2:2, 10-bit, 2048 × 1024 | nclx 9/16/9 full, tiles only | 9/16/9 full | 2 HEVC thumbnails | Decoded 10-bit, BT.2100 PQ |
| Fujifilm X-T5 (firmware 2.03) | [libheif #1010](https://github.com/strukturag/libheif/issues/1010) | heix, mif1 | grid 2 × 2 → 7728 × 5152, `irot` 90 | RExt, 4:2:2, 10-bit, 3936 × 2592 | nclx **1/13/5 full**, tiles only | **5/13/1 limited** | 3 **JPEG** thumbnails (1920 × 1280, 640 × 480, 160 × 120) | Decoded 10-bit, sRGB |
| Fujifilm X-T5 (firmware 1.04) | [libheif #862](https://github.com/strukturag/libheif/issues/862) | heix, mif1 | as above, `irot` 0 | as above | nclx 1/13/5 full | **5/13/1 limited** | as above | Decoded 10-bit, sRGB |
| Sony ILCE-6700 (α6700) | [libheif #1357](https://github.com/strukturag/libheif/issues/1357) | heix, mif1, miaf, MiHA, jpeg, SHIF | grid 2 × 2 → 6192 × 4128 | RExt, 4:2:2, 10-bit, 3136 × 2112 | nclx **1/13/5 limited**, tiles only | **1/13/5 full** | HEVC thumbnails 1616 × 1080 (4:2:2) and 320 × 212 (**Main10 4:2:0**); JPEG 160 × 120 | Decoded 10-bit, sRGB |
| Sony ILX-LR1 | [libheif #1406](https://github.com/strukturag/libheif/issues/1406) | as α6700 | grid 3 × 3 → 9504 × 6336 | RExt, 4:2:2, 10-bit, 3200 × 2112 | nclx 1/13/5 **limited**, tiles only | 1/13/5 **full** | as α6700; thumbnails' `ispe` smaller than coded, with no `clap` (#1406) | Decoded 10-bit, sRGB |

What these show beyond the makers' manuals:
- **The colour box is on the tiles only** in every camera file and in OPPO's. Samsung puts it on the grid too. A reader that looks for `colr` (or bit depth) only on the primary item would see none on those files.
- **Tiles overhang the image.** For example, Fujifilm's 2 × 2 tiles of 3936 × 2592 make 7872 × 5184 for a 7728 × 5152 image. The grid's output size crops them, as the HEIF grid allows; iPhone grids do the same at the edges.
- **The brand is not a reliable signal.** The 4:2:2 camera files carry `heix`, but OPPO's 10-bit file says only `heic`, although the HEIF standard ties `heic` to the Main and Main Still Picture profiles. (That rule is from ISO/IEC 23008-12, read from memory: the standard is paywalled and was not opened.) Bit depth and chroma must be read from `hvcC`.
- **None of the 11 files** has `clap` or `imir` on the primary item, alpha (`auxC …:alpha`), a depth map, or AVC-coded images.

## By maker

### Samsung

- The camera's "High efficiency pictures" setting saves HEIF. Samsung's own support page says only "You can choose to save images in HEIF or RAW formats" ([Samsung US: camera modes and settings](https://www.samsung.com/us/support/answer/ANS10001353)). No Samsung page documenting the file's contents was found.
- **Grid:** 512 × 512 HEVC tiles, 8-bit 4:2:0 (2 samples here). One tile set is Main, the other Main Still Picture.
  - An older Samsung file also had a 512 × 512 grid, with `irot` on both the image and the thumbnail ([libheif #439](https://github.com/strukturag/libheif/issues/439), 2021, one file).
  - 200-megapixel files from the S23 Ultra have "around 576–579 items", which libheif's item limits rejected until 2026-08 ([libheif #1856](https://github.com/strukturag/libheif/issues/1856), one reporter).
- **Colour:** an ICC profile, "DCI-P3 D65 Gamut with sRGB Transfer" (2 samples here):
  - a v4 display profile with matrix and parametric curves;
  - colorants equal to Display P3's;
  - a type-3 `para` curve with sRGB's constants;
  - so the same colours as Display P3 under another name.

  Two things trip software:
  - the S24 file's box holds 2 more bytes than the profile's header declares (634 against 632), which libpng refuses and ExifTool warns about ([libheif #1612](https://github.com/strukturag/libheif/issues/1612));
  - the name contains "sRGB" though the gamut is P3. Immich took it for sRGB ([Immich #34240](https://github.com/immich-app/immich/issues/34240), Galaxy Z Fold8, JPEG and HEIC alike).
- **Gain map:** found in both samples:
  - **ISO 21496-1 gain maps** in HEIC: a `tmap` brand, a 1000 × 750 gain-map grid at a quarter of each side, and a `tmap` derived item whose inputs are the primary and the gain map;
  - the gain-map grid's `auxC` is `urn:com:samsung:photo:2024:aux:hdrgainmap`;
  - ImageIO reports it as `kCGImageAuxiliaryDataTypeISOGainMap`.

  The S25 Ultra file's owner calls it HDR photos, with ISO gain-map metadata ([libvips #5132](https://github.com/libvips/libvips/issues/5132); that issue's long description was written by an AI tool, so only the file itself is relied on here). The primary picture stays 8-bit SDR.
- No 10-bit Samsung HEIC, depth map or alpha was found in sources.

### Google Pixel

No source found says the Pixel Camera app writes HEIC.
- Google's pages and the press describe Pixel 8 and later shooting **Ultra HDR JPEG** (`JPEG_R`) by default ([GSMArena on Ultra HDR](https://www.gsmarena.com/google_photos_gains_support_for_android_14s_new_ultra_hdr_format-news-59770.php); [Android: `ImageFormat.JPEG_R`](https://developer.android.com/reference/android/graphics/ImageFormat#JPEG_R), API 34).
- HEIC on a Pixel is most likely from elsewhere, such as an iPhone's library moved over ([Immich #21482](https://github.com/immich-app/immich/issues/21482), which concerns iPhone files viewed on a Pixel 10 Pro).

That Pixel never writes HEIC is not established, only that nothing says it does.

### Other Android phones, and Android's own camera stack

- **Android's camera** (`ImageFormat.HEIC`, API 29) and AndroidX's HeifWriter tile the image in **512 × 512** HEVC tiles: `kGridWidth` and `kGridHeight` in AOSP's [`HeicEncoderInfoManager.h`](https://android.googlesource.com/platform/frameworks/av/+/refs/heads/main/services/camera/libcameraservice/api2/HeicEncoderInfoManager.h).
- **`ImageFormat.HEIC_ULTRAHDR`** (API 36, Android 16) is "the HEIC brand … with HDR gain map according to ISO/CD 21496-1" ([ImageFormat](https://developer.android.com/reference/android/graphics/ImageFormat#HEIC_ULTRAHDR)). AOSP's [`HeicCompositeStream.cpp`](https://android.googlesource.com/platform/frameworks/av/+/refs/heads/main/services/camera/libcameraservice/api2/HeicCompositeStream.cpp) makes it by capturing P010 (10-bit) and "generating SDR base image and HDR gainmap" with libultrahdr. That means an 8-bit primary plus a gain map, as Samsung's. Read from source; no such file was seen.
- **OPPO Find X3 Pro** (one file, in Android's CTS): **10-bit Main10 4:2:0** tiles of 512 × 512, with ICC Display P3 on the tiles only.
- **Xiaomi** (one file): 512 × 512 tiles, 8-bit, **no colour box**, and an SPS that signals matrix 0 (identity, meaning RGB), which the data is not.
  - The reporter says macOS 13.4.1 and Windows 11 Photos show it correctly. libheif shows it green; its maintainer found "no color-space information in that file (no nclx, no ICC)" ([libheif #1189](https://github.com/strukturag/libheif/issues/1189)).
  - Its size (2304 × 4448) and name suggest it was re-encoded by an app after the camera, so it may not be what the phone writes.
- **Huawei, Honor, Vivo, Motorola, OnePlus:** nothing found.

### Canon

- **When:** HEIF is recorded with **HDR PQ**. Canon's manual on HDR PQ quotes "HDR PQ settings enable the camera to produce HDR images conforming to the PQ specification defined in ITU-R BT.2100 and SMPTE ST.2084 … Shots are captured as HEIF or RAW images" (EOS-1D X Mark III manual, quoted in [libheif #206](https://github.com/strukturag/libheif/issues/206)).
  - Canon's European specification lists colour space "SDR: sRGB and Adobe RGB; HDR PQ: BT.2020" ([EOS R5 Mark II specifications](https://www.canon-europe.com/cameras/eos-r5-mark-ii/specifications/), read through a search engine's extract, as the page refuses automated reading).
  - Canon's software manual lists HEIF among HDR PQ sources for the EOS R1, R3, R5 Mark II, R6 Mark III, other EOS R models, PowerShot V1 and EOS C50 ([Canon: Creating PQ-compliant HDR images](https://cam.start.canon/en/S002/manual/html/UG-05_Synthetic_0060.html)).
  - Whether any Canon writes HEIF without PQ was not established.
- **Content** (2 samples, 1D X Mark III and R10):
  - a grid of 10-bit **4:2:2** HEVC (RExt) tiles;
  - nclx **9/16/9, full range** (BT.2020 primaries, PQ, BT.2020 non-constant matrix) on the tiles, the same in the SPS;
  - `irot` on the grid;
  - HEVC thumbnails, also 4:2:2 10-bit;
  - extension `.HIF`.
- The CR3 raw files Canon writes in HDR PQ mode embed previews that are "basically HEIF format without the file header" ([libheif #206](https://github.com/strukturag/libheif/issues/206)). They are not separate HEIF files.

### Sony

- **Bit depth and chroma:** HEIF is always 10-bit, 4:2:0 or 4:2:2 by the person's choice. The help guide says "HEIF(4:2:0): Switches the file format for still images captured to HEIF 4:2:0 10bit" and the same of HEIF(4:2:2) ([α7 IV Help Guide](https://helpguide.sony.net/ilc/2110/v1/en/contents/TP1000657990.html)).
- **HLG Still Image** works only with HEIF; it records "in the BT.2100 color space (BT.2020 color gamut)", and with it off "in sRGB" ([ILME-FX2 Help Guide, JPEG/HEIF Switch](https://helpguide.sony.net/ilc/2530/v1/en/contents/201h_jpeg_heif_switch.html); other models' guides say the same).
- **Viewing:** Sony warns that "you may not be able to view or edit HEIF files depending on the computer or software" ([Sony HEIF support page, ILCE-1](https://support.d-imaging.sony.co.jp/support/ilc/heif/02/en/index.html)).
- **Content** (2 samples, α6700 and ILX-LR1, both 4:2:2 and HLG off):
  - a grid of 10-bit 4:2:2 tiles;
  - `colr` nclx **1/13/5 limited** on the tiles, while the SPS says **1/13/5 full**;
  - an HEVC thumbnail at 4:2:2, a small one at Main10 4:2:0, and a JPEG thumbnail item;
  - brands including `jpeg` and `SHIF`.

  libheif's maintainer, on an α1 II-era file with the same mismatch: "The file is broken … full range should be 1 … If they disagree, the HEIF property should take precedence … the libheif output is correct and ffmpeg is wrong" ([libheif #1770](https://github.com/strukturag/libheif/issues/1770), 2026-04, which the reporter says affects "some .HIF files across multiple camera bodies"). Two more bodies are confirmed here.

  Which range Sony meant, and which ImageIO used, was not established.
- **HLG nclx values** (expected 9/18/9) were not seen in a file.
- **Thumbnails:** the ILX-LR1's thumbnails are coded larger than their `ispe` with no `clap`, so decoders that do not crop to `ispe` show black bars ([libheif #1406](https://github.com/strukturag/libheif/issues/1406)).

### Fujifilm

- **Settings:** "Selecting HEIF disables CLARITY and sets COLOR SPACE to sRGB." JPEG replaces HEIF for filter, panorama, multiple-exposure and HDR shots. "HEIF pictures are stored on the memory card as files with the extension '.HIF'" ([X-H2 manual, Image Quality Setting](https://fujifilm-dsc.com/en/manual/x-h2/menu_shooting/image_quality_setting/)).
- **Manuals** state no bit depth or chroma. A Capture One support thread names the X-H2S and X-H2 among bodies writing 10-bit HEIF; that is a forum, not Fujifilm.
- **Content** (2 samples, X-T5, firmware 1.04 and 2.03):
  - a 2 × 2 grid of 10-bit **4:2:2** tiles;
  - `colr` nclx **1/13/5 full** (sRGB, BT.601 matrix), while the **SPS says 5/13/1 limited**: primaries and matrix swapped, and the range different;
  - three JPEG thumbnail items;
  - `irot`.

  The same in both firmware versions. Which signalling the camera's data follows was not established.

### Nikon

- **When:** "Pictures taken with HLG selected for tone mode can be recorded in NEF (RAW) or HEIF", on the Z8, Z6III, Z5IIC, Z5II, Zf, Z70, Z50II and ZR ([SnapBridge help](https://nikonimglib.com/snbr/onlinehelp/en/cameras_that_support_tone_mode_selection_55.html)). In that mode "Color space … is fixed at 'BT.2100'", with extension `.HIF` ([Z8 manual, Tone mode](https://onlinemanual.nikonimglib.com/z8/en/psm_tone_mode_120.html)). No SDR HEIF is documented.
- **Viewing:** Nikon's own NX Studio needs a separate "Imaging Codec 01" to show these files, and Nikon recommends viewing them on HDR-capable equipment ([Z8 HLG technical guide](https://download.nikonimglib.com/archive5/VQKbv00zUk3505ZC1Cd97IsMIm50/Z8_TG_HLG_(En)01.pdf)).
- **Not established:** bit depth (10-bit per a Fstoppers article only), chroma and grid. No Nikon file was found to take apart.

### Panasonic

- **Current models** (S1II, S1RII, L10): HEIF is "Compression format: HEVC; Color sampling: 4:2:0; Bit value: 10 bit". The HDR option is "the Hybrid Log Gamma mode (BT2100)" ([S1II manual](https://eww.pavc.panasonic.co.jp/dscoi/DC-S1M2/html/DC-S1M2_DVQP3227_eng/0080.html)).
  - "HEIF images are saved with the .HIF extension … changing the extension to .HEIC may help", and "HEIF Format" is set to "HDR(HLG)" for HLG ([Panasonic: DC-L10](https://help.na.panasonic.com/?p=424842)). That implies an SDR choice too; the SDR colour space was not established.
- **The earlier S1, S1R and S1H** saved HLG photos as `.HSP`, "an HDR picture format using HLG format video technology" ([Panasonic: HLG Photo](https://help.na.panasonic.com/answers/how-to-take-pictures-using-hlg-photo-lumix-s-series/)). Its container is not documented anywhere found; that it is HEIF is a forum guess ([pixls.us](https://discuss.pixls.us/t/hsp-file-format/10751)).
- No Panasonic file was found to take apart.

### Others

OM System, Hasselblad, Leica, Ricoh and the rest: nothing found that documents a HEIF still format. For the OM-1 Mark II, 10-bit HLG appears only for video in what was found.

## What each decoder is documented to read

### Windows: WIC with HEIF Image Extensions, and Media Foundation with HEVC Video Extensions

- **Media Foundation's H.265 decoder** (the one ADR 0003 feeds), per Microsoft's page, last updated 2021: "Profiles/Levels: Main, Main Still Picture, and Main10 profiles. Chroma Formats: 4:2:0 chroma. Maximum Resolution: 4096 × 2304 pixels", with outputs NV12 and P010 ([H.265/HEVC Video Decoder](https://learn.microsoft.com/en-us/windows/win32/medfound/h-265---hevc-video-decoder)).
  - So no 4:2:2 tile can be decoded through it.
  - Fujifilm's 3936 × 2592 tiles exceed the documented size, if that size is still current; whether the Store extension has raised it was not checked.
  - OPPO's 10-bit 4:2:0 tiles would be within it (Main10, P010).
- **WIC's HEIF codec** page documents depth and gain pixel formats. It says gain maps come "only in HEIF files that were created by recent Apple iOS devices", and that WIC can encode AV1. It says nothing of 10-bit, 4:2:2, `clap`, `imir`, PQ or HLG ([HEIF extension codec](https://learn.microsoft.com/en-us/windows/win32/wic/heif-codec)).
- **Vendors:**
  - Zoner says its own codec covers "HEIF format variants that are not covered by the standard HEVC Video Extension … most 10-bit HIF files, 4:2:2 or 4:4:4 chroma subsampling, HDR, and others" ([Zoner help](https://help.zoner.com/article/552-how-do-i-work-with-heif-heic-and-hevc-files-in-zoner-studio)).
  - Adobe's Photoshop page says Canon HIF/HEIC is not supported through the Windows codecs, and Capture One says 8-bit only. Both are recorded with sources on `research/paid-apps-heic`.
- **Windows does read some of these files:**
  - With the HEVC extension, Explorer showed thumbnails of a Sony HIF ([libheif #1406](https://github.com/strukturag/libheif/issues/1406)). Those may come from its Main10 4:2:0 thumbnail item rather than the 4:2:2 image (inference).
  - Windows 11 Photos showed the Xiaomi file correctly ([libheif #1189](https://github.com/strukturag/libheif/issues/1189)).

### Android: ImageDecoder by API level

From Android's documentation and AOSP source. Branches compared where a version is named; nothing was run on a device.

| Android | What ImageDecoder reads in HEIF | Source |
| --- | --- | --- |
| 9 (API 28) and later | HEIF decode, "device optional"; 8-bit; grid, `irot`, `colr` (the media server's `ItemTable`) | [Supported media formats](https://developer.android.com/media/platform/supported-formats); `ItemTable.cpp` on `android11-release` |
| 13 (API 33) and later | 10-bit output (`RGBA_1010102`) in `HeifDecoderImpl`, present on `android13-release` and absent on `android12-release`. "10-bit decoding requires optional HEVC Main10 profile" | [`HeifDecoderImpl.cpp`](https://android.googlesource.com/platform/frameworks/av/+/refs/heads/main/media/libheif/HeifDecoderImpl.cpp); supported formats page |
| 15 (API 35) and later | `clap` parsed in the media server's `ItemTable` (absent on `android14-release`). **`imir` is not handled on any branch**, `main` included | [`ItemTable.cpp`](https://android.googlesource.com/platform/frameworks/av/+/refs/heads/main/media/module/extractors/mp4/ItemTable.cpp) |
| 16 (API 36) and later | Skia's CrabbyAvif reads HEIC (ADR 0003, issue 72). It uses `c2.android.hevc.decoder` for 8-bit and a hardware decoder for more, as "the default HEVC software decoder on Android only supports 8-bit images". Its Android output formats are P010 and YUV 4:2:0 only | [CrabbyAvif `android_mediacodec.rs`](https://github.com/webmproject/CrabbyAvif/blob/main/src/codecs/android_mediacodec.rs) |
| any | `c2.android.hevc.decoder` advertises `PROFILE_HEVC_MAIN` and `PROFILE_HEVC_MAIN_STILL` only, 8-bit 4:2:0, up to 4096 × 4096 | [`C2SoftHevcDec.cpp`](https://android.googlesource.com/platform/frameworks/av/+/refs/heads/main/media/codec2/components/hevc/C2SoftHevcDec.cpp) |

What this means for camera files and 10-bit phone files:
- **10-bit:** decodable only through a phone maker's Main10 hardware decoder, from Android 13.
- **4:2:2:** no Android route is documented. It would need a maker's hardware decoder that takes HEVC Range Extensions, and neither documented output path (P010, YUV 4:2:0) carries 4:2:2. That is inference: no 4:2:2 HEIF was decoded on Android here.
- **Samsung's gain map:** a separate item, so a primary-only decode is unaffected.

### Apple: ImageIO

- Apple's own support page says only that HEIF is built into iOS 11, macOS 10.13 and later ([Apple: Using HEIF or HEVC media](https://support.apple.com/en-us/116944)). Nothing documents 4:2:2 or 10-bit.
- **Measured here on macOS 27.3** (Apple silicon, [`tools/imageio.swift`](tools/imageio.swift)):
  - every camera sample decoded: Canon, Sony and Fujifilm, 4:2:2 10-bit, at 10 bits a component;
  - the colour spaces: Canon's as `kCGColorSpaceITUR_2100_PQ`, Sony's and Fujifilm's as sRGB, OPPO's as Display P3;
  - `Orientation` from `irot` (6 and 8 where the grid has 270 and 90);
  - Samsung's ISO gain maps, through `kCGImageAuxiliaryDataTypeISOGainMap`.
- **The one failure:** the Xiaomi file came back **all black**, where the reporter says macOS 13.4.1 showed it correctly.
- **Not measured:** iOS and iPadOS, which use the same framework (inference); whether ImageIO follows the `colr` box or the bitstream where they disagree (Sony, Fujifilm).

### libheif (inside Magick.NET, the yardstick)

- **Supported** per its README ([libheif](https://github.com/strukturag/libheif)): tiles and grids, "crop, mirror, rotate", alpha, depth maps, auxiliary images, HDR, up to 15 bits, and ICC conversion. HEVC goes through libde265 or ffmpeg, AVC through openh264, JPEG through libjpeg.
  - The issues show libheif decoding all of these camera files.
  - It gives the `colr` box precedence over the bitstream (#1770). Since 2026 it warns: "colr box and bitstream colour signalling disagree".
- **What it does not do:**
  - It does **not** tone-map PQ or HLG, so Canon files look "dull" unless the caller converts ([#219](https://github.com/strukturag/libheif/issues/219), [#1183](https://github.com/strukturag/libheif/issues/1183), [#1728](https://github.com/strukturag/libheif/issues/1728)).
  - **`tmap` gain-map items** are not yet read (pull request [#1503](https://github.com/strukturag/libheif/issues/1503), open); the gain map can be read as an auxiliary image.
  - With no `colr` box, it rendered the Xiaomi file green ([#1189](https://github.com/strukturag/libheif/issues/1189)). It appears to take the SPS's identity matrix (inference from the output colours, not from libheif's code). ADR 0003 says libheif takes BT.601 when the HEIC names none; for this file it seemingly did not. So the yardstick and Trovolve's reader could differ on such files.

## Summary

| Maker | What it writes (as far as sources and samples say) | Outside an iPhone-shaped reader |
| --- | --- | --- |
| Samsung (S24, S25 Ultra; older Galaxy) | Grid 512², HEVC Main or Main Still, 8-bit 4:2:0, `irot`; ICC "DCI-P3 D65 Gamut with sRGB Transfer" (Display P3 colours), sometimes with 2 stray bytes; ISO 21496-1 gain map (aux grid + `tmap`) on recent models; 200 MP files with ~576 items | **Nothing in the primary picture**, if the reader accepts this ICC (a v4 matrix/TRC profile under an unfamiliar name; size from its header) and ignores the gain map and `tmap` items |
| Google Pixel | Ultra HDR JPEG; no HEIC found | n/a |
| Android camera stack, HeifWriter | Grid 512², 8-bit 4:2:0; from Android 16, `HEIC_ULTRAHDR` with an 8-bit base and a gain map | Nothing in the primary, as for Samsung (from source, no file) |
| OPPO (Find X3 Pro) | Grid 512², **Main10 4:2:0 10-bit**, ICC Display P3 on tiles only, brand `heic` | **10-bit**; colour on tiles only |
| Xiaomi (one file, perhaps re-encoded) | Grid 512², 8-bit 4:2:0, **no `colr`**, SPS matrix 0 (identity) | Falls inside by shape, but colour is ambiguous; libheif and ImageIO 27.3 both render it wrong |
| Canon | Grid of large tiles, **10-bit 4:2:2 RExt**, nclx **9/16/9 full (BT.2100 PQ)** on tiles; HEVC thumbnails; `.HIF`, brand `heix`; HEIF only with HDR PQ | **10-bit, 4:2:2, PQ**; colour on tiles only; tiles beyond MF's documented size in some models |
| Sony | Grid, **10-bit 4:2:0 or 4:2:2**; nclx 1/13/5 (sRGB) or BT.2100 HLG; `colr` limited range against a full-range bitstream in the samples; HEVC and JPEG thumbnails | **10-bit, 4:2:2, HLG**; colour on tiles only; contradictory range |
| Fujifilm | Grid, **10-bit 4:2:2** (samples), sRGB forced: nclx 1/13/5 full against an SPS of 5/13/1 limited; JPEG thumbnails | **10-bit, 4:2:2**; colour on tiles only; contradictory matrix and range; tiles 3936 × 2592 |
| Nikon | HEIF only in HLG tone mode, BT.2100; bit depth and chroma not established | **HLG** (BT.2100), and very likely 10-bit |
| Panasonic | HEVC **10-bit 4:2:0**, HLG (BT.2100) or SDR; older bodies `.HSP` (container undocumented) | **10-bit, HLG**; `.HSP` not HEIF as far as known |

No maker found writes `clap` or `imir` on the primary item, alpha, depth or AVC in HEIF, though Sony and Fujifilm put JPEG thumbnails inside. A reader must therefore check `hvcC` (bit depth, chroma) and look for `colr` on the tiles before it treats a file as iPhone-shaped.

## Redistributable samples

| File | Maker | Features | Licence | Link |
| --- | --- | --- | --- | --- |
| `heifimage_10bit.heic` (2.9 MB, SHA-256 `daadf4b8…5a53`) | OPPO Find X3 Pro | Grid 512², Main10 4:2:0, ICC Display P3 | **Apache-2.0**: AOSP CTS, whose graphics test package declares `Android-Apache-2.0` ([`Android.bp`](https://android.googlesource.com/platform/cts/+/refs/heads/main/tests/tests/graphics/Android.bp)) | [CTS raw resources](https://android.googlesource.com/platform/cts/+/refs/heads/main/tests/tests/graphics/res/raw/) |
| `heifwriter_input.heic` (16 KB, `62dfb441…17ac`) | Android HeifWriter | 4 grids, 8-bit, no `colr` | Apache-2.0, as above | as above |
| `samsung_hdr.heic` in `samsung_hdr.zip` (6.5 MB, `ee1cf4eb…cf08`) | Samsung Galaxy S25 Ultra | Grid 512², ICC "DCI-P3 D65…", ISO gain map + `tmap`, `irot` 270 | The owner: "you have full rights to use it in any way you wish. I don't claim any copyright on it, it can be considered open domain." An informal dedication, not a formal licence such as CC0 | [libvips #5132](https://github.com/libvips/libvips/issues/5132) |
| MPEG HEIF conformance files `C001`–`C0xx.heic` | Synthetic (Nokia and others) | Grids, `clap`, `irot`, `imir`, alpha, thumbnails and more, one feature each | **BSD-3-Clause-Clear** (the repository's licence; files in Git LFS) | [MPEGGroup/FileFormatConformance](https://github.com/MPEGGroup/FileFormatConformance) `data/file_features/published/heif` |

Found but **not** redistributable:
- **Sony α6700** ([libheif #1357](https://github.com/strukturag/libheif/issues/1357)): the owner grants "the libheif developers full non-commercial use … for testing" only.
- **Nokia's own HEIF examples and conformance files:** Nokia's licence, "non-commercial purposes of evaluation, testing and academic research" ([nokiatech/heif](https://github.com/nokiatech/heif)).
- **All other files in the table above** (Samsung S24, Xiaomi, Canon 1D X III and R10, Fujifilm X-T5 ×2, Sony ILX-LR1): attached to issues with no licence stated, so all rights are reserved by default.
- **Canon R5 and Sony α1 files:** 8 HIF files sent to the Exiv2 project, "I plan to share them with the community", no licence ([pixls.us thread](https://discuss.pixls.us/t/heic-and-avif-test-files/23491)).
- **raw.pixls.us** (CC0) treats HEIC as out of scope and removes it (same thread).
- **[kennylevinsen/hlg-test-images](https://github.com/kennylevinsen/hlg-test-images)**: generated HLG, PQ and gain-map HEIF, but no licence file.
- No maker's own sample page offering HEIF under a licence was found.

No real Canon, Sony, Fujifilm, Nikon or Panasonic HEIF under an open licence was found. For a scoring set those would have to come from a contributor willing to license their own photos, or be made on such cameras by Trovolve.

## Not established

- Whether WIC (HEIF Image Extensions with HEVC Video Extensions) decodes 10-bit or 4:2:2 HEIF on a current Windows 11 at all. Only vendors' statements say it does not; nothing was run on Windows here.
- Whether the Store's HEVC decoder still has the 4096 × 2304 limit documented in 2021.
- Whether any Android phone's hardware decoder takes 4:2:2 HEVC, and what ImageDecoder does with a camera HIF on a real phone.
- Whether ImageIO follows the `colr` box or the bitstream when they disagree (Sony, Fujifilm), and which of the two the cameras meant.
- Nikon's bit depth, chroma and grid; Sony's nclx values in HLG mode; Panasonic's SDR colour and the `.HSP` container; whether Canon writes HEIF without HDR PQ.
- 10-bit or HDR HEIC, depth maps or alpha from Samsung, Huawei, Honor, Vivo, OnePlus or Motorola; whether Pixel ever writes HEIC.
- How common each of these is in a real library: no usage figures were found.

## Tools

- [`tools/heifinfo.py`](tools/heifinfo.py) prints a HEIF file's brands, primary item, grid, each item's properties and references, and Exif make and model. With [`tools/sps.py`](tools/sps.py), each `hvcC`'s SPS colour signalling.
- [`tools/icc.py`](tools/icc.py) prints a `prof` box's ICC header, tags, colorants and curve.
- [`tools/imageio.swift`](tools/imageio.swift) decodes through ImageIO and reports size, depth, colour space, the mean colour of the whole picture drawn at 64 × 64 in sRGB, and gain maps.

All read files only and write nothing. For example: `python3 -I tools/heifinfo.py file.heic`, or `swift tools/imageio.swift file.heic`.
