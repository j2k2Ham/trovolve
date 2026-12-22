---
status: accepted
---

# How each platform decodes, held to Magick.NET

Each platform decodes pictures with what its system offers, chosen so that a picture reads as Magick.NET reads it. Magick.NET stays in the tests only, as the yardstick every decoder is held to. Windows' own HEIC rendering (WIC) differed from every other decoder in two ways that no correction after decoding could close:
- its colour transform is Windows' older colour engine;
- its HEIF decoding rounds down and smooths chroma.

So on Windows, Trovolve takes over those two steps itself and leaves the HEVC decoding to Microsoft. Jamie decided this on 2026-12-02 (issues 63, 64, 67, 69 and 66), and the same day how an nclx HEIC is rendered where a decoder ignores its colour box (issues 70 and 71).

Android's own HEIC decoding then turned out to change from one release to the next (issues 72, 73, 74 and 76):
- Android 11 to 13 read an iPhone HEIC's full range as limited range;
- Android 16 fails on iOS 18's HDR gain map;
- Android 17 labels Display P3 as sRGB when sRGB is asked for.

On 2026-12-03 Jamie decided that Android reads HEIC the way Windows does, through Trovolve's own reader and conversion, with the system decoding only the HEVC (issue 75).

On a real Apple-silicon Mac (an M2, macOS 27.3) ImageIO turned out to read HEIC through hardware too, shifted from Magick.NET as JPEG is, with no switch, public or private, to turn it off; and one stand-in verdict differed, on a pair at the similar limit (issue 68). On 2026-12-21 Jamie decided that the hardware reading of both stands, that the verdict bar has a margin at the limits, that a real Mac is checked by hand, and that every platform notices when an update changes how its decoder reads (issue 79). The same day a real iPhone was scored by hand: it reads both formats shifted too, from the other side, and gives Magick.NET's verdict on every stand-in pair (issue 78). Also the same day: the hardware shift cancels between two JPEGs but not between a JPEG and a lossless copy, which can split a duplicate into a similar shot at the 0.2 limit, and Jamie decided that a decoder may err that way, never the other (issue 89).

Cameras other than an iPhone write HEIF the reader did not take: single images, 10-bit, 4:2:2 and 4:4:4 samples, colour boxes on the tiles only, and PQ or HLG HDR (issue 81). Scored on Windows, the Android emulator and the Mac with camera-shaped files made from the stand-in photos and public samples (issue 84), Media Foundation decoded them all behind the reader, with Magick.NET's verdict on every pair, while both fallbacks parted from Magick.NET on single images, and no emulator decoder took anything beyond 8-bit 4:2:0. On 2026-12-21 Jamie decided which of them Trovolve reads, and what becomes of the rest (issue 85).

WIC's transform, Windows' fallback for a colour profile built on tables, reads such a picture 0.77 to 1.41 from Magick.NET on made copies (issue 82), and 0.44 to 0.82 at the median on the 43 JPEGs in Jamie's library that carry Apple's Wide Color Sharing Profile (issue 87). It also calls a made copy a duplicate of its original where every other decoder calls it a similar shot, the error issue 89 forbids. On 2026-12-21 Jamie decided that Trovolve converts those profiles itself, as it does matrix ones (issue 88).

No Android, 11 to 17, decodes TIFF: ImageDecoder refuses all 12 TIFF copies of issue 82, 8-bit and 16-bit alike, while the scan takes TIFF in on every platform. Jamie's library holds none in 48,862 pictures (issue 87). On 2026-12-21 Jamie decided that a TIFF Android refuses is a waiting picture, with no reader of Trovolve's own (issue 90).

## The decision

