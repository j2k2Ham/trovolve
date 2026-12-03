"""Issue #74: rewrite each HEIC with some of its items taken out of the meta box, the HEVC data untouched.

    python -I strip_items.py <set>/originals <out>

writes, for each IMG_*.HEIC, three variants:
  <out>/notmap/originals/<name>  the ISO 21496-1 gain map item (`tmap`) and the entity group naming it removed;
                                  Apple's own gain map (an auxiliary image, urn:com:apple:photo:2020:aux:hdrgainmap) kept,
                                  as iOS 14-17 wrote it;
  <out>/nogain/originals/<name>  the `tmap` and Apple's gain map image, with its tiles and its XMP, removed;
  <out>/bare/originals/<name>    only the primary picture, its tiles, its thumbnail and its Exif kept, as in a panorama.
Removing an item drops its `infe`, its `iloc` entry, its `ipma` entry and the references from and to it; an entity group
naming a removed item is dropped, and once no `tmap` item is left the `tmap` brand in `ftyp` becomes `mif1`
(issue #74's first run found CrabbyAvif refusing a file with the brand and no item). Its bytes stay in `mdat`, unreferenced, and the primary picture's bytes are untouched:
every remaining item location that points past the meta box moves back by as much as the meta box shrank. Files with
nothing to remove (the panoramas) are written as they are.
"""
import hashlib, os, struct, sys


def boxes(b, s, e):
    while s + 8 <= e:
        n, t = struct.unpack('>I4s', b[s:s + 8]); h = 8
        if n == 1: n = struct.unpack('>Q', b[s + 8:s + 16])[0]; h = 16
        if n == 0: n = e - s
        yield t.decode('latin1'), s, s + h, s + n
        s += n


def uint(b, p, size):
    return int.from_bytes(b[p:p + size], 'big') if size else 0


def box(t, body):
    return struct.pack('>I4s', 8 + len(body), t.encode('latin1')) + body


