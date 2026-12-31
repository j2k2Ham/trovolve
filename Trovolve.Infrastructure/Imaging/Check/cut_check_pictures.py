"""Cuts whole tiles out of a HEIC, into a HEIC of their own, none of them coded again (see README.md)."""
import struct
import sys


def boxes(data, start, end):
    while start + 8 <= end:
        size, name = struct.unpack_from(">I4s", data, start)
        at = start + 8
        if size == 1:
            size, at = struct.unpack_from(">Q", data, at)[0], at + 8
        elif size == 0:
            size = end - start
        yield name.decode("latin-1"), at, start + size
        start += size


def number(data, at, size):
    return int.from_bytes(data[at:at + size], "big"), at + size


def box(name, *content):
    whole = b"".join(content)
    return struct.pack(">I4s", len(whole) + 8, name.encode()) + whole


def full(name, version, flags, *content):
    return box(name, struct.pack(">I", version << 24 | flags), *content)


class Heic:
    def __init__(self, data):
        self.data = data
        meta = next((s, e) for n, s, e in boxes(data, 0, len(data)) if n == "meta")
        inside = {n: (s, e) for n, s, e in boxes(data, meta[0] + 4, meta[1])}
        s, _ = inside["pitm"]
        self.primary = number(data, s + 4, 2 if data[s] == 0 else 4)[0]
        self.idat = inside.get("idat")
        s, e = inside["iref"]
        wide = 2 if data[s] == 0 else 4
        self.tiles = []
        for n, a, _ in boxes(data, s + 4, e):
            source, a = number(data, a, wide)
            count, a = number(data, a, 2)
            to = [number(data, a + i * wide, wide)[0] for i in range(count)]
            if n == "dimg" and source == self.primary:
                self.tiles = to
        s, e = inside["iprp"]
        parts = [(n, a, b) for n, a, b in boxes(data, s, e)]
        ipco = next((a, b) for n, a, b in parts if n == "ipco")
        self.shared = [(n, data[a - 8:b]) for n, a, b in boxes(data, *ipco)]
        self.has = {}
        for n, a, b in parts:
            if n != "ipma":
                continue
            version, flags = data[a], data[a + 3]
            count, a = number(data, a + 4, 4)
            for _ in range(count):
                item, a = number(data, a, 2 if version == 0 else 4)
                many, a = number(data, a, 1)
                for _ in range(many):
                    which, a = number(data, a, 2 if flags & 1 else 1)
                    self.has.setdefault(item, []).append(self.shared[(which & (0x7FFF if flags & 1 else 0x7F)) - 1])
        s, _ = inside["iloc"]
        version = data[s]
        sizes, a = number(data, s + 4, 2)
        off, length, base, index = sizes >> 12, sizes >> 8 & 15, sizes >> 4 & 15, sizes & 15 if version else 0
        count, a = number(data, a, 2 if version < 2 else 4)
        self.at = {}
        for _ in range(count):
            item, a = number(data, a, 2 if version < 2 else 4)
            method = 0
            if version:
                method, a = number(data, a, 2)
            a += 2
            start, a = number(data, a, base)
            extents, a = number(data, a, 2)
            pieces = []
            for _ in range(extents):
                a += index
                o, a = number(data, a, off)
                n, a = number(data, a, length)
                pieces.append((start + o, n))
            self.at[item] = (method & 15, pieces)

    def bytes_of(self, item):
        method, pieces = self.at[item]
        start = self.idat[0] if method == 1 else 0
        return b"".join(self.data[start + o:start + o + n] for o, n in pieces)


def cut(data, left, top, across, down):
    """The tiles from the one `left` along and `top` down, so many of them each way, as a photo of their own."""
    photo = Heic(data)
    grid = photo.bytes_of(photo.primary)
    columns = grid[3] + 1
    chosen = [photo.tiles[y * columns + x] for y in range(top, top + down) for x in range(left, left + across)]
    first = photo.has[chosen[0]]
    named = {n: whole for n, whole in first}
    width, height = struct.unpack_from(">II", named["ispe"], 12)
    # What the tiles need, and the colours, wherever the file names them.
    colours = [w for n, w in photo.has[photo.primary] + first if n == "colr"]
    colours = list(dict.fromkeys(colours))
    kept = [named["ispe"], named["hvcC"]] + ([named["pixi"]] if "pixi" in named else []) + colours
    shared = kept + [full("ispe", 0, 0, struct.pack(">II", width * across, height * down))]
    ids = list(range(1, len(chosen) + 1))
    whole = len(chosen) + 1
    ties = [i + 1 for i in range(len(kept))]
    on = [bytes([len(ties)]) + bytes(t | (0x80 if kept[t - 1][4:8] == b"hvcC" else 0) for t in ties)] * len(chosen)
    of_grid = [len(shared)] + [i + 1 for i, w in enumerate(kept) if w[4:8] in (b"pixi", b"colr")]
    ipma = full("ipma", 0, 0, struct.pack(">I", whole), *(struct.pack(">H", i) + o for i, o in zip(ids, on)),
                struct.pack(">H", whole), bytes([len(of_grid)]), bytes(of_grid))
    infe = [full("infe", 2, 1, struct.pack(">HH4s", i, 0, b"hvc1"), b"\0") for i in ids] + [full("infe", 2, 0, struct.pack(">HH4s", whole, 0, b"grid"), b"\0")]
    coded = [photo.bytes_of(t) for t in chosen]
    described = struct.pack(">BBBBHH", 0, 0, down - 1, across - 1, width * across, height * down)

    def meta(places):
        iloc = full("iloc", 1, 0, struct.pack(">BBH", 0x44, 0, whole),
                    *(struct.pack(">HHHHII", i, 0, 0, 1, p, len(c)) for i, p, c in zip(ids, places, coded)),
                    struct.pack(">HHHHII", whole, 1, 0, 1, 0, len(described)))
        return full("meta", 0, 0, full("hdlr", 0, 0, struct.pack(">I4s12x", 0, b"pict"), b"\0"), full("pitm", 0, 0, struct.pack(">H", whole)),
                    full("iinf", 0, 0, struct.pack(">H", whole), *infe),
                    full("iref", 0, 0, box("dimg", struct.pack(">HH", whole, len(ids)), *(struct.pack(">H", i) for i in ids))),
                    box("iprp", box("ipco", *shared), ipma), box("idat", described), iloc)

    ftyp = box("ftyp", b"heic", struct.pack(">I", 0), b"mif1heic")
    start = len(ftyp) + len(meta([0] * len(ids))) + 8
    places = []
    for c in coded:
        places.append(start)
        start += len(c)
    return ftyp + meta(places) + box("mdat", *coded)


def bare(data):
    """A JPEG without what a program wrote about it (EXIF), its colour profile kept."""
    out, at = data[:2], 2
    while data[at + 1] != 0xDA:
        end = at + 2 + struct.unpack_from(">H", data, at + 2)[0]
        if data[at + 1] != 0xE1:
            out += data[at:end]
        at = end
    return out + data[at:]


if __name__ == "__main__":
    what, source, target = sys.argv[1:4]
    with open(source, "rb") as f:
        given = f.read()
    made = bare(given) if what == "bare" else cut(given, *map(int, sys.argv[4:8]))
    with open(target, "wb") as f:
        f.write(made)
    print(f"{target}: {len(made):,} bytes")
