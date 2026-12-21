"""Read the colour signalling in an HEVC SPS's VUI (video_full_range_flag, colour description)."""
class BR:
    def __init__(s, b): s.b = b; s.p = 0
    def u(s, n):
        v = 0
        for _ in range(n):
            v = (v << 1) | ((s.b[s.p >> 3] >> (7 - (s.p & 7))) & 1); s.p += 1
        return v
    def ue(s):
        z = 0
        while s.u(1) == 0: z += 1
        return (1 << z) - 1 + s.u(z)

def rbsp(nal):
    out = bytearray(); z = 0
    for x in nal[2:]:
        if z >= 2 and x == 3: z = 0; continue
        out.append(x); z = z + 1 if x == 0 else 0
    return bytes(out)

def sps_colour(hvcc):
    d = hvcc; p = 22; n = d[p]; p += 1
    for _ in range(n):
        t = d[p] & 0x3f; c = int.from_bytes(d[p+1:p+3], 'big'); p += 3
        for _ in range(c):
            l = int.from_bytes(d[p:p+2], 'big'); nal = d[p+2:p+2+l]; p += 2 + l
            if t == 33: return parse(rbsp(nal))
    return 'no SPS'

def parse(b):
    r = BR(b)
    r.u(4); msl = r.u(3); r.u(1)
    r.u(96)
    if msl > 0:
        flags = [(r.u(1), r.u(1)) for _ in range(msl)]
        for _ in range(msl, 8): r.u(2)
        for pf, lf in flags:
            if pf: r.u(88)
            if lf: r.u(8)
    r.ue(); cf = r.ue()
    if cf == 3: r.u(1)
    r.ue(); r.ue()
    if r.u(1): [r.ue() for _ in range(4)]
    r.ue(); r.ue(); r.ue()
    sub = r.u(1)
    for _ in range(0 if sub else msl, msl + 1): r.ue(); r.ue(); r.ue()
    for _ in range(6): r.ue()
    if r.u(1):
        if r.u(1):
            for size in range(4):
                for m in range(0, 6, 3 if size == 3 else 1):
                    if not r.u(1): r.ue()
                    else:
                        if size > 1: r.ue()
                        for _ in range(min(64, 1 << (4 + (size << 1)))): r.ue()
    r.u(1); r.u(1)
    if r.u(1): r.u(4); r.u(4); r.ue(); r.ue(); r.u(1)
    nst = r.ue(); nd = []
    for i in range(nst):
        if i and r.u(1):
            if i == nst: r.ue()
            r.u(1); r.ue(); k = 0
            for j in range(nd[i - 1] + 1):
                used = r.u(1)
                if used or r.u(1): k += 1
            nd.append(k)
        else:
            a = r.ue(); b2 = r.ue()
            for _ in range(a + b2): r.ue(); r.u(1)
            nd.append(a + b2)
    if r.u(1): return 'long-term refs (not parsed)'
    r.u(1); r.u(1)
    if not r.u(1): return 'no VUI'
    if r.u(1):
        if r.u(8) == 255: r.u(32)
    if r.u(1): r.u(1)
    if not r.u(1): return 'VUI without video signal type'
    r.u(3); fr = r.u(1)
    if r.u(1): return 'sps nclx %d/%d/%d full=%d' % (r.u(8), r.u(8), r.u(8), fr)
    return 'sps full=%d, no colour description' % fr
