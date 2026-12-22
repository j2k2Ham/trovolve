"""Issue #83: a 48-megapixel HEIC shaped as an iPhone writes one (a grid of 512 x 512 tiles, 8-bit 4:2:0), to see
whether a phone decodes one whole within its memory. Made as research/heif-other-cameras/score84/make84.py makes its
g420s8 variant, from the stand-in original IMG_3043 (5712 x 4284) enlarged to 8064 x 6048, an iPhone's 48-megapixel
size, with make84's own functions; sRGB, its colour box on the grid and the tiles.

    python -I make48.py <folder holding make84.py> <set> <out file>
"""
import sys
from pathlib import Path

sys.path.insert(0, sys.argv[1])
import make84  # noqa: E402
import numpy as np  # noqa: E402
import pillow_heif  # noqa: E402
from PIL import Image  # noqa: E402

heif = pillow_heif.open_heif(Path(sys.argv[2]) / "originals" / "IMG_3043.HEIC")
exif = make84.exif_upright(heif.info["exif"])
original = Image.frombytes("RGB", heif.size, bytes(heif.data), "raw", "RGB", heif.stride)
big = original.resize((8064, 6048), Image.Resampling.LANCZOS)
values = make84.encode_colour(np.asarray(big), "srgb")
h, w, _ = values.shape
tw = th = 512
columns, rows = -(-w // tw), -(-h // th)
padded = np.pad(values, ((0, rows * th - h), (0, columns * tw - w), (0, 0)), mode="edge")
tiles = []
for r in range(rows):
    for c in range(columns):
        hvcc, data = make84.encode_tile(padded[r * th:(r + 1) * th, c * tw:(c + 1) * tw], 8, "420", make84.NCLX["srgb"])
        tiles.append((hvcc, data, tw, th))
make84.write_heif(Path(sys.argv[3]), w, h, tiles, columns, rows, 8, "420", make84.NCLX["srgb"], "both", exif)
back = pillow_heif.open_heif(sys.argv[3])
print(f"{sys.argv[3]}: {w}x{h}, {len(tiles)} tiles, {Path(sys.argv[3]).stat().st_size // 1024} KB; libheif reads {back.size}")
