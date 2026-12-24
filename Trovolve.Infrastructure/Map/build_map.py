# Makes world.pmtiles, the map of the world built into every program: OpenStreetMap's data as Protomaps publishes it, cut
# down to the layers, details and names Trovolve draws. See README.md beside this file for where the input comes from.
#   pmtiles extract https://build.protomaps.com/<yyyymmdd>.pmtiles world-whole.pmtiles --maxzoom=6
#   python3 build_map.py world-whole.pmtiles world.pmtiles
import gzip, hashlib, json, struct, sys

# What the page's map style (Trovolve.ReactUI/lib/worldMap.ts) reads, and nothing else. A layer or detail it starts to use
# goes here first, and the file is made again.
KEEP = {
    'earth': {'kind'},
    'landcover': {'kind'},
    'water': {'kind', 'name', 'name:en', 'min_zoom'},
    'boundaries': {'kind', 'kind_detail', 'disputed'},
    'roads': {'kind', 'kind_detail', 'min_zoom'},
    'places': {'kind', 'kind_detail', 'name', 'name:en', 'min_zoom', 'population_rank', 'sort_key', 'capital'},
}

HEADER = struct.Struct('<7sB11Q6B4iB2i')
GZIP, ROOT_ROOM, PER_LEAF = 2, 16384 - 127, 2048


# ---- protocol buffers, as far as a vector tile uses them

def read_varint(b, at):
    value = shift = 0
    while True:
        byte = b[at]; at += 1
        value |= (byte & 0x7F) << shift
        if byte < 0x80: return value, at
        shift += 7


def varint(n):
    out = bytearray()
    while n > 0x7F:
        out.append(n & 0x7F | 0x80); n >>= 7
    out.append(n)
    return bytes(out)


def fields(b):
    at = 0
    while at < len(b):
        tag, at = read_varint(b, at)
        kind = tag & 7
        if kind == 0: value, at = read_varint(b, at)
        else:
            if kind == 2: size, at = read_varint(b, at)
            else: size = {1: 8, 5: 4}[kind]
            value = b[at:at + size]; at += size
        yield tag >> 3, kind, value


def field(number, kind, value):
    head = varint(number << 3 | kind)
    if kind == 0: return head + varint(value)
    return head + (varint(len(value)) if kind == 2 else b'') + value


def packed(b):
    at, out = 0, []
    while at < len(b):
        value, at = read_varint(b, at)
        out.append(value)
    return out


# ---- a tile, with only what is kept

def trim_layer(layer):
    parts = list(fields(layer))
    name = next(v for n, _, v in parts if n == 1).decode()
    if name not in KEEP: return b''
    keys = [v.decode() for n, _, v in parts if n == 3]
    values = [v for n, _, v in parts if n == 4]
    new_keys, new_values, features = {}, {}, []
    for n, _, feature in parts:
        if n != 2: continue
        out = b''
        for fn, fk, fv in fields(feature):
            if fn == 1: continue  # the feature's id, which nothing asks for
            if fn == 2:
                tags, kept = packed(fv), []
                for k, v in zip(tags[::2], tags[1::2]):
                    if keys[k] in KEEP[name]:
                        kept += [new_keys.setdefault(keys[k], len(new_keys)), new_values.setdefault(values[v], len(new_values))]
                fv = b''.join(map(varint, kept))
            out += field(fn, fk, fv)
        features.append(field(2, 2, out))
    out = b''.join(field(n, k, v) for n, k, v in parts if n == 1) + b''.join(features)
    out += b''.join(field(3, 2, k.encode()) for k in new_keys) + b''.join(field(4, 2, v) for v in new_values)
    return out + b''.join(field(n, k, v) for n, k, v in parts if n in (5, 15))


def trim(tile):
    layers = (trim_layer(v) for n, _, v in fields(gzip.decompress(tile)) if n == 3)
    return gzip.compress(b''.join(field(3, 2, l) for l in layers if l), 9, mtime=0)


# ---- the file: PMTiles, version 3

def read_directory(b):
    b = gzip.decompress(b)
    count, at = read_varint(b, 0)
    columns = []
    for _ in range(4):
        column = []
        for _ in range(count):
            value, at = read_varint(b, at)
            column.append(value)
        columns.append(column)
    entries, tile = [], 0
    for i, (step, run, length, offset) in enumerate(zip(*columns)):
        tile += step
        entries.append((tile, entries[i - 1][1] + entries[i - 1][2] if offset == 0 else offset - 1, length, run))
    return entries


def write_directory(entries):
    out, last = varint(len(entries)), 0
    for tile, *_ in entries:
        out += varint(tile - last); last = tile
    out += b''.join(varint(run) for *_, run in entries) + b''.join(varint(length) for _, _, length, _ in entries)
    for i, (_, offset, _, _) in enumerate(entries):
        follows = i > 0 and offset == entries[i - 1][1] + entries[i - 1][2]
        out += varint(0 if follows else offset + 1)
    return gzip.compress(out, 9, mtime=0)


def main(source, target):
    whole = open(source, 'rb').read()
    head = list(HEADER.unpack(whole[:127]))
    assert head[:2] == [b'PMTiles', 3] and head[14:16] == [GZIP, GZIP], 'not a PMTiles 3 file of gzipped tiles'
    root, root_size, _, _, leaves, _, data = head[2:9]

    entries = []
    for entry in read_directory(whole[root:root + root_size]):
        if entry[3] > 0: entries.append(entry)
        else: entries += read_directory(whole[leaves + entry[1]:leaves + entry[1] + entry[2]])

    tiles, places, trimmed, kept = bytearray(), {}, {}, []
    for tile, offset, length, run in entries:
        if offset not in trimmed:
            body = trim(whole[data + offset:data + offset + length])
            same = hashlib.sha256(body).digest()
            if same not in places:
                places[same] = (len(tiles), len(body))
                tiles += body
            trimmed[offset] = places[same]
        kept.append((tile, *trimmed[offset], run))

    first, rest = write_directory(kept), b''
    if len(first) > ROOT_ROOM:
        points = []
        for i in range(0, len(kept), PER_LEAF):
            leaf = write_directory(kept[i:i + PER_LEAF])
            points.append((kept[i][0], len(rest), len(leaf), 0))
            rest += leaf
        first = write_directory(points)
    about = gzip.compress(json.dumps({'name': 'Trovolve world', 'attribution': '© OpenStreetMap', 'type': 'baselayer'}, ensure_ascii=False).encode(), 9, mtime=0)

    at = 127
    for i, part in ((2, first), (4, about), (6, rest), (8, tiles)):
        head[i], head[i + 1] = at, len(part)
        at += len(part)
    head[12] = len(places)
    with open(target, 'wb') as out:
        out.write(HEADER.pack(*head) + first + about + rest + tiles)
    print(f'{target}: zoom {head[17]} to {head[18]}, {sum(e[3] for e in kept):,} tiles, {at:,} bytes')


if __name__ == '__main__':
    main(*sys.argv[1:])
