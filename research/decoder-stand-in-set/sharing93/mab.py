"""Describes each mAB/mBA table's curves and matrix, and whether profiles differ per picture."""
import struct, sys, hashlib
sys.path.insert(0, sys.argv[1]); from icc import jpeg_icc
def curve(b, o):
    t = b[o:o+4]
    if t == b'curv':
        n = struct.unpack('>I', b[o+8:o+12])[0]
        return ('identity' if n == 0 else f'gamma {struct.unpack(">H", b[o+12:o+14])[0]/256:.2f}' if n == 1 else f'{n}-point'), 12 + 2*n + (2 if n % 2 else 0)
    if t == b'para':
        f = struct.unpack('>H', b[o+8:o+10])[0]; k = [1, 3, 4, 5, 7][f]
        g = [x/65536 for x in struct.unpack(f'>{k}i', b[o+12:o+12+4*k])]
        return f'para{f} ' + ' '.join(f'{x:.4f}' for x in g), 12 + 4*k
    return t.decode(), 0
def curves(b, o, n):
    out = []
    for _ in range(n):
        d, size = curve(b, o); out.append(d); o += (size + 3) & ~3
    return out
for p in sys.argv[2:]:
    icc = jpeg_icc(open(p, 'rb').read())
    n = struct.unpack('>I', icc[128:132])[0]
    seen = {}
    for k in range(n):
        sig, off, size = struct.unpack('>4sII', icc[132+12*k:144+12*k])
        if icc[off:off+4] in (b'mAB ', b'mBA ') and off not in seen:
            seen[off] = sig
            B, mat, M, C, A = struct.unpack('>5I', icc[off+12:off+32])
            m = [x/65536 for x in struct.unpack('>12i', icc[off+mat:off+mat+48])] if mat else []
            print(p.split('/')[-1], sig.decode(), icc[off:off+4].decode(), 'B', set(curves(icc, off+B, 3)), 'M', set(curves(icc, off+M, 3)) if M else '-', 'A', set(curves(icc, off+A, 3)) if A else '-')
            print('    matrix', ' '.join(f'{x:.4f}' for x in m[:9]))
    print('    md5 of the profile', hashlib.md5(icc).hexdigest()[:12])
