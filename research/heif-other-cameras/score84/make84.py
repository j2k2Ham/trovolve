# Issue #84: HEIF files shaped as cameras and other phones write them, made from the stand-in set's originals, so that
# every decoding route in ADR 0003 can be scored on them without any camera maker's photos.
#
#   python -I make84.py <set> <out folder>
#
# Each original (Display P3, sRGB curve) is decoded by libheif (pillow-heif), its colour turned into what the file
# says, encoded by x265 (through pillow-heif) one tile at a time, and the tiles put into a HEIF of Trovolve's own
# writing, so that the grid, the colour box's place, the brand and the profile are as cameras write them. The capture
# time is kept (the original's Exif item, its orientation set to 1, as the pixels are written upright).
#
# Variants (name: layout, bit depth and chroma, colour box and where it goes):
#   g420s8      grid of 512 tiles, 8-bit 4:2:0 (Main), nclx 1/13/5 full on grid and tiles: iPhone-shaped, sRGB box
#   g420s       grid, 10-bit 4:2:0 (Main10, as OPPO and Panasonic), sRGB, grid and tiles
#   g422s       grid, 10-bit 4:2:2 (Range Extensions, as Canon, Sony, Fujifilm), sRGB, grid and tiles
#   g444s       grid, 10-bit 4:4:4 (Range Extensions), sRGB, grid and tiles
#   g422s-t     g422s with the colour box on the tiles only, as every camera writes it
#   g422pq-t    grid, 10-bit 4:2:2, BT.2100 PQ (nclx 9/16/9 full), tiles only: Canon's HDR PQ
#   g422hlg-t   grid, 10-bit 4:2:2, BT.2100 HLG (nclx 9/18/9 full), tiles only: Sony's or Nikon's HLG
#   g420hlg-t   grid, 10-bit 4:2:0 (Main10), HLG, tiles only: Panasonic's
#   i420s8      one coded image, 3072 x 2304 or 2304 x 3072 (within Media Foundation's documented 4096 x 2304), 8-bit 4:2:0, sRGB
#   i420s       one image, 3072 x 2304, 10-bit 4:2:0 Main10, sRGB
#   i422s       one image, 3072 x 2304, 10-bit 4:2:2, sRGB
#   i444s       one image, 3072 x 2304, 10-bit 4:4:4, sRGB
#   i420s8-big  one image at full size (5712 x 4284, wider than 4096), 8-bit 4:2:0, sRGB: the size limit alone
#   w420s8      grid of two tiles 5712 x 2142 (wider than 4096), 8-bit 4:2:0, sRGB, grid and tiles
#   w422s-t     the same grid, 10-bit 4:2:2, sRGB on the tiles only, as Fujifilm's 3936 x 2592 tiles
# PQ puts the original's white at 203 cd/m2 (BT.2408's reference white); HLG puts it at a signal of 0.75.
import io
import struct
import sys
from pathlib import Path

import numpy as np
import pillow_heif
from PIL import Image

SOURCES = ["IMG_3043", "IMG_3044", "IMG_3049", "IMG_3137"]
BIG = {"IMG_3043", "IMG_3044"}  # the variants wider than 4096 only for these two
VARIANTS = {
    # name: (layout, bits, chroma, colour, where)
    "g420s8": ("grid", 8, "420", "srgb", "both"),
    "g420s": ("grid", 10, "420", "srgb", "both"),
    "g422s": ("grid", 10, "422", "srgb", "both"),
    "g444s": ("grid", 10, "444", "srgb", "both"),
    "g422s-t": ("grid", 10, "422", "srgb", "tiles"),
    "g422pq-t": ("grid", 10, "422", "pq", "tiles"),
    "g422hlg-t": ("grid", 10, "422", "hlg", "tiles"),
    "g420hlg-t": ("grid", 10, "420", "hlg", "tiles"),
    "i420s8": ("single", 8, "420", "srgb", "both"),
    "i420s": ("single", 10, "420", "srgb", "both"),
    "i422s": ("single", 10, "422", "srgb", "both"),
    "i444s": ("single", 10, "444", "srgb", "both"),
    "i420s8-big": ("single-big", 8, "420", "srgb", "both"),
    "w420s8": ("wide", 8, "420", "srgb", "both"),
    "w422s-t": ("wide", 10, "422", "srgb", "tiles"),
}
NCLX = {"srgb": (1, 13, 5), "pq": (9, 16, 9), "hlg": (9, 18, 9)}

