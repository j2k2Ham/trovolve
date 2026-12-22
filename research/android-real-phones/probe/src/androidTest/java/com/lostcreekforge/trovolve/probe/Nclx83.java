// nclx/make_nclx.py's rewrite (research/decoder-stand-in-set, issue #65) in Java, so that the 204 nclx twins are made on
// the phone rather than pushed to it: the HEIC byte for byte, but for the primary picture's colour box, its ICC profile
// replaced by an nclx box naming primaries, transfer and matrix (full range). The HEVC data is not touched; the meta box
// shrinks, so every item location pointing past the colour box moves back by the same amount. Measure83 checks every
// twin against NCLX-SHA256SUMS, so a twin made otherwise than the script makes it stops the run.
package com.lostcreekforge.trovolve.probe;

import java.io.ByteArrayOutputStream;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

final class Nclx83 {
    private Nclx83() { }

    // A box: its type, where it starts, where its body starts, where it ends (boxes() in the script).
    static final class Box {
        final String type; final int start, body, end;
        Box(String type, int start, int body, int end) { this.type = type; this.start = start; this.body = body; this.end = end; }
    }

    static List<Box> boxes(byte[] b, int s, int e) {
        List<Box> l = new ArrayList<>();
        while (s + 8 <= e) {
            long n = uint(b, s, 4);
            int h = 8;
            String t = new String(b, s + 4, 4, StandardCharsets.ISO_8859_1);
            if (n == 1) { n = uint(b, s + 8, 8); h = 16; }
            if (n == 0) n = e - s;
            l.add(new Box(t, s, s + h, (int) (s + n)));
            s += (int) n;
        }
        return l;
    }

    static Box first(List<Box> l, String type) {
        for (Box x : l) if (x.type.equals(type)) return x;
        throw new IllegalArgumentException("no " + type);
    }

    static long uint(byte[] b, int p, int size) {
        long v = 0;
        for (int i = 0; i < size; i++) v = (v << 8) | (b[p + i] & 255);
        return v;
    }

    static void put(byte[] b, int p, int size, long v) {
        for (int i = size - 1; i >= 0; i--) { b[p + i] = (byte) v; v >>= 8; }
    }

    static byte[] rewrite(byte[] data, int primaries, int transfer, int matrix) {
        byte[] b = data.clone();
        List<Box> top = boxes(b, 0, b.length);
        Box meta = first(top, "meta");
        int m0 = meta.start, mb = meta.body, me = meta.end;
        List<Box> sub = boxes(b, mb + 4, me);
        Box pitm = first(sub, "pitm");
        int v = b[pitm.body] & 255;
        long primary = uint(b, pitm.body + 4, v == 0 ? 2 : 4);
        Box iprp = first(sub, "iprp");
        List<Box> inIprp = boxes(b, iprp.body, iprp.end);
        Box ipco = first(inIprp, "ipco"), ipma = first(inIprp, "ipma");
        List<Box> props = boxes(b, ipco.body, ipco.end);
        // The primary's associated properties.
        v = b[ipma.body] & 255;
        long flags = uint(b, ipma.body + 1, 3);
        long n = uint(b, ipma.body + 4, 4);
        int p = ipma.body + 8;
        Map<Long, List<Integer>> assoc = new HashMap<>();
        for (long i = 0; i < n; i++) {
            long iid = uint(b, p, v < 1 ? 2 : 4); p += v < 1 ? 2 : 4;
            int c = b[p] & 255; p += 1;
            List<Integer> l = new ArrayList<>();
            for (int k = 0; k < c; k++) {
                if ((flags & 1) != 0) { l.add((int) (uint(b, p, 2) & 0x7fff)); p += 2; }
                else { l.add(b[p] & 0x7f); p += 1; }
            }
            assoc.put(iid, l);
        }
        List<Box> colr = new ArrayList<>();
        for (int i : assoc.get(primary)) {
            if (i == 0) continue;
            Box x = props.get(i - 1);
            String kind = new String(b, x.body, 4, StandardCharsets.ISO_8859_1);
            if (x.type.equals("colr") && (kind.equals("prof") || kind.equals("rICC"))) colr.add(x);
        }
        if (colr.size() != 1) throw new IllegalArgumentException("primary has no single ICC colour box");
        int c0 = colr.get(0).start, ce = colr.get(0).end;
        byte[] fresh = ByteBuffer.allocate(19).putInt(19).put("colr".getBytes(StandardCharsets.ISO_8859_1)).put("nclx".getBytes(StandardCharsets.ISO_8859_1))
            .putShort((short) primaries).putShort((short) transfer).putShort((short) matrix).put((byte) 0x80).array();
        int delta = (ce - c0) - fresh.length;
        // Every box enclosing the colour box shrinks by delta.
        for (int s : new int[] { ipco.start, iprp.start, m0 }) {
            long size = uint(b, s, 4);
            if (size == 1) throw new IllegalArgumentException("large box");
            put(b, s, 4, size - delta);
        }
        // Item locations in the file after the colour box move back by delta.
        Box iloc = first(sub, "iloc");
        p = iloc.body; v = b[p] & 255; p += 4;
        int os = (b[p] & 255) >> 4, ls = b[p] & 15, bs = (b[p + 1] & 255) >> 4, is = (v == 1 || v == 2) ? b[p + 1] & 15 : 0;
        p += 2;
        long count = uint(b, p, v < 2 ? 2 : 4); p += v < 2 ? 2 : 4;
        for (long i = 0; i < count; i++) {
            p += v < 2 ? 2 : 4;
            long method = 0;
            if (v == 1 || v == 2) { method = uint(b, p, 2) & 15; p += 2; }
            p += 2;
            int baseAt = p; long base = uint(b, p, bs); p += bs;
            long ext = uint(b, p, 2); p += 2;
            boolean movedBase = false;
            for (long e = 0; e < ext; e++) {
                p += is;
                int offAt = p; long off = uint(b, p, os); p += os;
                p += ls;
                if (method != 0) continue;
                if (bs != 0 && base > c0) {
                    if (!movedBase) { put(b, baseAt, bs, base - delta); movedBase = true; }
                } else if (base + off > c0) {
                    if (os == 0) throw new IllegalArgumentException("extent with no offset field");
                    put(b, offAt, os, off - delta);
                }
            }
        }
        ByteArrayOutputStream o = new ByteArrayOutputStream(b.length);
        o.write(b, 0, c0);
        o.write(fresh, 0, fresh.length);
        o.write(b, ce, b.length - ce);
        return o.toByteArray();
    }
}