- **Windows, HEIC:** Trovolve reads the HEIF file itself (the primary item, a grid of tiles or a single image, its crop, rotation and mirror). It feeds each tile or image to Media Foundation's HEVC decoder from Microsoft's HEVC Video Extensions (ADR 0001), and makes the YCbCr into RGB itself, from 8 or 10 bits and from 4:2:0, 4:2:2 or 4:4:4 samples (issue 85).
  - The conversion follows the matrix and range the file's colour box names, on the primary or else on its tiles, where cameras put it. A file with no colour box takes them from the HEVC stream, and BT.601 when neither names a matrix, as libheif does. Where the box and the stream disagree, as some cameras' files do, the box wins.
  - An nclx HEIC is rendered by its colour primaries, as ImageIO renders it (issue 70). Primaries 12 (P3) are Display P3 with the sRGB curve, converted to sRGB, whatever the transfer. Primaries 1 or 2 (BT.709 or unspecified) are shown as their values. So are any other primaries, unmeasured.
  - A HEIC the reader cannot read falls back to WIC, its colour converted by Trovolve, and its record names WIC. Examples are a primary that is an `iden` or overlay item, and transparency. Crops are checked against Magick.NET when the reader is built.
- **Windows, other pictures:** WIC decodes JPEG, PNG and the rest. Trovolve converts the colour profile to sRGB itself, never through WIC's transform (issue 88):
  - a matrix profile, and a profile built on tables (v2 `mft1` and `mft2`, v4 `mAB`), for RGB and grey pictures, in shared code beside the matrix conversion;
  - always relative colorimetric, clipped, whatever intent the profile's header names, as Magick.NET reads it. Apple's Wide Color Sharing Profile uses one table for every intent; WIC follows its header's perceptual intent, with ICC v4's black-point scaling, and that alone puts it about 0.8 from Magick.NET.
  - What the conversion cannot read (a CMYK picture, Lab-encoded input, a device-link or named-colour profile, a damaged table) falls back to WIC's transform, under a record of its own that names the transform. Such a picture is paired only by checksum and metadata (ADR 0002), so WIC's false duplicates never reach Delete all duplicates. None was found in Jamie's library.
  - The Mac, the iPhone and Android read table-based profiles within the bar through their own colour handling (ImageIO 0.25–0.36 from Magick.NET, Android 0.10–0.21; issue 82), and are unchanged.
