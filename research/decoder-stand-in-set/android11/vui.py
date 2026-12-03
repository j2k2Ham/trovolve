# Issue #73: what the HEVC stream of a HEIC's first tile says of its colour (the SPS's VUI): video_full_range_flag,
# colour_primaries, transfer_characteristics and matrix_coeffs, beside the HEIF's own colr box.
# Usage: python3 -I vui.py <file.HEIC>...
import struct, sys


def boxes(b, start, end):
    at = start
    while at + 8 <= end:
        size, kind = struct.unpack(">I4s", b[at:at + 8])
        body = at + 8
        if size == 1:
            size = struct.unpack(">Q", b[at + 8:at + 16])[0]
            body += 8
        elif size == 0:
            size = end - at
        yield kind.decode("latin1"), body, at + size
        at += size


class Bits:
    def __init__(self, data):
        # Emulation prevention bytes (00 00 03) removed.
        out, zeros = bytearray(), 0
        for x in data:
            if zeros >= 2 and x == 3:
                zeros = 0
                continue
            out.append(x)
            zeros = zeros + 1 if x == 0 else 0
        self.d, self.p = bytes(out), 0

    def u(self, n):
        v = 0
        for _ in range(n):
            v = (v << 1) | ((self.d[self.p >> 3] >> (7 - (self.p & 7))) & 1)
            self.p += 1
        return v

    def ue(self):
        z = 0
        while self.u(1) == 0:
            z += 1
        return (1 << z) - 1 + self.u(z)

    def se(self):
        k = self.ue()
        return (k + 1) // 2 if k & 1 else -(k // 2)


def profile_tier_level(r, max_sub_layers_minus1):
    r.u(2 + 1 + 5 + 32 + 4 + 43 + 1 + 8)
    present = [(r.u(1), r.u(1)) for _ in range(max_sub_layers_minus1)]
    if max_sub_layers_minus1 > 0:
        for _ in range(max_sub_layers_minus1, 8):
            r.u(2)
    for p, l in present:
        if p:
            r.u(88)
        if l:
            r.u(8)


def scaling_list(r):
    for size in range(4):
        for m in range(0, 6, 3 if size == 3 else 1):
            if not r.u(1):
                r.ue()
            else:
                n = min(64, 1 << (4 + (size << 1)))
                if size > 1:
                    r.se()
                for _ in range(n):
                    r.se()


def sps_vui(nal):
    r = Bits(nal[2:])  # past the two-byte NAL header
    r.u(4)
    msl = r.u(3)
    r.u(1)
    profile_tier_level(r, msl)
    r.ue()
    chroma = r.ue()
    if chroma == 3:
        r.u(1)
    w, h = r.ue(), r.ue()
    if r.u(1):
        r.ue(); r.ue(); r.ue(); r.ue()
    bd_l, bd_c = r.ue() + 8, r.ue() + 8
    log2_poc = r.ue() + 4
    ordering = r.u(1)
    for _ in range(0 if ordering else msl, msl + 1):
        r.ue(); r.ue(); r.ue()
    r.ue(); r.ue(); r.ue(); r.ue(); r.ue(); r.ue()
    if r.u(1) and r.u(1):
        scaling_list(r)
    r.u(1); r.u(1)
    if r.u(1):
        r.u(4); r.u(4); r.ue(); r.ue(); r.u(1)
    n_sets = r.ue()
    if n_sets:
        return dict(width=w, height=h, chroma=chroma, bits=bd_l, note="short-term ref sets present: VUI not parsed")
    if r.u(1):
        n = r.ue()
        for _ in range(n):
            r.u(log2_poc); r.u(1)
    r.u(1); r.u(1)
    if not r.u(1):
        return dict(width=w, height=h, chroma=chroma, bits=bd_l, vui=None)
    if r.u(1):
        idc = r.u(8)
        if idc == 255:
            r.u(32)
    if r.u(1):
        r.u(1)
    out = dict(width=w, height=h, chroma=chroma, bits=bd_l)
    if r.u(1):
        out["video_format"] = r.u(3)
        out["full_range"] = r.u(1)
        if r.u(1):
            out["primaries"], out["transfer"], out["matrix"] = r.u(8), r.u(8), r.u(8)
    else:
        out["full_range"] = "absent (limited)"
    if r.u(1):
        out["chroma_loc"] = (r.ue(), r.ue())
    return out


def first_sps(b):
    meta = next(x for x in boxes(b, 0, len(b)) if x[0] == "meta")
    iprp = next(x for x in boxes(b, meta[1] + 4, meta[2]) if x[0] == "iprp")
    ipco = next(x for x in boxes(b, iprp[1], iprp[2]) if x[0] == "ipco")
    colr = [b[body:body + 4].decode("latin1") + (" %d/%d/%d full %d" % (struct.unpack(">HHH", b[body + 4:body + 10]) + (b[body + 10] >> 7,))
            if b[body:body + 4] == b"nclx" else "") for k, body, end in boxes(b, ipco[1], ipco[2]) if k == "colr"]
    for kind, body, end in boxes(b, ipco[1], ipco[2]):
        if kind != "hvcC":
            continue
        p = body + 22
        for _ in range(b[body + 22 - 0]):
            pass
        arrays = b[p]
        p += 1
        for _ in range(arrays):
            t = b[p] & 0x3F
            n = struct.unpack(">H", b[p + 1:p + 3])[0]
            p += 3
            for _ in range(n):
                ln = struct.unpack(">H", b[p:p + 2])[0]
                if t == 33:
                    return sps_vui(b[p + 2:p + 2 + ln]), colr
                p += 2 + ln
    return None, colr


for path in sys.argv[1:]:
    data = open(path, "rb").read()
    vui, colr = first_sps(data)
    print(path.replace("\\", "/").split("/")[-1], "| colr:", ", ".join(colr), "| SPS:", vui)
