"""Issue #87: how common each format and colour description is in a library, counts only.

    python -I count.py <folder> [<folder> ...]

Walks each folder as a scan does (every file MediaFiles takes in as a picture, `_Trovolve_Removed` skipped), reads only
each file's headers, opens nothing for writing, and prints counts: never a name, path, date or place.

The format is the one the file's first bytes say (PictureSignature), not its extension. The colour description:
  - an ICC profile built on matrices (rXYZ, gXYZ, bXYZ and their TRCs), by family from its primaries: sRGB, Display P3,
    Adobe RGB, ProPhoto RGB, or other;
  - an ICC profile built on tables (no rXYZ or rTRC: an A2B0 lookup table), or a grey one (kTRC);
  - no ICC, EXIF colour space uncalibrated and interoperability index R03 (Adobe RGB by EXIF);
  - no ICC otherwise (PNG's sRGB or cICP chunk counted apart);
  - nclx (HEIC), by primaries/transfer/matrix.
"""
import collections
import os
import struct
import sys
import zlib

IMAGES = {'.jpg', '.jpeg', '.png', '.gif', '.bmp', '.tif', '.tiff', '.webp', '.heic', '.heif'}
REMOVED = '_trovolve_removed'
HEIF_BRANDS = {b'heic', b'heix', b'heim', b'heis', b'hevc', b'hevx', b'mif1', b'msf1', b'avif', b'avis'}

# Each family's primaries as an ICC profile holds them, adapted to D50 (rXYZ, gXYZ, bXYZ).
FAMILIES = {
    'sRGB': ((0.4361, 0.2225, 0.0139), (0.3851, 0.7169, 0.0971), (0.1431, 0.0606, 0.7141)),
    'Display P3': ((0.5151, 0.2412, -0.0011), (0.2919, 0.6922, 0.0419), (0.1571, 0.0666, 0.7841)),
    'Adobe RGB': ((0.6097, 0.3111, 0.0195), (0.2053, 0.6257, 0.0609), (0.1492, 0.0632, 0.7446)),
    'ProPhoto RGB': ((0.7977, 0.2880, 0.0000), (0.1352, 0.7119, 0.0000), (0.0313, 0.0001, 0.8251)),
}


def signature(head):
    if head[:3] == b'\xff\xd8\xff': return 'JPEG'
    if head[:8] == b'\x89PNG\r\n\x1a\n': return 'PNG'
    if head[:6] in (b'GIF87a', b'GIF89a'): return 'GIF'
    if head[:2] == b'BM': return 'BMP'
    if head[:4] in (b'II*\x00', b'MM\x00*'): return 'TIFF'
    if head[:4] == b'RIFF' and head[8:12] == b'WEBP': return 'WebP'
    if head[4:8] == b'ftyp':
        size = struct.unpack('>I', head[:4])[0]
        brands = {head[8:12]} | {head[i:i + 4] for i in range(16, min(size, len(head)), 4)}
        if b'avif' in brands or b'avis' in brands: return 'AVIF'
        if brands & HEIF_BRANDS: return 'HEIC'
    return 'unknown'


def classify_icc(icc):
    if len(icc) < 132: return 'ICC, unreadable'
    if icc[16:20] == b'GRAY': return 'ICC, grey'
    count = struct.unpack('>I', icc[128:132])[0]
    tags = {}
    for i in range(min(count, 200)):
        sig, off, size = struct.unpack('>4sII', icc[132 + 12 * i:144 + 12 * i])
        tags[sig] = (off, size)
    if not all(t in tags for t in (b'rXYZ', b'gXYZ', b'bXYZ', b'rTRC')):
        return 'ICC, tables'

    def xyz(tag):
        off, _ = tags[tag]
        return tuple(struct.unpack('>i', icc[off + 8 + 4 * k:off + 12 + 4 * k])[0] / 65536 for k in range(3))

    got = (xyz(b'rXYZ'), xyz(b'gXYZ'), xyz(b'bXYZ'))
    for name, want in FAMILIES.items():
        if max(abs(a - b) for g, w in zip(got, want) for a, b in zip(g, w)) < 0.01:
            return f'ICC matrix, {name}'
    return 'ICC matrix, other'


