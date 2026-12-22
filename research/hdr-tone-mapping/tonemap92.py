# PROTOTYPE for issue #92, throwaway: each HDR HEIF made by make92.py, decoded by libheif (Magick.NET's HEIF decoder) at
# its full 10 bits, through every candidate curve, written as 8-bit sRGB PNG for StandIn to read through Magick.NET:
#   <set>/other/tm-<curve>/<id>.<pq|hlg>.png
# At half size (each 2 x 2 block of decoded values averaged first), to keep memory and time in hand: Trovolve measures
# at 512 pixels, and a copy at half size is still the same picture. Also tm-clip8: the clip curve fed 8-bit values, as Magick.NET-Q8 would hand them over; and tm-hlgsdr: HLG shown as SDR.
#
# tonemap92.py <set> [--scene]     --scene: only the HLG files again, read as scene light (<id>.hlgs.png)
import sys
from multiprocessing import Pool
from pathlib import Path

import numpy as np
import pillow_heif
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from curves92 import CURVES, display_nits, hlg_as_sdr, to_srgb8  # noqa: E402


def signal_of(path):
    im = pillow_heif.open_heif(path, convert_hdr_to_8bit=False)[0]
    w, h = im.size
    raw = np.frombuffer(bytes(im.data), dtype="<u2").reshape(h, im.stride // 2)[:, :w * 3].reshape(h, w, 3)
    v = (raw >> 6).astype(np.float32) / 1023.0
    v = v[:h // 2 * 2, :w // 2 * 2]
    return (v[0::2, 0::2] + v[1::2, 0::2] + v[0::2, 1::2] + v[1::2, 1::2]) / 4


def one(job):
    path, set_dir, scene = job
    stem, transfer = path.stem.split(".")
    if scene:
        if transfer != "hlg":
            return
        transfer = "hlgs"  # the same HLG file, read as the camera's scene light
    signal = signal_of(path)
    nits = display_nits(signal, transfer).astype(np.float32)
    outs = {name: lambda f=f: f(nits) for name, f in CURVES.items()}
    outs["clip8"] = lambda: display_nits(np.round(signal * 255) / 255, transfer).astype(np.float32) / 203.0
    if transfer in ("hlg", "hlgs"):
        outs["hlgsdr"] = lambda: hlg_as_sdr(signal)
    for name, make in outs.items():
        folder = set_dir / "other" / f"tm-{name}"
        folder.mkdir(parents=True, exist_ok=True)
        Image.fromarray(to_srgb8(make().astype(np.float32))).save(folder / f"{stem}.{transfer}.png", compress_level=1)
    print(path.name, flush=True)


if __name__ == "__main__":
    set_dir = Path(sys.argv[1])
    files = sorted((set_dir / "other" / "hdr").glob("*.heic"))
    with Pool(3) as pool:
        list(pool.imap_unordered(one, [(f, set_dir, "--scene" in sys.argv) for f in files]))
