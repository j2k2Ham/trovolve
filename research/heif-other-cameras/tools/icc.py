"""Print the ICC profile in a HEIF file's first colr prof box: header size against the box, version, class, tags, colorants and curve."""
import sys, struct
for path in sys.argv[1:]:
    b = open(path, 'rb').read()
    i = b.find(b'colrprof')
    if i < 0: print(path, 'no prof'); continue
    boxlen = struct.unpack('>I', b[i-4:i])[0] - 12
    icc = b[i+8:i+8+boxlen]
    hdr = struct.unpack('>I', icc[:4])[0]
    n = struct.unpack('>I', icc[128:132])[0]
    tags = [(icc[132+12*k:136+12*k].decode('latin1'), *struct.unpack('>II', icc[136+12*k:144+12*k])) for k in range(n)]
    print(path.split('/')[-1], 'box ICC bytes', boxlen, 'header size', hdr, 'version', icc[8], 'class', icc[12:16], 'space', icc[16:20], 'pcs', icc[20:24])
    print('  tags', [(t, o, l) for t, o, l in tags])
    for t, o, l in tags:
        if t in ('rXYZ','gXYZ','bXYZ','wtpt'):
            x, y, z = [v / 65536 for v in struct.unpack('>iii', icc[o+8:o+20])]
            print('  ', t, round(x, 4), round(y, 4), round(z, 4))
        if t == 'rTRC':
            print('   rTRC type', icc[o:o+4], 'len', l, 'params', icc[o+8:o+12].hex(), [round(v/65536,5) for v in struct.unpack('>%di' % ((l-12)//4), icc[o+12:o+12+((l-12)//4)*4])] if icc[o:o+4]==b'para' else '')
