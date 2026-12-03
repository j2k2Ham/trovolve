"""Issue #74: checks that every item a stripped HEIC keeps points at the very bytes it did in the original.

    python -I check_items.py <set>/originals <stripped folder>
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from strip_items import Heif, boxes, uint


def extents(h):
    b = h.b
    _, s, c, e = h.by['iloc']; v = b[c]; p = c + 4
    os_, ls_ = b[p] >> 4, b[p] & 15; bs_, is_ = b[p + 1] >> 4, (b[p + 1] & 15 if v in (1, 2) else 0); p += 2
    count = uint(b, p, 2 if v < 2 else 4); p += 2 if v < 2 else 4
    idat = h.by.get('idat')
    out = {}
    for _ in range(count):
        iid = uint(b, p, 2 if v < 2 else 4); p += 2 if v < 2 else 4
        method = 0
        if v in (1, 2): method = uint(b, p, 2) & 15; p += 2
        p += 2
        base = uint(b, p, bs_); p += bs_
        ext = uint(b, p, 2); p += 2
        data = b''
        for _ in range(ext):
            p += is_; off = uint(b, p, os_); p += os_; ln = uint(b, p, ls_); p += ls_
            start = base + off + (idat[2] if method == 1 else 0)
            data += b[start:start + ln]
        out[iid] = data
    return out


if __name__ == '__main__':
    src, stripped = sys.argv[1], sys.argv[2]
    bad = checked = 0
    for v in sorted(os.listdir(stripped)):
        folder = os.path.join(stripped, v, 'originals')
        if not os.path.isdir(folder): continue
        for name in sorted(os.listdir(folder)):
            a = extents(Heif(open(os.path.join(src, name), 'rb').read()))
            hb = Heif(open(os.path.join(folder, name), 'rb').read())
            b = extents(hb)
            for iid, data in b.items():
                checked += 1
                if a[iid] != data or not data: bad += 1; print('DIFFERENT', v, name, iid)
            if hb.primary not in b: bad += 1; print('NO PRIMARY', v, name)
    print(f'{checked} items checked, {bad} different')
    sys.exit(1 if bad else 0)