def exif_colour(tiff):
    """EXIF's ColorSpace and InteroperabilityIndex from a TIFF-structured EXIF block, or (None, None)."""
    try:
        e = '<' if tiff[:2] == b'II' else '>'
        u16 = lambda o: struct.unpack(e + 'H', tiff[o:o + 2])[0]
        u32 = lambda o: struct.unpack(e + 'I', tiff[o:o + 4])[0]

        def entries(ifd):
            n = u16(ifd)
            return {u16(ifd + 2 + 12 * i): ifd + 2 + 12 * i for i in range(n)}

        ifd0 = entries(u32(4))
        if 0x8769 not in ifd0: return None, None
        exif = entries(u32(ifd0[0x8769] + 8))
        space = u16(exif[0xA001] + 8) if 0xA001 in exif else None
        index = None
        if 0xA005 in exif:
            interop = entries(u32(exif[0xA005] + 8))
            if 0x0001 in interop:
                p = interop[0x0001]
                index = tiff[p + 8:p + 11].decode('latin1', 'replace')
        return space, index
    except (struct.error, IndexError, KeyError):
        return None, None


def jpeg(f):
    icc_parts, exif = {}, None
    f.seek(2)
    while True:
        m = f.read(2)
        if len(m) < 2 or m[0] != 0xFF: break
        if m[1] in (0xD9, 0xDA): break
        if 0xD0 <= m[1] <= 0xD7 or m[1] == 0x01: continue
        size = struct.unpack('>H', f.read(2))[0]
        body = f.read(size - 2)
        if m[1] == 0xE2 and body[:12] == b'ICC_PROFILE\x00':
            icc_parts[body[12]] = body[14:]
        elif m[1] == 0xE1 and body[:6] == b'Exif\x00\x00' and exif is None:
            exif = body[6:]
    icc = b''.join(icc_parts[k] for k in sorted(icc_parts)) if icc_parts else None
    return icc, exif, None


def png(f):
    f.seek(8)
    icc, exif, note = None, None, None
    while True:
        h = f.read(8)
        if len(h) < 8: break
        size, kind = struct.unpack('>I4s', h)
        if kind == b'IDAT' or kind == b'IEND': break
        body = f.read(size)
        f.seek(4, 1)
        if kind == b'iCCP':
            name_end = body.index(b'\x00')
            icc = zlib.decompress(body[name_end + 2:])
        elif kind == b'sRGB': note = 'sRGB chunk'
        elif kind == b'cICP': note = f'cICP {body[0]}/{body[1]}/{body[2]}'
        elif kind == b'eXIf': exif = body
    return icc, exif, note


def tiff(f):
    f.seek(0)
    data = f.read(8)
    e = '<' if data[:2] == b'II' else '>'
    ifd = struct.unpack(e + 'I', data[4:8])[0]
    f.seek(ifd)
    n = struct.unpack(e + 'H', f.read(2))[0]
    raw = f.read(12 * n)
    icc = None
    for i in range(n):
        tag, typ, count, value = struct.unpack(e + 'HHII', raw[12 * i:12 * i + 12])
        if tag == 34675:
            f.seek(value)
            icc = f.read(count)
    # A TIFF's EXIF sub-IFD sits in the TIFF itself, so the whole header block is read as one EXIF block.
    f.seek(0)
    head = f.read(1 << 20)
    return icc, head, None


def webp(f):
    f.seek(12)
    icc, exif = None, None
    while True:
        h = f.read(8)
        if len(h) < 8: break
        kind, size = struct.unpack('<4sI', h)
        if kind == b'ICCP': icc = f.read(size)
        elif kind == b'EXIF':
            exif = f.read(size)
            if exif[:6] == b'Exif\x00\x00': exif = exif[6:]
        else: f.seek(size, 1)
        if size % 2: f.seek(1, 1)
    return icc, exif, None


def gif(f):
    data = f.read(1 << 20)
    i = data.find(b'ICCRGBG1012')
    if i < 0: return None, None, None
    # Sub-blocks after the application identifier.
    p, out = i + 11, b''
    while p < len(data) and data[p]:
        out += data[p + 1:p + 1 + data[p]]
        p += 1 + data[p]
    return out, None, None


