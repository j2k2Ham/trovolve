# The decoder stand-in set

About 60 photos taken on purpose to measure the Mac, iPhone and Android decoders against corrected WIC and Magick.NET (wayfinder map #41, ticket #60; how they are measured: #57; scored: #61). The ground-truth set from Jamie's library stays on Jamie's PC; this set is of nothing private and may be public.

- **Taken:** 2026-12-01, on an iPhone 18 Pro Max, iOS 27.2.1, with location off.
- **Where:** the photos are not in git. They are one zip on the pre-release [`decoder-stand-in-set`](https://github.com/j2k2Ham/trovolve/releases/tag/decoder-stand-in-set): `decoder-stand-in-set.zip`, 155 files and `SHA256SUMS`, 567 MB.

```sh
gh release download decoder-stand-in-set --repo j2k2Ham/trovolve --pattern decoder-stand-in-set.zip
unzip decoder-stand-in-set.zip -d stand-in
python -I research/decoder-stand-in-set/check_set.py stand-in
```

## What is in it

| Folder | What | Files |
|---|---|---|
| `originals/` | Copied from the iPhone over a cable, as the iPhone holds them | 59 HEIC, 9 edited HEIC (`IMG_E…`) with their 9 `.AAE`, 15 JPEG, 3 MOV, 1 PNG |
| `iphone-jpeg/` | A JPEG the iPhone made from each HEIC capture, edited ones as edited, named by the capture (`IMG_3043.JPEG` is `IMG_3043.HEIC`'s) | 59 JPEG |

`iphone-jpeg/` was made on the iPhone by a Shortcut: **Select Photos**, **Convert Image** to JPEG with **Preserve Metadata**, at the Shortcut's own quality, then **Save to Photo Album**. **Transfer to Mac or PC: Automatic** would have been the natural way, but the iPhone sent this Windows 11 PC the originals under Automatic too. Each JPEG carries its HEIC's capture time to the millisecond and Display P3; the edited ones are the edited picture (3045, 3046, 3050 and 3051 were turned upright in the edit, so they are 4284 × 5712).

### The roles

| Role | Files |
|---|---|
| Single shots, not edited | 3043, 3044, 3049, 3052, 3056 |
| Edited (original HEIC, `IMG_E…` HEIC and `.AAE`) | 3045, 3046, 3047, 3050, 3051, 3053, 3054, 3055, 3057 |
| Panoramas (EXIF CustomRendered 6) | 3058, 3059 |
| Two shots a moment apart (similar, not duplicates) | 3060/3061, 3062/3063, 3064/3065, 3066/3067, 3068/3069, 3070/3071, 3072/3073, 3074/3075 |
| A video | 3076 (MOV, 1.7 s, 4K) |
| A burst, 14 JPEG frames with one burst id | 3077–3090 |
| Live Photos (HEIC and MOV) | 3091, 3093 |
| Sharp shots on their own | 3094, 3095, 3109, 3112, 3113, 3136 |
| Blurred, then sharp, of the same scene | 3137→3138, 3139→3140, 3141→3142, 3143→3144, 3145→3146 and 3147 |
| Blurred, with the sharp shot paired by eye (not confirmed by the photographer) | 3127→3130, 3126→3132, 3125→3134, 3124→3111 |
| A screenshot (the Calculator) | 3148 (PNG) |
| A JPEG with no capture date | 3025 |

Every HEIC capture paired with its file in `iphone-jpeg/` is a duplicate pair: one capture saved twice (ADR 0002).

## Checked before publishing

- **No location in any file:** no EXIF GPS directory, no XMP or IPTC place, no QuickTime ISO 6709 position or location key (`check_set.py`, reading every byte). The same check found a location in 57 of 60 HEIC and 12 of 15 MOV files from a library taken with location on.
- **Nothing that names a person:** no owner, artist, serial number or comment but the screenshot's own "Screenshot". The files say the make, model, iOS version, lens and capture time; XMP in 3072 and 3073 holds only the capture time and the focus area.
- **Every JPEG matches its HEIC:** the same capture time to the millisecond, every one; read with `metadata/` (MetadataExtractor 2.9.3, one line per tag).

## Files here

- `SHA256SUMS`: each file of the set by its path in the zip.
- `check_set.py`: checks an unpacked set against `SHA256SUMS` and for any location.
- `metadata/`: prints every metadata tag of every file in a folder (`dotnet run -c Release -- <folder>`).

When the decoders are built the set moves into `Trovolve.Tests` as the lasting decoder check (#57).