class Heif:
    def __init__(self, b):
        self.b = b
        top = list(boxes(b, 0, len(b)))
        self.meta = next(x for x in top if x[0] == 'meta')
        if any(x[0] == 'mdat' and x[1] < self.meta[1] for x in top): raise ValueError('mdat before meta')
        self.sub = list(boxes(b, self.meta[2] + 4, self.meta[3]))
        self.by = {x[0]: x for x in self.sub}
        _, _, c, _ = self.by['pitm']
        self.primary = uint(b, c + 4, 2 if b[c] == 0 else 4)
        # items: id -> (type, infe bytes)
        _, _, c, e = self.by['iinf']; self.iinf_v = b[c]
        self.items = {}
        for t, s2, c2, e2 in boxes(b, c + 4 + (2 if self.iinf_v == 0 else 4), e):
            v2 = b[c2]; q = c2 + 4
            iid = uint(b, q, 2 if v2 < 3 else 4); q += (2 if v2 < 3 else 4) + 2
            self.items[iid] = (b[q:q + 4].decode('latin1'), b[s2:e2])
        # references: (type, from, [to])
        self.refs = []
        if 'iref' in self.by:
            _, _, c, e = self.by['iref']; self.iref_v = b[c]; w = 2 if self.iref_v == 0 else 4
            for t, s2, c2, e2 in boxes(b, c + 4, e):
                frm = uint(b, c2, w); n = uint(b, c2 + w, 2)
                self.refs.append((t, frm, [uint(b, c2 + w + 2 + i * w, w) for i in range(n)]))
        # properties: auxC types by property index, and each item's associations
        _, _, c, e = self.by['iprp']
        ip = {x[0]: x for x in boxes(b, c, e)}
        self.ipco = ip['ipco']; self.ipma = ip['ipma']
        aux = {}
        for i, (t, s2, c2, e2) in enumerate(boxes(b, self.ipco[2], self.ipco[3]), 1):
            if t == 'auxC': aux[i] = b[c2 + 4:e2].split(b'\0')[0].decode('latin1')
        _, _, c, e = self.ipma; v = b[c]; flags = uint(b, c + 1, 3); n = uint(b, c + 4, 4); p = c + 8
        self.ipma_entries = []  # (id, bytes)
        self.aux_of = {}
        for _ in range(n):
            start = p
            iid = uint(b, p, 2 if v < 1 else 4); p += 2 if v < 1 else 4
            k = b[p]; p += 1
            for _ in range(k):
                ix = (uint(b, p, 2) & 0x7fff) if flags & 1 else (b[p] & 0x7f); p += 2 if flags & 1 else 1
                if ix in aux: self.aux_of[iid] = aux[ix]
            self.ipma_entries.append((iid, b[start:p]))

    def children(self, iid, kind='dimg'):
        return [x for t, f, to in self.refs if t == kind and f == iid for x in to]

    def closure(self, removed):
        """Also removes what serves only removed items: a grid's tiles, and descriptions (cdsc) of removed items."""
        removed = set(removed)
        while True:
            more = set()
            for iid in removed:
                if self.items[iid][0] == 'grid': more.update(self.children(iid))
            for t, f, to in self.refs:
                if t in ('cdsc', 'auxl', 'thmb') and to and all(x in removed for x in to): more.add(f)
            kept_users = {x for t, f, to in self.refs if t == 'dimg' and f not in removed for x in to}
            more -= kept_users | {self.primary}
            if more <= removed: return removed
            removed |= more

    def without(self, removed):
        b = self.b
        if self.primary in removed: raise ValueError('primary removed')
        parts = []
        for t, s, c, e in self.sub:
            if t == 'iinf':
                kept = [raw for iid, (_, raw) in self.items.items() if iid not in removed]
                cnt = struct.pack('>H' if self.iinf_v == 0 else '>I', len(kept))
                parts.append((t, box(t, b[c:c + 4] + cnt + b''.join(kept))))
            elif t == 'iref':
                w = 2 if self.iref_v == 0 else 4; fmt = '>H' if w == 2 else '>I'
                body = b[c:c + 4]
                for rt, f, to in self.refs:
                    if f in removed: continue
                    to = [x for x in to if x not in removed]
                    if not to: continue
                    body += box(rt, struct.pack(fmt, f) + struct.pack('>H', len(to)) + b''.join(struct.pack(fmt, x) for x in to))
                parts.append((t, box(t, body)))
            elif t == 'iprp':
                body = b''
                for t2, s2, c2, e2 in boxes(b, c, e):
                    if t2 == 'ipma':
                        kept = [raw for iid, raw in self.ipma_entries if iid not in removed]
                        body += box('ipma', b[c2:c2 + 4] + struct.pack('>I', len(kept)) + b''.join(kept))
                    else:
                        body += b[s2:e2]
                parts.append((t, box(t, body)))
            elif t == 'grpl':
                body = b''
                for t2, s2, c2, e2 in boxes(b, c, e):
                    n = uint(b, c2 + 8, 4)
                    ids = [uint(b, c2 + 12 + 4 * i, 4) for i in range(n)]
                    if not any(x in removed for x in ids): body += b[s2:e2]
                if body: parts.append((t, box(t, body)))
            elif t == 'iloc':
                parts.append((t, None))
            else:
                parts.append((t, b[s:e]))
        # iloc: drop the removed entries, then move the remaining file offsets back by as much as meta shrank
        _, s, c, e = self.by['iloc']; v = b[c]; p = c + 4
        os_, ls_ = b[p] >> 4, b[p] & 15; bs_, is_ = b[p + 1] >> 4, (b[p + 1] & 15 if v in (1, 2) else 0); p += 2
        count = uint(b, p, 2 if v < 2 else 4); p += 2 if v < 2 else 4
        entries = []
        for _ in range(count):
            start = p
            iid = uint(b, p, 2 if v < 2 else 4); p += 2 if v < 2 else 4
            method = 0
            if v in (1, 2): method = uint(b, p, 2) & 15; p += 2
            p += 2
            base_at = p - start; p += bs_
            ext = uint(b, p, 2); p += 2
            offs = []
            for _ in range(ext):
                p += is_; offs.append(p - start); p += os_ + ls_
            entries.append((iid, method, base_at, offs, bytearray(b[start:p])))
        kept = [x for x in entries if x[0] not in removed]
        iloc_body = b[c:c + 6] + struct.pack('>H' if v < 2 else '>I', len(kept))
        iloc_len = 8 + len(iloc_body) + sum(len(x[4]) for x in kept)
        meta_body_len = 4 + sum(len(raw) if raw is not None else iloc_len for _, raw in parts)
        new_meta_len = 8 + meta_body_len
        old_meta_len = self.meta[3] - self.meta[1]
        if self.meta[2] - self.meta[1] != 8: raise ValueError('large meta box')
        delta = old_meta_len - new_meta_len
        meta_end = self.meta[3]
        for iid, method, base_at, offs, raw in kept:
            if method != 0: continue
            base = uint(raw, base_at, bs_)
            if bs_ and base >= meta_end:
                raw[base_at:base_at + bs_] = (base - delta).to_bytes(bs_, 'big')
                continue
            for o in offs:
                if not os_: raise ValueError('extent with no offset field')
                off = uint(raw, o, os_)
                if base + off >= meta_end: raw[o:o + os_] = (off - delta).to_bytes(os_, 'big')
                elif base + off >= self.meta[1]: raise ValueError('extent inside meta')
        iloc = box('iloc', iloc_body + b''.join(x[4] for x in kept))
        assert len(iloc) == iloc_len
        meta = box('meta', b[self.meta[2]:self.meta[2] + 4] + b''.join(raw if raw is not None else iloc for _, raw in parts))
        assert len(meta) == new_meta_len
        head = bytearray(b[:self.meta[1]])
        if not any(t == 'tmap' for i, (t, _) in self.items.items() if i not in removed):
            # A file whose brands still name 'tmap' promises a tone-map item; CrabbyAvif refuses one that has none.
            # The brand is overwritten in place with 'mif1', so that nothing moves.
            ftyp = next(x for x in boxes(head, 0, len(head)) if x[0] == 'ftyp')
            for p in range(ftyp[2] + 8, ftyp[3], 4):
                if head[p:p + 4] == b'tmap': head[p:p + 4] = b'mif1'
        return bytes(head) + meta + b[self.meta[3]:]