def bmp(f):
    head = f.read(14 + 124)
    if struct.unpack('<I', head[14:18])[0] >= 124 and head[14 + 56:14 + 60] == b'DEBM':  # 'MBED', little-endian
        off, size = struct.unpack('<II', head[14 + 112:14 + 120])
        f.seek(14 + off)
        return f.read(size), None, None
    return None, None, None


def boxes(f, start, end):
    p = start
    while p + 8 <= end:
        f.seek(p)
        h = f.read(16)
        size, kind = struct.unpack('>I4s', h[:8])
        header = 8
        if size == 1: size, header = struct.unpack('>Q', h[8:16])[0], 16
        elif size == 0: size = end - p
        if size < header: return
        yield kind, p + header, p + size
        p += size


def heic(f):
    """The primary item's colour box (or its first tile's), and the EXIF item, from a HEIF file."""
    f.seek(0, 2)
    end = f.tell()
    meta = next(((s, e) for k, s, e in boxes(f, 0, end) if k == b'meta'), None)
    if meta is None: return None, None, 'no meta'
    f.seek(meta[0])
    b = f.read(meta[1] - meta[0])
    base = meta[0]

    def inner(s, e):
        p = s
        while p + 8 <= e:
            size, kind = struct.unpack('>I4s', b[p:p + 8])
            if size < 8: return
            yield kind, p + 8, p + size
            p += size

    pitm, props, ipma, dimg, items, locs = None, [], {}, {}, {}, {}
    for k, s, e in inner(4, len(b)):
        if k == b'pitm':
            pitm = struct.unpack('>H' if b[s] == 0 else '>I', b[s + 4:s + (6 if b[s] == 0 else 8)])[0]
        elif k == b'iinf':
            off = s + 4 + (2 if b[s] == 0 else 4)
            for k3, s3, e3 in inner(off, e):
                if k3 == b'infe' and b[s3] >= 2:
                    wide = b[s3] >= 3
                    iid = struct.unpack('>I' if wide else '>H', b[s3 + 4:s3 + (8 if wide else 6)])[0]
                    p = s3 + (10 if wide else 8)
                    items[iid] = b[p:p + 4]
        elif k == b'iref':
            wide = b[s] == 1
            for k3, s3, e3 in inner(s + 4, e):
                w = 4 if wide else 2
                fr = int.from_bytes(b[s3:s3 + w], 'big')
                n = struct.unpack('>H', b[s3 + w:s3 + w + 2])[0]
                to = [int.from_bytes(b[s3 + w + 2 + w * i:s3 + 2 * w + 2 + w * i], 'big') for i in range(n)]
                if k3 == b'dimg': dimg[fr] = to
        elif k == b'iprp':
            for k3, s3, e3 in inner(s, e):
                if k3 == b'ipco':
                    for k4, s4, e4 in inner(s3, e3):
                        props.append((k4, b[s4:e4]))
                elif k3 == b'ipma':
                    v = b[s3]
                    flags = struct.unpack('>I', b[s3:s3 + 4])[0] & 0xFFFFFF
                    n = struct.unpack('>I', b[s3 + 4:s3 + 8])[0]
                    p = s3 + 8
                    for _ in range(n):
                        if v < 1: iid = struct.unpack('>H', b[p:p + 2])[0]; p += 2
                        else: iid = struct.unpack('>I', b[p:p + 4])[0]; p += 4
                        c = b[p]; p += 1
                        assoc = []
                        for _ in range(c):
                            if flags & 1: assoc.append(struct.unpack('>H', b[p:p + 2])[0] & 0x7FFF); p += 2
                            else: assoc.append(b[p] & 0x7F); p += 1
                        ipma[iid] = assoc
        elif k == b'iloc':
            v = b[s]
            sizes = b[s + 4]; size2 = b[s + 5]
            off_size, len_size, base_size = sizes >> 4, sizes & 15, size2 >> 4
            idx_size = size2 & 15 if v in (1, 2) else 0
            p = s + 6
            n = struct.unpack('>H' if v < 2 else '>I', b[p:p + (2 if v < 2 else 4)])[0]; p += 2 if v < 2 else 4
            rd = lambda q, w: int.from_bytes(b[q:q + w], 'big') if w else 0
            for _ in range(n):
                iid = rd(p, 2 if v < 2 else 4); p += 2 if v < 2 else 4
                method = 0
                if v in (1, 2): method = b[p + 1] & 15; p += 2
                p += 2
                base_off = rd(p, base_size); p += base_size
                ext = struct.unpack('>H', b[p:p + 2])[0]; p += 2
                first = None
                for _ in range(ext):
                    p += idx_size
                    eo = rd(p, off_size); p += off_size
                    el = rd(p, len_size); p += len_size
                    if first is None: first = (base_off + eo, el, method)
                locs[iid] = first

    def colr(iid):
        for x in ipma.get(iid, []):
            if x and props[x - 1][0] == b'colr': return props[x - 1][1]
        return None

    box = colr(pitm)
    if box is None and pitm in dimg and dimg[pitm]: box = colr(dimg[pitm][0])
    icc, note = None, None
    if box is not None:
        if box[:4] == b'nclx':
            p_, t_, m_ = struct.unpack('>HHH', box[4:10])
            note = f'nclx {p_}/{t_}/{m_}'
        elif box[:4] in (b'prof', b'rICC'):
            icc = box[4:]
    exif = None
    exif_id = next((i for i, t in items.items() if t == b'Exif'), None)
    if exif_id in locs and locs[exif_id] and locs[exif_id][2] == 0:
        off, length, _ = locs[exif_id]
        f.seek(off)
        raw = f.read(min(length, 1 << 20))
        skip = struct.unpack('>I', raw[:4])[0] + 4
        exif = raw[skip:]
    return icc, exif, note


