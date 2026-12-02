"""Make nclx twins of the stand-in set's HEIC (wayfinder #65).

Each twin is the HEIC byte for byte, but for the primary picture's colour box:
its ICC profile (Display P3) is replaced by an nclx box naming primaries,
transfer and matrix. The HEVC data is not touched; the meta box shrinks, so
every item location pointing past it is moved back by the same amount.

    python -I make_nclx.py <set>/originals <out>

writes, for each IMG_*.HEIC, <out>/<p>-<t>-<m>/<name> for each variant.
"""
import os, struct, sys, hashlib

VARIANTS = [(12, 1, 6), (12, 13, 6), (1, 13, 6)]


def boxes(b, s, e):
    while s + 8 <= e:
        n, t = struct.unpack('>I4s', b[s:s + 8]); h = 8
        if n == 1: n = struct.unpack('>Q', b[s + 8:s + 16])[0]; h = 16
        if n == 0: n = e - s
        yield t.decode('latin1'), s, s + h, s + n
        s += n


def uint(b, p, size):
    return int.from_bytes(b[p:p + size], 'big') if size else 0


def rewrite(data, nclx):
    b = bytearray(data)
    top = list(boxes(b, 0, len(b)))
    meta = next(x for x in top if x[0] == 'meta')
    _, m0, mb, me = meta
    sub = list(boxes(b, mb + 4, me))
    pitm = next(x for x in sub if x[0] == 'pitm')
    v = b[pitm[2]]
    primary = uint(b, pitm[2] + 4, 2 if v == 0 else 4)
    iprp = next(x for x in sub if x[0] == 'iprp')
    ipco = next(x for x in boxes(b, iprp[2], iprp[3]) if x[0] == 'ipco')
    ipma = next(x for x in boxes(b, iprp[2], iprp[3]) if x[0] == 'ipma')
    props = list(boxes(b, ipco[2], ipco[3]))
    # the primary's associated properties
    v = b[ipma[2]]; flags = uint(b, ipma[2] + 1, 3)
    n = uint(b, ipma[2] + 4, 4); p = ipma[2] + 8; assoc = {}
    for _ in range(n):
        iid = uint(b, p, 2 if v < 1 else 4); p += 2 if v < 1 else 4
        c = b[p]; p += 1; L = []
        for _ in range(c):
            if flags & 1: L.append(uint(b, p, 2) & 0x7fff); p += 2
            else: L.append(b[p] & 0x7f); p += 1
        assoc[iid] = L
    colr = [props[i - 1] for i in assoc[primary] if i and props[i - 1][0] == 'colr'
            and b[props[i - 1][2]:props[i - 1][2] + 4] in (b'prof', b'rICC')]
    if len(colr) != 1: raise ValueError('primary has no single ICC colour box')
    _, c0, cb, ce = colr[0]
    p_, t_, m_ = nclx
    new = struct.pack('>I4s4sHHHB', 19, b'colr', b'nclx', p_, t_, m_, 0x80)
    delta = (ce - c0) - len(new)
    # every box enclosing the colour box shrinks by delta
    for s in (ipco[1], iprp[1], m0):
        if struct.unpack('>I', b[s:s + 4])[0] == 1: raise ValueError('large box')
        struct.pack_into('>I', b, s, struct.unpack('>I', b[s:s + 4])[0] - delta)
    # item locations in the file after the colour box move back by delta
    iloc = next(x for x in sub if x[0] == 'iloc')
    p = iloc[2]; v = b[p]; p += 4
    os_, ls_ = b[p] >> 4, b[p] & 15; bs_, is_ = b[p + 1] >> 4, (b[p + 1] & 15 if v in (1, 2) else 0); p += 2
    count = uint(b, p, 2 if v < 2 else 4); p += 2 if v < 2 else 4
    for _ in range(count):
        p += 2 if v < 2 else 4
        method = 0
        if v in (1, 2): method = uint(b, p, 2) & 15; p += 2
        p += 2
        base_at = p; base = uint(b, p, bs_); p += bs_
        ext = uint(b, p, 2); p += 2
        moved_base = False
        for _ in range(ext):
            p += is_
            off_at = p; off = uint(b, p, os_); p += os_
            p += ls_
            if method != 0: continue
            if bs_ and base > c0:
                if not moved_base:
                    b[base_at:base_at + bs_] = (base - delta).to_bytes(bs_, 'big'); moved_base = True
            elif base + off > c0:
                if not os_: raise ValueError('extent with no offset field')
                b[off_at:off_at + os_] = (off - delta).to_bytes(os_, 'big')
    return bytes(b[:c0]) + new + bytes(b[ce:])


def main(src, out):
    sums = []
    for name in sorted(os.listdir(src)):
        if not (name.upper().endswith('.HEIC') and name.upper().startswith('IMG_')): continue
        data = open(os.path.join(src, name), 'rb').read()
        for nclx in VARIANTS:
            folder = '-'.join(map(str, nclx))
            os.makedirs(os.path.join(out, folder), exist_ok=True)
            made = rewrite(data, nclx)
            open(os.path.join(out, folder, name), 'wb').write(made)
            sums.append(f'{hashlib.sha256(made).hexdigest()}  {folder}/{name}')
    open(os.path.join(out, 'NCLX-SHA256SUMS'), 'w', newline='\n').write('\n'.join(sums) + '\n')
    print(len(sums), 'made')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