P3_TO_SRGB = np.array([[1.2249401, -0.2249404, 0.0], [-0.0420569, 1.0420571, 0.0], [-0.0196376, -0.0786361, 1.0982735]])
P3_TO_2020 = np.array([[0.7538330, 0.1985973, 0.0475697], [0.0457438, 0.9417772, 0.0124790], [-0.0012103, 0.0176017, 0.9836086]])


def srgb_eotf(v):
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)


def srgb_oetf(v):
    v = np.clip(v, 0, 1)
    return np.where(v <= 0.0031308, v * 12.92, 1.055 * v ** (1 / 2.4) - 0.055)


def pq_oetf(nits):
    m1, m2, c1, c2, c3 = 0.1593017578125, 78.84375, 0.8359375, 18.8515625, 18.6875
    y = np.clip(nits / 10000.0, 0, 1) ** m1
    return ((c1 + c2 * y) / (1 + c3 * y)) ** m2


def hlg_oetf(e):
    a, b, c = 0.17883277, 0.28466892, 0.55991073
    e = np.clip(e, 0, 1)
    return np.where(e <= 1 / 12, np.sqrt(3 * e), a * np.log(np.maximum(12 * e - b, 1e-9)) + c)


def encode_colour(p3_8bit, colour):
    """The original's Display P3 values (sRGB curve), as floats 0..1 in the colour the file will name."""
    lin = srgb_eotf(p3_8bit.astype(np.float64) / 255.0)
    if colour == "srgb":
        return srgb_oetf(lin @ P3_TO_SRGB.T)
    wide = np.clip(lin @ P3_TO_2020.T, 0, 1)
    if colour == "pq":
        return pq_oetf(wide * 203.0)
    # HLG: scene light scaled so that the original's white gives a signal of 0.75 (BT.2408).
    return hlg_oetf(wide * 0.26568)


# ---- boxes -----------------------------------------------------------------------------------------------------------

def box(kind, payload):
    return struct.pack(">I", 8 + len(payload)) + kind.encode() + payload


def fullbox(kind, version, flags, payload):
    return box(kind, struct.pack(">I", (version << 24) | flags) + payload)


def children(data, start, end):
    p = start
    while p < end:
        size, kind = struct.unpack(">I4s", data[p:p + 8])
        yield kind.decode(), p, p + size
        p += size


def coded_of(heif_bytes):
    """The hvcC box and the coded data of a single-image HEIF libheif wrote."""
    d = heif_bytes
    meta = next((s, e) for k, s, e in children(d, 0, len(d)) if k == "meta")
    hvcc = data = None
    for k, s, e in children(d, meta[0] + 12, meta[1]):
        if k == "iprp":
            for k2, s2, e2 in children(d, s + 8, e):
                if k2 == "ipco":
                    hvcc = next(d[s3:e3] for k3, s3, e3 in children(d, s2 + 8, e2) if k3 == "hvcC")
        if k == "iloc":
            version = d[s + 8]
            sizes = d[s + 12]
            offset_size, length_size = sizes >> 4, sizes & 15
            base_size = d[s + 13] >> 4
            assert offset_size == 4 and length_size == 4 and base_size in (0, 4) and version in (0, 1), (version, sizes)
            p = s + 14
            count = struct.unpack(">H", d[p:p + 2])[0]; p += 2
            assert count == 1
            p += 2  # item id
            if version == 1:
                p += 2  # construction method 0
            p += 2  # data reference index
            base = struct.unpack(">I", d[p:p + 4])[0] if base_size == 4 else 0
            p += base_size
            extents = struct.unpack(">H", d[p:p + 2])[0]; p += 2
            data = b"".join(d[base + o:base + o + n] for o, n in (struct.unpack(">II", d[p + 8 * i:p + 8 * i + 8]) for i in range(extents)))
    return hvcc, data


