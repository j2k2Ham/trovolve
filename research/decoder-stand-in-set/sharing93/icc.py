"""Prints an ICC profile's header and tags from a JPEG's APP2 segments or a raw .icc."""
import struct, sys, hashlib
def jpeg_icc(b):
    i, parts = 2, {}
    while i < len(b) - 4 and b[i] == 0xFF:
        m = b[i+1]; n = struct.unpack('>H', b[i+2:i+4])[0]
        seg = b[i+4:i+2+n]
        if m == 0xE2 and seg.startswith(b'ICC_PROFILE\0'):
            parts[seg[12]] = seg[14:]
        if m == 0xDA: break
        i += 2 + n
    return b''.join(parts[k] for k in sorted(parts))
def show(p):
    b = open(p, 'rb').read()
    icc = jpeg_icc(b) if b[:2] == b'\xff\xd8' else b
    if not icc: print(p, 'no ICC'); return
    ver = icc[8:12].hex(); cls = icc[12:16]; cs = icc[16:20]; pcs = icc[20:24]; intent = struct.unpack('>I', icc[64:68])[0]
    n = struct.unpack('>I', icc[128:132])[0]
    tags = []
    for k in range(n):
        sig, off, size = struct.unpack('>4sII', icc[132+12*k:144+12*k])
        typ = icc[off:off+4]
        extra = ''
        if typ in (b'mAB ', b'mBA '):
            ni, no = icc[off+8], icc[off+9]
            offs = struct.unpack('>5I', icc[off+12:off+32])
            clut = offs[3]
            grid = list(icc[off+clut:off+clut+ni]) if clut else []
            extra = f' in{ni} out{no} B,mat,M,CLUT,A={offs} grid={grid} prec={icc[off+clut+16] if clut else "-"}'
        if sig == b'desc':
            extra = ' ' + repr(icc[off:off+size][:120])
        tags.append(f'{sig.decode()}->{typ.decode()}@{off}+{size}{extra}')
    print(p, len(icc), 'v'+ver, cls, cs, pcs, 'intent', intent, 'md5', hashlib.md5(icc).hexdigest()[:10])
    for t in tags: print('   ', t)
if __name__ == "__main__":
    for p in sys.argv[1:]: show(p)