def variants(h):
    tmap = {i for i, (t, _) in h.items.items() if t == 'tmap'}
    gain = {i for i, a in h.aux_of.items() if a.endswith(':hdrgainmap')}
    keep = {h.primary} | set(h.children(h.primary))
    for t, f, to in h.refs:
        if t == 'thmb' and h.primary in to: keep |= {f} | set(h.children(f))
        if t == 'cdsc' and h.primary in to and h.items[f][0] == 'Exif': keep.add(f)
    return {
        'notmap': h.closure(tmap),
        'nogain': h.closure(tmap | gain),
        'bare': set(h.items) - keep,
    }


def main(src, out):
    sums = []
    for name in sorted(os.listdir(src)):
        if not (name.upper().endswith('.HEIC') and name.upper().startswith('IMG_')): continue
        data = open(os.path.join(src, name), 'rb').read()
        h = Heif(data)
        for v, removed in variants(h).items():
            made = h.without(removed) if removed else data
            folder = os.path.join(out, v, 'originals')
            os.makedirs(folder, exist_ok=True)
            open(os.path.join(folder, name), 'wb').write(made)
            sums.append(f'{hashlib.sha256(made).hexdigest()}  {v}/originals/{name}')
            print(v, name, len(removed), 'items removed', len(data) - len(made), 'bytes less')
    open(os.path.join(out, 'STRIPPED-SHA256SUMS'), 'w', newline='\n').write('\n'.join(sums) + '\n')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