def as_main10(hvcc, data):
    """x265 here marks 10-bit 4:2:0 as Range Extensions (profile 4); cameras and OPPO write Main10 (profile 2). The
    general profile is rewritten in hvcC, the VPS and the SPS, where it lies byte-aligned; nothing else changes."""
    def ptl(b, at):
        assert b[at] & 0x1F == 4, b[at]
        b[at] = (b[at] & 0xE0) | 2
        b[at + 1:at + 5] = (0x20000000).to_bytes(4, "big")
        b[at + 5] &= 0xF0  # keep the four source flags; Main10 has the 43 reserved bits zero
        b[at + 6:at + 11] = bytes(5)
    def unescape(b):
        out, zeros = bytearray(), 0
        for x in b:
            if zeros >= 2 and x == 3:
                zeros = 0
                continue
            out.append(x)
            zeros = zeros + 1 if x == 0 else 0
        return out

    def escape(b):
        out, zeros = bytearray(), 0
        for x in b:
            if zeros >= 2 and x <= 3:
                out.append(3)
                zeros = 0
            out.append(x)
            zeros = zeros + 1 if x == 0 else 0
        return bytes(out)

    head = bytearray(hvcc[:8 + 23])
    ptl(head, 9)  # hvcC: size, type, version, then the profile
    body = bytearray()
    p = 8 + 23
    for _ in range(hvcc[8 + 22]):
        nal_type = hvcc[p] & 0x3F
        n = struct.unpack(">H", hvcc[p + 1:p + 3])[0]
        body += hvcc[p:p + 3]; p += 3
        for _ in range(n):
            length = struct.unpack(">H", hvcc[p:p + 2])[0]
            unit = unescape(hvcc[p + 2:p + 2 + length])
            if nal_type == 32:
                ptl(unit, 2 + 4)  # NAL header, then 32 bits before the profile
            elif nal_type == 33:
                ptl(unit, 2 + 1)
            unit = escape(unit)
            body += struct.pack(">H", len(unit)) + unit
            p += 2 + length
    whole = head[4:] + body
    return struct.pack(">I", 4 + len(whole)) + bytes(whole), data


def encode_tile(rgb, bits, chroma, nclx):
    """One tile through x265: its hvcC and coded data."""
    h, w, _ = rgb.shape
    if bits == 8:
        img = pillow_heif.from_bytes(mode="RGB", size=(w, h), data=np.round(rgb * 255).astype(np.uint8).tobytes())
    else:
        img = pillow_heif.from_bytes(mode="RGB;16", size=(w, h), data=(np.round(rgb * 1023).astype(np.uint16) << 6).tobytes())
    out = io.BytesIO()
    prim, trans, matrix = nclx
    img.save(out, quality=92, chroma=chroma, color_primaries=prim, transfer_characteristics=trans,
             matrix_coefficients=matrix, full_range_flag=1)
    hvcc, data = coded_of(out.getvalue())
    if bits == 10 and chroma == "420":
        hvcc, data = as_main10(hvcc, data)
    return hvcc, data


def exif_upright(exif):
    """The original's Exif as a HEIF Exif item, with Orientation set to 1."""
    body = bytearray(exif)
    t = 6 if body[:6] == b"Exif\x00\x00" else 0
    big = body[t:t + 2] == b"MM"
    u16, u32 = (">H", ">I") if big else ("<H", "<I")
    ifd = t + struct.unpack(u32, body[t + 4:t + 8])[0]
    for i in range(struct.unpack(u16, body[ifd:ifd + 2])[0]):
        e = ifd + 2 + 12 * i
        if struct.unpack(u16, body[e:e + 2])[0] == 0x0112:
            body[e + 8:e + 10] = struct.pack(u16, 1)
    return struct.pack(">I", t) + bytes(body)