- **Mac and iPhone:** ImageIO, with the system's own colour conversion, through public API only. On a real Apple-silicon Mac every HEIC and JPEG goes through hardware, about 0.24 from Magick.NET on an M2, both shifted alike (issue 68). A real iPhone (an iPhone 18 Pro Max, iOS 27.2.1) does the same, about 0.24 from Magick.NET, but darker in every channel where the M2 is lighter in green, so the two read the same picture about 0.25 apart (issue 78). GitHub's Apple-silicon VM shifts JPEG only, about 0.29, and reads HEIC in software. That is accepted as it is: the switch that turns hardware off for JPEG is private API, and nothing turns it off for HEIC. Each record names the chip family ("ImageIO, Apple silicon"). ImageIO also chooses its own picture where a file's primary is an `iden` item or a thumbnail, and ignores an `iden` item's rotation and crop, where libheif and WIC follow them. That was seen in conformance files only, and is accepted (issue 84).
- **Android, HEIC** (issue 75), on every Android Trovolve supports (11 and later): Trovolve's HEIF reader feeds each tile to MediaCodec, and Trovolve makes the YCbCr into RGB and converts the colour, with the same shared code as Windows.
  - It asks for Android's own software HEVC decoder, so the pixels are the same on every phone. It finds it by its properties (software only, not an alias), not by name: Android 11 has `OMX.google.hevc.decoder` in place of `c2.android.hevc.decoder`, and the first HEVC decoder listed on Android 17's emulator fails on everything (issue 84). A maker's hardware decoder is used only where a phone has no software one.
  - For 8-bit 4:2:0 files it takes what the Windows reader takes: single images, colour boxes on the tiles, the stream's range where there is no box, crops (issue 85).
  - No decoder on the emulator takes 10-bit, 4:2:2 or 4:4:4. Such a file goes to ImageDecoder, and waits if that fails. Whether a maker's hardware decoder is tried for them is decided once a real phone is measured (issue 83).
  - The reader decodes the primary picture only, so a gain map never comes into it.
  - On the emulator this reads as Magick.NET does on Android 11 to 16 (0.027, Magick.NET's verdict on 59 of 59 pairs; issue 73).
- **Android, other pictures, and a HEIC the reader cannot read:** ImageDecoder, asked for no colour space, then Android's own conversion to sRGB (issue 74).
  - On Android 15 to 17 this reads every iPhone HEIC as Magick.NET does (0.047, 59 of 59). Asking for sRGB, as Trovolve did, fails on the gain map on Android 16 and leaves Display P3 unconverted on Android 17.
  - For a HEIC, Trovolve converts an nclx file whose box the decoder ignores. That happens only when the decoder reports the source as sRGB (`ImageInfo.getColorSpace()`) and the box names P3 primaries. It treats the values as Display P3 and converts them to sRGB in shared code. Every Android measured, 11 to 17, reports sRGB for such a file (issues 70, 72 and 76).
  - Where a maker's decoder reports Display P3, its own conversion stands, so nothing is converted twice.
  - A HEIC read this way has a record that names ImageDecoder, as WIC's fallback does on Windows.
- **Android, failures:**
  - When Android's decoder fails, Trovolve tries once more a few seconds later, and only a second failure counts as unreadable. Android 17 failed 29 to 42 of 68 good HEIC straight after boot, then none.
  - A HEIC no route can read waits, as on a PC without the HEVC extension (ADR 0001). It is paired by checksum and the iPhone's metadata, and the rest have a placeholder. Clean up says how many, with nothing to install.
- **A HEIF no route reads, on every platform** (issue 85): it is a waiting picture, as a HEIC is on a PC without the HEVC extension (ADR 0001). It is paired by checksum and metadata and is in Delete all duplicates, has a placeholder for its preview, and is never in a group of similar shots. Clean up says how many wait and why: "12 photos from a camera can't be read on this phone." or "3 HDR photos can't be read yet.", each followed by "Exact copies of them are still found.", with no Store link off Windows.
- **A TIFF on Android** (issue 90): Android still offers it to ImageDecoder first, as a maker's Android or a later release may read it. When ImageDecoder refuses it, it is a waiting picture, for good, as a HEIF no route reads is: paired by checksum and metadata, in Delete all duplicates, with a placeholder, never among similar shots. It counts as waiting, not unreadable, in the scan's figures, with one line in the log for the scan rather than a warning for each file; unreadable stays for damaged files. Clean up says so in a line of its own, after the other kinds that wait: "2 TIFF pictures can't be read on this phone. Exact copies of them are still found.", with no "yet" and no button. The iPhone, the Mac and Windows read TIFF as before.
- **HDR photos** (issue 85): a photo is HDR when its transfer is PQ (16) or HLG (18), read from the colour box, or from the stream when there is none. Neither a gain map nor 10 bits alone makes a photo HDR.
  - On Windows and Android, Trovolve tone-maps them to standard range itself, in shared code. The yardstick is Magick.NET's pixels through the same mapping, as libheif tone-maps nothing.
  - ImageIO keeps Apple's own mapping.
  - The curve is BT.2446-1 Method A (issue 92). It works on the picture's display light, in BT.2020, from a 1,000-nit HDR picture to standard range, with BT.2408's reference white of 203 nits as standard white. The result goes to sRGB through the matrix and is clipped, as every other picture is converted.
  - PQ is read through its EOTF. HLG is read as display light, as Apple reads it: the inverse OETF, then BT.2100's OOTF for a 1,000-nit display (system gamma 1.2).
  - The yardstick is Magick.NET-Q8's pixels through the same mapping: an 8-bit reading scored as a 10-bit one did.
  - On the stand-in photos made HDR (57 iPhone captures rebuilt from their gain maps, written as PQ and as HLG), BT.2446 A is nearest Apple's own rendering of the same file (0.99 apart). It keeps an HDR copy one of the similar shots of its iPhone standard picture in 56 of 57 cases (1 a duplicate, none unmatched), changes 2 of 8,037 other verdicts, none of them into a duplicate, and keeps a PQ copy and an HLG copy of one capture duplicates (0.09 to 0.13).
  - Until it is built, HDR photos wait on Windows and Android. On Android an HDR photo is 10-bit, so it waits there until a real phone decides 10-bit decoding (issue 83).
- **Gain maps are ignored for every maker:** the primary picture is read and matched as the standard-range photo, whoever wrote the gain map.
- **Android reduces as the computers do:** every picture is decoded whole and reduced by Trovolve's own `Pixels`, no longer inside the decoder.
- **The colour box is read in one place:** the HEIF reader of Trovolve's own is in Domain, as pure rules over bytes. Windows and Android read HEIC through it, and Android's ImageDecoder route and the tests read the colour box through it. The YCbCr and colour conversions are shared code too, made fast with SIMD, and a phone's first scan takes at most 1.5 times what it took before.
- **The yardstick:** for an nclx HEIC naming P3 primaries, the tests read the box through Trovolve's HEIF reader and give Magick.NET the Display P3 profile the stand-in originals carry (the one ImageIO gives such a file) before its transform, as libheif hands back no profile. The yardstick so stays independent of Trovolve's own conversion. Every decoder must meet three bars on the stand-in set, its 204 nclx twins among them:
  - Magick.NET's verdict on every pair, but for a pair whose Magick.NET measure lies within 2% of a limit (±0.01 at 0.5, ±0.004 at 0.2, ±0.04 at 2.0), whose verdict may differ: each such pair is reported, and at most 1 pair in 1,000 may differ so. The margin is the same for every decoder. Beyond it, on a pair one of whose files is read by a hardware decoder and the other in software (Apple silicon's JPEG against a PNG, BMP, TIFF, GIF or WebP, issue 89), a decoder may call similar what Magick.NET calls a duplicate, at any distance, but never the reverse; each such pair is reported, and the same-capture bar below still holds for it;
  - every same-capture pair within 0.40;
  - sharpness within 10% of Magick.NET.

  How far a decoder reads the same file from Magick.NET is reported, not held to a bar, as pictures from two decoders are never compared by their pixels (ADR 0002).
