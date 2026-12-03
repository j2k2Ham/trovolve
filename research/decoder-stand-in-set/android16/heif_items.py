"""Issue #74: the items of a HEIC's meta box, their types, references and properties, and the top-level boxes.

    python -I heif_items.py <file.HEIC> ...
"""
import struct, sys


def boxes(b, s, e):
    while s + 8 <= e:
        n, t = struct.unpack('>I4s', b[s:s + 8]); h = 8
        if n == 1: n = struct.unpack('>Q', b[s + 8:s + 16])[0]; h = 16
        if n == 0: n = e - s
        yield t.decode('latin1'), s, s + h, s + n
        s += n


def uint(b, p, size):
    return int.from_bytes(b[p:p + size], 'big') if size else 0


def parse(b):
    top = list(boxes(b, 0, len(b)))
    meta = next(x for x in top if x[0] == 'meta')
    sub = {x[0]: x for x in boxes(b, meta[2] + 4, meta[3])}
    info = {'top': [(t, e - s) for t, s, _, e in top], 'meta': [(t, e - s) for t, (_, s, _, e) in sub.items()]}
    # items
    _, s, c, e = sub['iinf']; v = b[c]; p = c + 4 + (2 if v == 0 else 4)
    items = {}
    for t, s2, c2, e2 in boxes(b, p, e):
        v2 = b[c2]; q = c2 + 4
        iid = uint(b, q, 2 if v2 < 3 else 4); q += 2 if v2 < 3 else 4
        q += 2
        typ = b[q:q + 4].decode('latin1'); q += 4
        nm = b[q:e2].split(b'\0')[0].decode('latin1', 'replace')
        flags = uint(b, c2 + 1, 3)
        items[iid] = {'type': typ, 'hidden': flags & 1, 'name': nm}
    # references
    refs = []
    if 'iref' in sub:
        _, s, c, e = sub['iref']; v = b[c]; w = 2 if v == 0 else 4
        for t, s2, c2, e2 in boxes(b, c + 4, e):
            q = c2; frm = uint(b, q, w); q += w; n = uint(b, q, 2); q += 2
            to = [uint(b, q + i * w, w) for i in range(n)]
            refs.append((t, frm, to))
    # properties
    _, s, c, e = sub['iprp']
    ip = {x[0]: x for x in boxes(b, c, e)}
    props = []
    for t, s2, c2, e2 in boxes(b, ip['ipco'][2], ip['ipco'][3]):
        d = t
        if t == 'colr': d += ' ' + b[c2:c2 + 4].decode('latin1')
        if t == 'auxC': d += ' ' + b[c2 + 4:e2].split(b'\0')[0].decode('latin1')
        if t == 'ispe': d += ' %dx%d' % (uint(b, c2 + 4, 4), uint(b, c2 + 8, 4))
        props.append(d)
    _, s, c, e = ip['ipma']; v = b[c]; flags = uint(b, c + 1, 3); n = uint(b, c + 4, 4); p = c + 8
    for _ in range(n):
        iid = uint(b, p, 2 if v < 1 else 4); p += 2 if v < 1 else 4
        k = b[p]; p += 1; L = []
        for _ in range(k):
            if flags & 1: L.append(uint(b, p, 2) & 0x7fff); p += 2
            else: L.append(b[p] & 0x7f); p += 1
        if iid in items: items[iid]['props'] = [props[i - 1] for i in L if i]
    groups = []
    if 'grpl' in sub:
        for t, s2, c2, e2 in boxes(b, sub['grpl'][2], sub['grpl'][3]):
            q = c2 + 4; gid = uint(b, q, 4); n = uint(b, q + 4, 4)
            groups.append((t, gid, [uint(b, q + 8 + 4 * i, 4) for i in range(n)]))
    primary = uint(b, sub['pitm'][2] + 4, 2 if b[sub['pitm'][2]] == 0 else 4)
    return info, primary, items, refs, groups


if __name__ == '__main__':
    for path in sys.argv[1:]:
        b = open(path, 'rb').read()
        info, primary, items, refs, groups = parse(b)
        print('==', path.split('/')[-1], info, 'primary', primary)
        kinds = {}
        for iid, it in items.items():
            props = [p for p in it.get('props', []) if not p.startswith(('hvcC', 'irot', 'pixi'))]
            key = (it['type'], it['hidden'], tuple(p for p in props if not p.startswith('ispe')))
            kinds.setdefault(key, []).append(iid)
        for (t, h, props), ids in kinds.items():
            print(f'  {len(ids)} x {t}{" hidden" if h else ""} {list(props)} ids {ids[:3]}{"..." if len(ids) > 3 else ""}')
        for t, f, to in refs:
            if items[f]['type'] != 'hvc1' or t != 'dimg':
                print('  ref', t, f, items[f]['type'], '->', to[:4], len(to))
        print('  groups', groups)