READERS = {'JPEG': jpeg, 'PNG': png, 'TIFF': tiff, 'WebP': webp, 'GIF': gif, 'BMP': bmp, 'HEIC': heic}


def describe(path):
    with open(path, 'rb') as f:
        head = f.read(64)
        fmt = signature(head)
        reader = READERS.get(fmt)
        if reader is None: return fmt, 'not read'
        try:
            icc, exif, note = reader(f)
        except (struct.error, IndexError, ValueError, zlib.error, OSError):
            return fmt, 'headers unreadable'
    if note and note.startswith('nclx'): return fmt, note
    if icc: return fmt, classify_icc(icc)
    space, index = exif_colour(exif) if exif else (None, None)
    if space == 0xFFFF and index == 'R03': return fmt, 'no ICC, Adobe RGB by EXIF (R03)'
    if note: return fmt, f'no ICC, {note}'
    if space == 0xFFFF: return fmt, 'no ICC, EXIF uncalibrated'
    if space == 1: return fmt, 'no ICC, EXIF sRGB'
    return fmt, 'no ICC, nothing said'


def main(folders):
    for folder in folders:
        table = collections.Counter()
        wrong_extension = collections.Counter()
        files = 0
        for root, dirs, names in os.walk(folder):
            dirs[:] = [d for d in dirs if d.lower() != REMOVED]
            for name in names:
                ext = os.path.splitext(name)[1].lower()
                if ext not in IMAGES: continue
                files += 1
                fmt, colour = describe(os.path.join(root, name))
                table[fmt, colour] += 1
                expected = {'.jpg': 'JPEG', '.jpeg': 'JPEG', '.png': 'PNG', '.gif': 'GIF', '.bmp': 'BMP', '.tif': 'TIFF',
                            '.tiff': 'TIFF', '.webp': 'WebP', '.heic': 'HEIC', '.heif': 'HEIC'}[ext]
                if expected != fmt: wrong_extension[f'{ext} holding {fmt}'] += 1
        print(f'## {len(folders) > 1 and folders.index(folder) + 1 or 1}: {files} pictures')
        by_format = collections.Counter()
        for (fmt, _), n in table.items(): by_format[fmt] += n
        for fmt, n in by_format.most_common():
            print(f'{fmt}\t{n}')
            for (f2, colour), m in sorted(table.items(), key=lambda kv: -kv[1]):
                if f2 == fmt: print(f'\t{colour}\t{m}')
        for k, n in wrong_extension.most_common(): print(f'extension: {k}\t{n}')


if __name__ == '__main__':
    main(sys.argv[1:])