- **The lasting check:** the tests download the public stand-in set from its pre-release by checksum and compare each decoder with Magick.NET's stored results. They run on:
  - Linux (Magick.NET);
  - GitHub's Windows 11 Arm64 machine (Media Foundation and WIC), where a missing HEVC extension fails the check;
  - macOS (ImageIO);
  - the iPhone simulator;
  - the Android emulator, at API 30 (Android 11, the oldest Trovolve supports), 34 (the last on the media server's HEIF decoder), 36 (where Skia's CrabbyAvif took HEIC over) and 37 (the newest). Each waits until a known HEIC decodes before measuring, and one test decodes a 48-megapixel picture.

  The check also holds the 58 copies of issue 82 in other colour profiles and formats, the table-based ones among them, and the copies carrying Apple's Wide Color Sharing Profile once they are made (issue 93). It also holds the camera-shaped HEIF files and the public samples of issue 84, and the HDR copies of issue 92. Windows reads every one through the reader, the HDR ones through the tone mapping, with Magick.NET's verdicts through the same mapping. The Mac decodes them all. Android reads the 8-bit ones through the reader, and finds the 10-bit, 4:2:2 and 4:4:4 ones waiting, not failing. On every emulator image Android also finds each of the 12 TIFF copies refused and waiting; should an image start reading them, the check fails, so that the new route is scored against the bar before it is trusted (issue 90). The CTS and MPEG samples go on the pre-release beside their licences; Samsung's is fetched from its source by checksum, and skipped with a note if it is gone. No measures version changes for any of this: the wider reader comes with the decoder change itself, whose records are all new.

  GitHub's macOS VM reads HEIC in software, so it cannot see a real Mac's hardware reading. The stand-in score is therefore run by hand on a real Apple-silicon Mac before each release and after each new major macOS, its result kept on a research branch; a real iPhone the same way, before each release and after each new major iOS. The first iPhone score (issue 78) passed: no verdict differed from Magick.NET's, same-capture pairs were within 0.27 and sharpness within 1.3%.
