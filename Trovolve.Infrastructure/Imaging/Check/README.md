# The check pictures

Small pictures Trovolve decodes each time it starts, to notice a decoder that a system update has changed while it kept its name (issue 187; [ADR 0003](../../../docs/adr/0003-how-each-platform-decodes.md), *Noticing a decoder that changed*). They are embedded in every program (`CheckPictures`), 655 KB in all. `NoticingAnalyzer` (Application) holds what the decoder makes of them to what it made of them before.

They are cut from the public stand-in set (the pre-release `decoder-stand-in-set`), photos taken for it, of nothing private. None says where or when it was taken, or by which camera.

| File | What it is |
|---|---|
| `check.heic` | 1280 × 1792 pixels of a photo in Display P3: four whole tiles of the iPhone's own HEVC, not coded again |
| `check.jpg` | The same piece as a JPEG in Display P3. It has to be over about a million pixels, as Apple silicon reads a smaller one in software and so would show nothing of its hardware |
| `check-10bit.heic` | 512 × 512 pixels in ten bits, 4:2:0: one whole tile of a file shaped as cameras save theirs. Decoded only on an Android phone whose hardware takes ten bits |
| `check-10bit.reading` | What Trovolve's reader makes of `check-10bit.heic` (its signature, 32 × 32 cells of three colours). The makers' hardware measured in issue 161 gave the same reading, within 0.005, of eight whole files like it |

## Making them again

`cut_check_pictures.py` copies whole tiles into a HEIC of their own, and `bare` takes what is not needed out of a JPEG. On a Mac, with the set's files to hand:

```sh
python3 -I cut_check_pictures.py cut  IMG_3044.HEIC        check.heic       3 1 2 2
sips -s format jpeg -s formatOptions 70 check.heic --out whole.jpg
python3 -I cut_check_pictures.py bare whole.jpg            check.jpg
python3 -I cut_check_pictures.py cut  IMG_3049.g420s.heic  check-10bit.heic 3 5 1 1
```

`check-10bit.reading` is made by the test `Make_What_Is_Kept_Of_The_One_In_Ten_Bits_Again` (`CheckPicturesTests`), which runs only when asked for by name, on a Mac.

**A check picture that is replaced starts again:** what is kept goes by each file's SHA-256, so every device meets the new one for the first time, and a change of its decoder in that very update goes unseen. Replace one only for a reason.
