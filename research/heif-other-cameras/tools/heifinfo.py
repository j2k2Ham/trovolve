"""Print the structure of a HEIF file that matters to a decoder: brands, items,
references, properties per item, grid layout, colour boxes, hvcC, Exif make/model."""
import struct, sys, json, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sps import sps_colour

def boxes(buf, start, end):
    p = start
    while p + 8 <= end:
        size, typ = struct.unpack('>I4s', buf[p:p+8])
        hdr = 8
        if size == 1:
            size = struct.unpack('>Q', buf[p+8:p+16])[0]; hdr = 16
        elif size == 0:
            size = end - p
        if size < hdr: break
        yield typ.decode('latin1'), p, p + hdr, p + size
        p += size

def child(buf, s, e, name, full=False):
    off = 0
    for t, bp, cs, ce in boxes(buf, s + off, e):
        if t == name: return cs, ce
    return None

def u(buf, p, n):
    return int.from_bytes(buf[p:p+n], 'big')

def icc_desc(icc):
    try:
        n = u(icc, 128, 4)
        for i in range(n):
            sig, off, ln = struct.unpack('>4sII', icc[132+12*i:144+12*i])
            if sig == b'desc':
                t = icc[off:off+4]
                if t == b'desc':
                    l = u(icc, off+8, 4); return icc[off+12:off+12+l].rstrip(b'\0').decode('latin1')
                if t == b'mluc':
                    rec = u(icc, off+8, 4); l = u(icc, off+20, 4); o = u(icc, off+24, 4)
                    return icc[off+o:off+o+l].decode('utf-16-be')
    except Exception as ex:
        return 'unreadable desc: %r' % ex
    return '?'

def prop(buf, t, cs, ce):
    d = buf[cs:ce]
    if t == 'ispe': return 'ispe %dx%d' % (u(d, 4, 4), u(d, 8, 4))
    if t == 'irot': return 'irot %d' % ((d[0] & 3) * 90)
    if t == 'imir': return 'imir axis=%d' % (d[0] & 1)
    if t == 'clap':
        v = struct.unpack('>8i', d[:32])
        return 'clap w=%d/%d h=%d/%d hoff=%d/%d voff=%d/%d' % v
    if t == 'pixi':
        n = d[4]; return 'pixi ' + ','.join(str(x) for x in d[5:5+n])
    if t == 'colr':
        k = d[:4].decode('latin1')
        if k == 'nclx':
            pr, tr, mx = struct.unpack('>HHH', d[4:10]); fr = d[10] >> 7
            return 'colr nclx %d/%d/%d full=%d' % (pr, tr, mx, fr)
        return 'colr %s %d bytes "%s"' % (k, len(d) - 4, icc_desc(d[4:]))
    if t == 'hvcC':
        prof = d[1] & 0x1f; chroma = d[16] & 3; bl = (d[17] & 7) + 8; bc = (d[18] & 7) + 8
        return 'hvcC profile=%d chroma=%s bits=%d/%d [%s]' % (prof, {0:'4:0:0',1:'4:2:0',2:'4:2:2',3:'4:4:4'}[chroma], bl, bc, sps_colour(d))
    if t == 'av1C': return 'av1C'
    if t == 'auxC': return 'auxC ' + d[4:].split(b'\0')[0].decode('latin1')
    if t == 'lsel': return 'lsel'
    return t