def write_heif(path, width, height, tiles, columns, rows, bits, chroma, nclx, where, exif):
    """A HEIF of one coded image (tiles of one) or a grid, its colour box on the primary and the tiles, or the tiles."""
    ten_or_ext = bits == 10 or chroma != "420"
    major = "heix" if ten_or_ext else "heic"
    ftyp = box("ftyp", major.encode() + struct.pack(">I", 0) + b"mif1" + major.encode())
    grid = len(tiles) > 1 or columns * rows > 1
    n = len(tiles)
    tile_ids = list(range(2, 2 + n)) if grid else [1]
    primary = 1
    exif_id = (tile_ids[-1] + 1)

    props = []
    def prop(b):
        if b not in props:
            props.append(b)
        return props.index(b) + 1
    colr = box("colr", b"nclx" + struct.pack(">HHHB", *nclx, 0x80))
    pixi = fullbox("pixi", 0, 0, bytes([3, bits, bits, bits]))
    tw, th = tiles[0][2], tiles[0][3]
    assoc = {}
    for i, (hvcc, _, w, h) in zip(tile_ids, tiles):
        a = [prop(hvcc) | 0x80, prop(fullbox("ispe", 0, 0, struct.pack(">II", w, h))), prop(pixi)]
        if where in ("both", "tiles"):
            a.append(prop(colr) | 0x80)
        assoc[i] = a
    if grid:
        a = [prop(fullbox("ispe", 0, 0, struct.pack(">II", width, height))), prop(pixi)]
        if where == "both":
            a.append(prop(colr) | 0x80)
        assoc[primary] = a
    ipco = box("ipco", b"".join(props))
    ipma = fullbox("ipma", 0, 0, struct.pack(">I", len(assoc)) + b"".join(
        struct.pack(">HB", i, len(a)) + bytes(a) for i, a in sorted(assoc.items())))
    iprp = box("iprp", ipco + ipma)

    def infe(item, kind, hidden=False):
        return fullbox("infe", 2, 1 if hidden else 0, struct.pack(">HH", item, 0) + kind.encode() + b"\x00")
    entries = ([infe(primary, "grid")] if grid else []) + [infe(i, "hvc1", hidden=grid) for i in tile_ids] + [infe(exif_id, "Exif")]
    iinf = fullbox("iinf", 0, 0, struct.pack(">H", len(entries)) + b"".join(entries))
    refs = box("cdsc", struct.pack(">HHH", exif_id, 1, primary))
    if grid:
        refs = box("dimg", struct.pack(">HH", primary, n) + b"".join(struct.pack(">H", i) for i in tile_ids)) + refs
    iref = fullbox("iref", 0, 0, refs)
    hdlr = fullbox("hdlr", 0, 0, b"\x00" * 4 + b"pict" + b"\x00" * 12 + b"\x00")
    pitm = fullbox("pitm", 0, 0, struct.pack(">H", primary))
    grid_desc = struct.pack(">BBBBHH", 0, 0, rows - 1, columns - 1, width, height) if grid else b""
    idat = box("idat", grid_desc) if grid else b""

    # iloc version 1: 4-byte offsets and lengths, no base offset; the grid's descriptor in idat, the rest in mdat.
    located = ([(primary, 1, 0, len(grid_desc))] if grid else []) + [(i, 0, None, len(t[1])) for i, t in zip(tile_ids, tiles)] + [(exif_id, 0, None, len(exif))]
    def iloc_box(mdat_start):
        body = bytes([0x44, 0x00]) + struct.pack(">H", len(located))
        p = mdat_start
        for item, method, offset, length in located:
            if offset is None:
                offset = p; p += length
            body += struct.pack(">HHHHII", item, method, 0, 1, offset, length)
        return fullbox("iloc", 1, 0, body)
    def meta_box(mdat_start):
        return fullbox("meta", 0, 0, hdlr + pitm + iloc_box(mdat_start) + iinf + iref + iprp + idat)
    start = len(ftyp) + len(meta_box(0)) + 8
    mdat = box("mdat", b"".join(t[1] for t in tiles) + exif)
    Path(path).write_bytes(ftyp + meta_box(start) + mdat)


def make(set_dir, out_dir):
    out = Path(out_dir); out.mkdir(parents=True, exist_ok=True)
    for source in SOURCES:
        heif = pillow_heif.open_heif(Path(set_dir) / "originals" / f"{source}.HEIC")
        exif = exif_upright(heif.info["exif"])
        original = Image.frombytes("RGB", heif.size, bytes(heif.data), "raw", "RGB", heif.stride)
        for name, (layout, bits, chroma, colour, where) in VARIANTS.items():
            if layout in ("single-big", "wide") and source not in BIG:
                continue
            picture = original.resize((3072, 2304) if original.width >= original.height else (2304, 3072), Image.Resampling.LANCZOS) if layout == "single" else original
            values = encode_colour(np.asarray(picture), colour)
            h, w, _ = values.shape
            nclx = NCLX[colour]
            if layout == "grid":
                tw = th = 512
            elif layout == "wide":
                tw, th = w, (h + 1) // 2
            else:
                tw, th = w, h
            columns, rows = -(-w // tw), -(-h // th)
            padded = np.pad(values, ((0, rows * th - h), (0, columns * tw - w), (0, 0)), mode="edge")
            tiles = []
            for r in range(rows):
                for c in range(columns):
                    hvcc, data = encode_tile(padded[r * th:(r + 1) * th, c * tw:(c + 1) * tw], bits, chroma, nclx)
                    tiles.append((hvcc, data, tw, th))
            path = out / f"{source}.{name}.heic"
            write_heif(path, w, h, tiles, columns, rows, bits, chroma, nclx, where, exif)
            back = pillow_heif.open_heif(path, convert_hdr_to_8bit=False)
            print(f"{path.name}: {w}x{h}, {len(tiles)} tile(s) {tw}x{th}, {path.stat().st_size // 1024} KB; "
                  f"libheif reads {back.size} at {back.info.get('bit_depth')} bits", flush=True)


if __name__ == "__main__":
    make(sys.argv[1], sys.argv[2])
