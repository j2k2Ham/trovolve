# PROTOTYPE for issue #92, throwaway: HDR versions of the stand-in photos, written as cameras and editors write HDR HEIF.
#
# Each stand-in HEIC with an Apple HDR gain map is rebuilt as the HDR picture Apple shows (the SDR picture times its gain
# map, up to the photo's headroom, by Apple's published rule), then written twice as a 10-bit 4:2:0 HEIF in BT.2020:
#   <id>.pq.heic   PQ (nclx 9/16/9 full), the SDR picture's white at 203 cd/m2 (BT.2408's reference white)
#   <id>.hlg.heic  HLG (nclx 9/18/9 full), for a 1000 cd/m2 display, its white at 203 cd/m2 (signal 0.75)
# with the original's Exif (capture time kept, orientation upright). Highlights above the SDR white are the gain map's.
#
# make92.py <set> <out dir>     needs numpy, Pillow and pillow-heif (libheif with x265), and make84.py beside it.
import json
import struct
import sys
from multiprocessing import Pool
from pathlib import Path

import numpy as np
import pillow_heif
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from make84 import NCLX, P3_TO_2020, encode_tile, exif_upright, hlg_oetf, pq_oetf, srgb_eotf, write_heif  # noqa: E402

GAIN_MAP = "urn:com:apple:photo:2020:aux:hdrgainmap"
REFERENCE_WHITE = 203.0
HLG_PEAK = 1000.0
BT2020_Y = np.array([0.2627, 0.6780, 0.0593], dtype=np.float32)


def maker_note(exif):
    """Apple's maker note tags as numbers, from the Exif sub-IFD's MakerNote."""
    ex = Image.Exif()
    ex.load(exif if exif[:6] == b"Exif\x00\x00" else b"Exif\x00\x00" + exif)
    note = ex.get_ifd(0x8769).get(0x927C)
    if not note or not note.startswith(b"Apple iOS"):
        return {}
    tags = {}
    count = struct.unpack(">H", note[14:16])[0]
    for i in range(count):
        e = 16 + 12 * i
        tag, kind, n = struct.unpack(">HHI", note[e:e + 8])
        if n != 1:
            continue
        if kind in (5, 10):
            at = struct.unpack(">I", note[e + 8:e + 12])[0]
            num, den = struct.unpack(">ii" if kind == 10 else ">II", note[at:at + 8])
            tags[tag] = num / den if den else 0.0
        elif kind in (4, 9):
            tags[tag] = struct.unpack(">i" if kind == 9 else ">I", note[e + 8:e + 12])[0]
        elif kind == 3:
            tags[tag] = struct.unpack(">H", note[e + 8:e + 10])[0]
    return tags


def headroom(tags):
    """Apple's rule for how far above SDR white the gain map reaches (Applying Apple HDR effect to your photos)."""
    m33, m48 = tags.get(33), tags.get(48)
    if m33 is None or m48 is None:
        return None
    if m33 < 1.0:
        stops = -20.0 * m48 + 1.8 if m48 <= 0.01 else -0.101 * m48 + 1.601
    else:
        stops = -70.0 * m48 + 3.0 if m48 <= 0.01 else -0.303 * m48 + 2.303
    return 2.0 ** max(stops, 0.0)


def hlg_from_display(wide_nits):
    """BT.2100's HLG signal for display light on a 1000 cd/m2 display (the OOTF undone, gamma 1.2)."""
    fd = np.clip(wide_nits / HLG_PEAK, 0, 1)
    yd = np.maximum(fd @ BT2020_Y, 1e-6)[..., None]
    es = fd * yd ** (-0.2 / 1.2)
    return hlg_oetf(np.clip(es, 0, 1))


def one(job):
    source, out_dir = job
    heif = pillow_heif.open_heif(source)
    im = heif[0]
    ids = im.info.get("aux", {}).get(GAIN_MAP)
    if not ids:
        return None
    tags = maker_note(im.info["exif"])
    room = headroom(tags)
    if room is None:
        return {"id": source.stem, "skipped": "no headroom in the maker note"}
    sdr = np.asarray(Image.frombytes("RGB", im.size, bytes(im.data), "raw", "RGB", im.stride), dtype=np.float32) / 255.0
    gain_image = im.get_aux_image(ids[0])
    gain = Image.frombytes("L", gain_image.size, bytes(gain_image.data), "raw", "L", gain_image.stride).resize(im.size, Image.Resampling.BILINEAR)
    g = srgb_eotf(np.asarray(gain, dtype=np.float32) / 255.0).astype(np.float32)[..., None]
    lin = srgb_eotf(sdr).astype(np.float32) * (1.0 + (room - 1.0) * g)
    del sdr, g
    wide = np.clip(lin @ P3_TO_2020.T.astype(np.float32), 0, None) * REFERENCE_WHITE
    del lin
    y = wide @ BT2020_Y
    stats = {"id": source.stem, "headroom": round(room, 3), "peak_nits": round(float(np.percentile(y, 99.99)), 1),
             "above_white": round(float((y > REFERENCE_WHITE * 1.01).mean()), 4)}
    del y
    exif = exif_upright(im.info["exif"])
    h, w, _ = wide.shape
    for colour, values in (("pq", lambda: pq_oetf(wide)), ("hlg", lambda: hlg_from_display(wide))):
        hvcc, data = encode_tile(values().astype(np.float64), 10, "420", NCLX[colour])
        write_heif(Path(out_dir) / f"{source.stem}.{colour}.heic", w, h, [(hvcc, data, w, h)], 1, 1, 10, "420", NCLX[colour], "both", exif)
    print(json.dumps(stats), flush=True)
    return stats


if __name__ == "__main__":
    set_dir, out_dir = Path(sys.argv[1]), Path(sys.argv[2])
    out_dir.mkdir(parents=True, exist_ok=True)
    only = sys.argv[3:]
    sources = sorted(p for p in (set_dir / "originals").glob("IMG_3*.HEIC") if not only or p.stem in only)
    with Pool(3) as pool:
        results = [r for r in pool.imap(one, [(s, out_dir) for s in sources]) if r]
    (out_dir.parent / "hdr-made.json").write_text(json.dumps(results, indent=1))