- **Noticing a decoder that changed:** an update to the system (macOS, iOS, Windows' Media Foundation, Android) can change how a decoder reads, while the record's decoder name stays the same, and old records and new readings could then sit up to 0.24 apart. So each platform keeps a small public picture, a HEIC and a JPEG cropped from a stand-in photo, decodes it at start-up and stores its measures with the records. When this check picture's reading moves by more than 0.05 from the one stored, the records count as made by another decoder (ADR 0002) and the next scan reads them again, with its toast beforehand. Nothing stops decoding meanwhile. On the M2 flat colours read alike on every path, so a real photo is needed there; on the iPhone flat greys read a level darker through its hardware (issue 78). Which picture shows a change on each platform, whether a small crop does, and whether 0.05 is the right line, are measured when it is built.

## Considered options

- **Correcting WIC's HEIC after decoding** (ADR 0002 as first written): its bias could be added back. But WIC hands back only 8-bit RGB, after rounding down and smoothing chroma, and no correction of that output brings a HEIC within 0.21 of the other decoders.
- **WIC's own colour transform:** it pulls strongly saturated colours inward, inside sRGB too. Stripped copies of colourful Display P3 photos then read as similar shots through WIC, but as duplicates everywhere else.
- **For a profile built on tables, WIC's transform, with the bar widened for it** (issue 88): it calls a perceptual copy a duplicate of its original (0.28–0.40) where every other decoder calls it a similar shot (0.58–1.07), the error that could delete a photo in bulk.
- **For a profile built on tables, reading the picture as sRGB:** no decoder does, and it would be far off for wide-colour pictures.
- **For a profile built on tables, the intent the header names:** that is what WIC does, about 0.8 from Magick.NET on Apple's profile; relative colorimetric is the matrix conversion's intent and the yardstick's.
- **ImageIO's software JPEG decoder on Apple silicon:** it reads as the other decoders do, at about 1.6 times the time. But `kCGImageSourceUseHardwareAcceleration` is in no public header, and App Review may refuse private API.
- **ImageIO's software JPEG decoder on a real Mac to meet a strict verdict bar** (issue 79): it removes the one differing verdict, but it is private API and leaves HEIC shifted.
- **For a JPEG read in hardware against a lossless copy, a wider margin both ways, or a higher limit for two files with no capture time** (issue 89): either would also let a decoder call two different shots duplicates. Burst frames with no capture time lie as close as 0.19 (issue 49), and a duplicate shown as a similar shot is never deleted in bulk, while the reverse could be.
- **A strict verdict bar, or this one pair named as an exception:** a pair at 1.99 against a limit of 2.0 can flip either way with the next system or chip, so a strict bar or a named exception breaks at the next such pair.
- **This Mac as a self-hosted runner for the lasting check:** while the repository is public, a pull request from a fork could run its code on it.
- **The system's major version in the record's decoder name:** every yearly update would read the whole library again (about an hour for 48,000 files), whether or not the reading changed.
- **Single images, 10-bit and 4:2:2 through the fallbacks** (ADR 0003 as first written): WIC reads 8-bit single images 0.9 to 2.4 from Magick.NET, and Android 11's ImageDecoder misreads their range, turning duplicates into similar shots, while through the reader they read 0.03 away (issue 84).
- **For HDR, Magick.NET's pixels as they are:** libheif tone-maps nothing, so a PQ copy reads as code values, not matched to its standard-range original, and ImageIO and WIC, which tone-map, would fail a bar that is wrong there.
- **For HDR, ImageIO's rendering as the yardstick:** it runs only on Apple's machines, so the Linux and Windows checks could not use it.
- **Clipping HDR at reference white** (issue 92): it is the only curve that brings HDR made from a standard picture back to a duplicate of it (0.19 apart). But it leaves 9 of 57 iPhone HDR copies unmatched with their standard pictures, and it reads 1.72 from Apple's rendering.
- **A roll-off above white (BT.2390's EETF, a knee) or Reinhard** (issue 92): each reads about 3 from Apple's rendering and changes 7 other verdicts. None comes nearer the iPhone's standard pictures than BT.2446 A.
- **HLG read as camera light** (issue 92): an HLG file made for a display then disagrees with its PQ twin (1.76 apart through clipping, against 0.12), and reads 1.78 from Apple's rendering, against 1.00 read as display light. Only an HLG written as camera light comes back to its source this way.
- **On Android, a maker's hardware decoder for 10-bit, 4:2:2 and 4:4:4 now:** no emulator has one to measure; a real phone decides it (issue 83).
- **A reader of Trovolve's own on the Mac and iPhone too:** ImageIO differs only on conformance files, and a second route there would be one more to keep.
- **Holding every decoder to corrected WIC:** WIC was the one decoder the others all disagreed with.
- **A TIFF reader of Trovolve's own on Android** (baseline strips and tiles; uncompressed, LZW, Deflate or PackBits; 8 and 16 bits): weeks of work for a format Jamie's library does not hold (issue 87). Left for a later effort.
- **Leaving TIFF out of a phone's scan:** its exact copies would no longer be found, and it would leave Clean up with nothing said.
- **For an nclx HEIC on Android, converting natively** (marking the bitmap Display P3 and copying it into sRGB through `ColorSpace.connect`): a second conversion beside Windows', tested only on the emulator.
- **For the yardstick, Trovolve's own conversion:** simpler, but the tests would then check Trovolve against itself.
- **Android, ImageDecoder asked for no colour space from Android 14, with Trovolve's reader only on 11 to 13:** two routes to keep, and the newer one still at the mercy of each release.
- **Android, raising the oldest supported version to 14:** leaves out about a third of active Android devices (Google's figures, October 2026).
- **Android, accepting fewer duplicates on 11 to 13:** there Magick.NET's verdict held on only 25 of 59 iPhone HEIC/JPEG pairs, and no correction after decoding can recover the range.

## Consequences

- Through Media Foundation the ground truth finds 360 of 361 duplicates, as Magick.NET does; corrected WIC found 356. iPhone HEIC/JPEG pairs are at most 0.24 apart, with the same false matches. ADR 0002's figures from corrected WIC are superseded; its measures and limits stand.
- An nclx HEIC that Trovolve's reader cannot read falls back to WIC, which converts nclx its own way, 7 to 14 levels lighter (issue 43). That is accepted for these few files, under their WIC record: iOS 17's nclx edits are full renders the reader takes.
- There is no start-up check of a WIC bias. A PC no longer stops decoding HEIC when Windows updates its codecs.
- Trovolve carries a HEIF reader (about 200 lines) and a YCbCr conversion of its own, on Windows and Android. The prototype's conversion on Android, in unoptimised Java, took 0.4 to 2.5 s a picture on the emulator; the shared C# must be made fast.
- A camera's 10-bit, 4:2:2 or 4:4:4 HEIF waits on Android, and an HDR photo on Windows and Android until the tone mapping is built; exact copies of them are still found. Cameras' `.hif` files are taken in by the scan, beside `.heic` and `.heif`.
- A TIFF on an Android phone is never read there, only matched as an exact copy. Once backed up to a computer it is read there as any picture.
- No tone mapping makes an HDR photo a duplicate of the standard picture an iPhone keeps with it: Apple's standard picture is its HDR picture tone-mapped locally, and even Apple's own rendering reads them 1.11 apart. Such a pair is shown as similar shots at best and is never in Delete all duplicates. Whether to pair them by their details is a question of its own (issue 95).
- HDR made from a standard picture at reference white (as some converters make it) comes back 1.93 from its source through BT.2446 A, so it is shown as a similar shot, not a duplicate.
- An HDR photo's sharpness reads about 0.63 of its standard copy's through BT.2446 A, so the two can get different blurry verdicts.
- On Android a 48-megapixel picture is about 195 MB of pixels while it is decoded whole. Whether Nokia's HEIF patents reach a reader of one's own is a question for the lawyer, beside ADR 0001's.
- Trovolve carries an ICC table conversion of its own beside its matrix one. Downsized shared copies in Apple's profile that Magick.NET itself puts beyond 0.5 from their originals (3 of the 9 found) stay similar shots, as they are with Magick.NET.
- Not yet measured:
  - Trovolve's table conversion itself, against Magick.NET on the table-based copies and on Apple's profile, until it is built;
  - colour profiles beyond those of issue 82 and Apple's Wide Color Sharing Profile;
  - a real camera's own HEIF files (those of issue 84 were made from iPhone photos in cameras' shapes), and any of them on a real Android phone;
  - the HDR tone mapping on a real camera's HDR files and an editor's HDR export, and in C#, with its speed;
  - any of this on a real Android phone: whether each has Android's software HEVC decoder, how fast and how much memory, and how a maker's ImageDecoder reports colour;
  - ImageDecoder asked for no colour space on JPEG on Android 11 to 14;
  - an nclx HEIC with primaries other than 1, 2 and 12, or transfers other than 1 and 13;
  - ImageIO on Apple chips other than the M2 and the iPhone 18 Pro Max's, on macOS other than 27.3, on iOS other than 27.2.1, and on an iPad.