def main(path):
    buf = open(path, 'rb').read()
    out = {'file': path.split('/')[-1]}
    for t, bp, cs, ce in boxes(buf, 0, len(buf)):
        if t == 'ftyp':
            out['brands'] = [buf[cs:cs+4].decode('latin1')] + [buf[i:i+4].decode('latin1') for i in range(cs+8, ce, 4)]
        if t == 'meta':
            meta = (cs + 4, ce)
    ms, me = meta
    pitm = child(buf, ms, me, 'pitm', True)
    out['primary'] = u(buf, pitm[0] + 4, 2) if buf[pitm[0]] == 0 else u(buf, pitm[0] + 4, 4)
    # items
    items = {}
    iinf = child(buf, ms, me, 'iinf', True)
    ver = buf[iinf[0]]
    for t, bp, cs, ce in boxes(buf, iinf[0] + 4 + (2 if ver == 0 else 4), iinf[1]):
        v = buf[cs]
        if v >= 2:
            p = cs + 4
            iid = u(buf, p, 2 if v == 2 else 4); p += 2 if v == 2 else 4
            p += 2
            ityp = buf[p:p+4].decode('latin1'); p += 4
            name = buf[p:buf.index(b'\0', p)].decode('latin1', 'replace')
            items[iid] = {'type': ityp, 'name': name, 'props': [], 'refs': []}
    # iloc
    iloc = child(buf, ms, me, 'iloc', True)
    p = iloc[0]; v = buf[p]; p += 4
    os_, ls = buf[p] >> 4, buf[p] & 15; bos = buf[p+1] >> 4; isz = (buf[p+1] & 15) if v in (1, 2) else 0; p += 2
    n = u(buf, p, 2 if v < 2 else 4); p += 2 if v < 2 else 4
    locs = {}
    for _ in range(n):
        iid = u(buf, p, 2 if v < 2 else 4); p += 2 if v < 2 else 4
        cm = 0
        if v in (1, 2): cm = buf[p+1] & 15; p += 2
        p += 2
        base = u(buf, p, bos); p += bos
        ec = u(buf, p, 2); p += 2
        ext = []
        for _ in range(ec):
            if isz: p += isz
            eo = u(buf, p, os_); p += os_
            el = u(buf, p, ls); p += ls
            ext.append((base + eo, el))
        locs[iid] = (cm, ext)
    idat = child(buf, ms, me, 'idat')
    def data(iid):
        cm, ext = locs[iid]
        b = b''
        for o, l in ext:
            if cm == 1: b += buf[idat[0] + o: idat[0] + o + l]
            else: b += buf[o:o+l]
        return b
    # iref
    iref = child(buf, ms, me, 'iref', True)
    if iref:
        rv = buf[iref[0]]; w = 2 if rv == 0 else 4
        for t, bp, cs, ce in boxes(buf, iref[0] + 4, iref[1]):
            fr = u(buf, cs, w); c = u(buf, cs + w, 2)
            tos = [u(buf, cs + w + 2 + i*w, w) for i in range(c)]
            if fr in items: items[fr]['refs'].append('%s->%s' % (t, tos[:4] + (['...%d' % len(tos)] if len(tos) > 4 else [])))
    # properties
    iprp = child(buf, ms, me, 'iprp')
    ipco = child(buf, iprp[0], iprp[1], 'ipco')
    plist = [prop(buf, t, cs, ce) for t, bp, cs, ce in boxes(buf, ipco[0], ipco[1])]
    ipma = child(buf, iprp[0], iprp[1], 'ipma')
    p = ipma[0]; v = buf[p]; fl = u(buf, p+1, 3); p += 4
    n = u(buf, p, 4); p += 4
    for _ in range(n):
        iid = u(buf, p, 2 if v < 1 else 4); p += 2 if v < 1 else 4
        c = buf[p]; p += 1
        for _ in range(c):
            if fl & 1: idx = u(buf, p, 2) & 0x7fff; p += 2
            else: idx = buf[p] & 0x7f; p += 1
            if iid in items and idx: items[iid]['props'].append(plist[idx-1])
    # summarise
    prim = items[out['primary']]
    out['primary_item'] = dict(prim)
    if prim['type'] == 'grid':
        g = data(out['primary'])
        big = g[1] & 1
        rows, cols = g[2] + 1, g[3] + 1
        W = u(g, 4, 4 if big else 2); H = u(g, 4 + (4 if big else 2), 4 if big else 2)
        out['grid'] = '%d rows x %d cols -> %dx%d' % (rows, cols, W, H)
        tiles = [r for r in prim['refs'] if r.startswith('dimg')]
        out['tile_refs'] = tiles
        # first tile's properties
        import re
        m = re.search(r"\[(\d+)", tiles[0]) if tiles else None
        if m: out['tile_props'] = items[int(m.group(1))]['props']; out['tile_type'] = items[int(m.group(1))]['type']
    types = {}
    for i, it in items.items(): types[it['type']] = types.get(it['type'], 0) + 1
    out['item_types'] = types
    # other non-tile items with props of interest
    out['other_items'] = []
    for i, it in items.items():
        if i == out['primary']: continue
        if it['type'] in ('hvc1', 'av01', 'jpeg') and any(r.startswith('thmb') or r.startswith('auxl') for r in it['refs']):
            out['other_items'].append({'id': i, 'type': it['type'], 'refs': it['refs'], 'props': it['props']})
        elif it['type'] in ('tmap', 'grid', 'iden', 'iovl', 'mime', 'uri '):
            out['other_items'].append({'id': i, 'type': it['type'], 'name': it['name'], 'refs': it['refs'], 'props': it['props']})
    # exif make/model
    for i, it in items.items():
        if it['type'] == 'Exif':
            e = data(i); off = u(e, 0, 4); t = e[4+off:]
            bo = '>' if t[:2] == b'MM' else '<'
            ifd = struct.unpack(bo + 'I', t[4:8])[0]
            cnt = struct.unpack(bo + 'H', t[ifd:ifd+2])[0]
            for k in range(cnt):
                tag, typ, c, val = struct.unpack(bo + 'HHII', t[ifd+2+12*k: ifd+14+12*k])
                if tag in (0x10f, 0x110, 0x131):
                    s = t[val:val+c] if c > 4 else t[ifd+10+12*k: ifd+10+12*k+c]
                    out[{0x10f:'make',0x110:'model',0x131:'software'}[tag]] = s.rstrip(b'\0').decode('latin1')
            break
    print(json.dumps(out, indent=1))

if __name__ == '__main__':
    for a in sys.argv[1:]:
        try: main(a)
        except Exception as ex: print(a, 'ERROR', repr(ex))
