# Issue #92: how Trovolve tone-maps PQ and HLG photos to standard range (prototype, throwaway)

[Which HEIF files beyond an iPhone's does Trovolve read, and what happens to the rest?](https://github.com/j2k2Ham/trovolve/issues/85) decided that Trovolve tone-maps HDR photos (a PQ or HLG transfer) to standard range itself, on Windows and Android, and that the tests' yardstick is Magick.NET's pixels through the same mapping. This prototype asks which curve, by scoring candidates the way Trovolve matches pictures.

**Decided** (Jamie, 2026-12-21, [on the issue](https://github.com/j2k2Ham/trovolve/issues/92)): BT.2446-1 Method A on display light, HLG read through BT.2100's OOTF as Apple does, Magick.NET-Q8 through the same mapping as the yardstick. Pairing an HDR photo with its standard copy by its details is a question of its own: [Should Trovolve pair an HDR photo with the standard-range copy of the same capture by its details?](https://github.com/j2k2Ham/trovolve/issues/95)

**The page:** [tm-page.html](tm-page.html), one file to open in a browser: each curve drawn, what each brightness becomes, walkthroughs, and the scores below.

## What was made

- **HDR copies with real highlights** (`make92.py`, `hdr92.zip` on the pre-release, checksums in `HDR92-SHA256SUMS`): each of the 57 stand-in HEIC captures with an Apple gain map, rebuilt as the HDR picture Apple shows (the SDR picture times its gain map at the photo's headroom, by Apple's published rule from maker-note tags 33 and 48), then written as 10-bit 4:2:0 BT.2020 HEIF twice:
  - PQ (nclx 9/16/9), the SDR picture's white at 203 nits (BT.2408's reference white);
  - HLG (nclx 9/18/9), for a 1,000-nit display through BT.2100's OOTF, white at 203 nits.

  Each keeps the original's Exif, so its capture time. Headroom 2.2–5.2 (median 3.9), brightest light 329–1,052 nits (median 526), 1.3%–23% of pixels above reference white (median 8.7%).
- **A control:** the four camera-shaped PQ and HLG files of [#84](https://github.com/j2k2Ham/trovolve/issues/84), made from the SDR picture alone (no gain map), PQ white at 203 nits, HLG as camera light with white at signal 0.75.
- **The curves** (`curves92.py`, the same in the page), each on display light in nits, BT.2020, anchored at 203 nits; then BT.2020 to sRGB, clipped:
  - **clip**: reference white is white, anything brighter cut off;
  - **knee**: unchanged to 0.75 of white, then an extended-Reinhard roll-off bringing 1,000 nits to white (on max(R, G, B));
  - **bt2390**: BT.2390's EETF, 1,000 to 203 nits in PQ (on max(R, G, B));
  - **bt2446a**: BT.2446-1 Method A, 1,000 to 100 nits;
  - **reinhard**: extended Reinhard, white point 1,000 nits (on max(R, G, B)), as a contrast;
  - **hlgsdr**: HLG only, the signal shown on an SDR screen (BT.1886), HLG's backward compatibility;
  - **clip8**: clip fed 8-bit decoded values, as Magick.NET-Q8 would hand them over.

  HLG is read two ways: **hlg** as display light (BT.2100's OOTF for a 1,000-nit display, gamma 1.2) and **hlgs** as the camera's scene light (signal 0.75 at reference white, no OOTF).
- **Decoded** by libheif (Magick.NET's HEIF decoder) at 10 bits (`tonemap92.py`), at half size (2 × 2 blocks of decoded values averaged; Trovolve measures at 512 pixels), written as 8-bit sRGB PNG and read by StandIn through Magick.NET. The systems' own renderings: WIC on Jamie's PC (HEVC and HEIF extensions), ImageIO on GitHub's Mac (`research-hdr-tone-mapping.yml`).
- **Scored** by StandIn's `hdr` report (`standin.patch` on `research/decoder-stand-in-set`): each HDR file as a stand-in for its original, against the original and the iPhone JPEG, and against every other picture of the set with Magick.NET's verdict on the original as the one expected.

## Findings

Full reports: [scores/hdr-report.md](scores/hdr-report.md) (the 57 photos) and [scores/hdr-report-control.md](scores/hdr-report-control.md) (the control). affLuma in grey levels; a duplicate is under 0.5 with a capture time.

1. **No curve makes an HDR copy a duplicate of the standard picture an iPhone stores with it.** Medians 1.18 (BT.2446 A) to 2.43 (Reinhard); Apple's own rendering 1.11, Windows' 2.78. Apple's SDR picture is its HDR picture tone-mapped *locally*: the gain map lifts most of a photo, not only its highlights (in one photo 96% of the pixels that stay below white are lifted by 10% or more, by 1.9 times at the median), and no global curve undoes that. The same will hold for any SDR copy an editor or camera makes with local tone mapping.
2. **Whether such a pair is still shown as similar shots:** BT.2446 A 56 of 57 similar and 1 duplicate, none unmatched; Apple's own 52 similar and 5 duplicates; Clip 48 similar and 9 unmatched; Windows' own 44 similar and 13 unmatched.
3. **Copies of one HDR picture match each other through every curve:** a PQ and an HLG copy made from the same light are duplicates, 0.09–0.13 apart (55 to 57 of 57), and through ImageIO (0.085). Through WIC they are 3.8 apart and never duplicates: Windows renders PQ and HLG unlike each other.
4. **Which curve looks like each system:** against Apple's own rendering of the same file, BT.2446 A 0.99, Clip 1.72, the roll-offs and Reinhard about 3. Against Windows', Clip 1.65 is nearest, BT.2446 A 2.64; no curve is close to Windows' HLG.
5. **The control** (HDR made from the standard picture by reference white, as #84's files and some converters do): Clip brings it back to a duplicate of its source (0.19, 4 of 4); Knee 0.89, BT.2446 A 1.93, BT.2390 2.26 and Reinhard 4.56 do not, as each changes the range below white. Every curve keeps these as similar shots.
6. **HLG, display light or camera light:** files made through BT.2100's display step read consistently with their PQ twins only when read the same way (0.12 against 1.76 with Clip), and Apple reads them that way (BT.2446 A 1.00 from Apple's rendering as display light, 1.78 as camera light). The #84 camera-shaped HLG, written as camera light, comes back to its source only when read as camera light (Clip 0.19, against 2.60 as display light).
7. **Other pictures' verdicts:** Clip changes 1 of 8,037, BT.2446 A 2, the rest 7. No pair through any route becomes a duplicate. Each change is an HDR copy no longer similar to an edited version or a neighbour its original was similar to, but one: through BT.2446 A (and WIC's HLG) a copy becomes similar to an edited version its original was not matched to (gradNorm 1.70 against 2.07).
8. **8 bits are enough for the yardstick:** Clip fed 8-bit decoded values gives the same scores as 10-bit (within 0.01), so Magick.NET-Q8 can stay.
9. **Sharpness against the original:** Clip 1.30, BT.2390 1.10, Knee 1.19, Apple's own 0.79, BT.2446 A 0.63, Reinhard 0.70, Windows' 1.06 (PQ) and 0.35 (HLG). An HDR photo's blurry verdict will differ from its standard copy's whichever curve.
10. **Speed:** in unoptimised numpy at half size about a second a picture for each curve; not measured in C#.

## Not done

- Real cameras' HDR files and their own JPEGs: no openly licensed Canon, Sony, Fujifilm, Nikon or Panasonic file was found (#81), so the HDR copies are made from iPhone photos. Whether a camera's own SDR JPEG is made globally (as the control) or locally (as Apple's) is not known.
- An HDR copy made by an editor (Lightroom, Photos) rather than from the gain map.
- Android's own HDR decoding, and Trovolve's iPhone app.
- Speed: in unoptimised numpy at half size, a curve took about a second a picture; the shared C# is not written.
- Each curve's settings (knee point, peak) beyond the one setting scored.
