// Issue #161: a HEIF's decoded YCbCr made into 8-bit sRGB as ADR 0003's reader would, at whatever depth the HEVC decoder
// hands the samples back (8 or 10 bits), in plain Java with nothing of Android's, so that the workflow can check it on the
// runner against issue #92's Python (curves92.py) before any phone runs it.
//
//   - The matrix and range are the colour box's (nclx), else the stream's as the decoder reports them, else BT.601 full,
//     as ADR 0003's reader has it. Each chroma sample is repeated over its block, as libheif does.
//   - Standard range: primaries 12 are Display P3 with the sRGB curve, converted to sRGB by the matrix (ADR 0003, issue
//     #71); any other primaries are taken as their values.
//   - PQ (transfer 16) and HLG (18): issue #92's mapping, decided by Jamie: display light in BT.2020 (PQ through its EOTF,
//     HLG through BT.2100's OOTF for a 1,000-nit display), BT.2446-1 Method A from 1,000 nits, then BT.2020 to sRGB,
//     clipped. curves92.py's bt2446a and to_srgb8, through tables of 65,536 steps over 0..1.
//
// Run on its own (java Tone161 < triples) it reads lines "transfer r g b" (R'G'B' signal, 0..1) and prints the sRGB bytes,
// for the workflow's check against curves92.py.
package com.lostcreekforge.trovolve.probe;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.util.Locale;

public final class Tone161 {
    private Tone161() { }

    static final int STEPS = 65535;
    static final double REFERENCE_WHITE = 203.0, PEAK = 1000.0;
    static final double[] BT2020_Y = { 0.2627, 0.6780, 0.0593 };
    static final double[][] BT2020_TO_SRGB = { { 1.6604910, -0.5876411, -0.0728499 }, { -0.1245505, 1.1328999, -0.0083494 }, { -0.0181508, -0.1005789, 1.1187297 } };
    static final double[][] P3_TO_SRGB = { { 1.2249401, -0.2249404, 0 }, { -0.0420569, 1.0420571, 0 }, { -0.0196376, -0.0786361, 1.0982735 } };

    static final double[] PQ_NITS = new double[STEPS + 1], HLG_INVERSE = new double[STEPS + 1], POW_02 = new double[STEPS + 1],
        POW_INV24 = new double[STEPS + 1], YS_OF_Y = new double[STEPS + 1], POW_24 = new double[STEPS + 1], SRGB_LINEAR = new double[STEPS + 1];
    static final byte[] SRGB_ENCODE = new byte[STEPS + 1];

    static {
        double m1 = 0.1593017578125, m2 = 78.84375, c1 = 0.8359375, c2 = 18.8515625, c3 = 18.6875;
        double a = 0.17883277, b = 0.28466892, c = 0.55991073;
        double rhoH = 1 + 32 * Math.pow(PEAK / 10000, 1 / 2.4), rhoS = 1 + 32 * Math.pow(100.0 / 10000, 1 / 2.4);
        for (int i = 0; i <= STEPS; i++) {
            double e = (double) i / STEPS;
            double p = Math.pow(e, 1 / m2);
            PQ_NITS[i] = 10000.0 * Math.pow(Math.max(p - c1, 0) / (c2 - c3 * p), 1 / m1);
            HLG_INVERSE[i] = e <= 0.5 ? e * e / 3 : (Math.exp((e - c) / a) + b) / 12;
            POW_02[i] = Math.pow(e, 0.2);
            POW_INV24[i] = Math.pow(e, 1 / 2.4);
            POW_24[i] = Math.pow(e, 2.4);
            // BT.2446-1 Method A's luma steps for a luma of e: the HDR luma perceptually linearised, the knee, back to SDR,
            // and the scale the chroma takes (curves92.py's ys / (1.1 y)), held as ys itself.
            double yp = Math.log(1 + (rhoH - 1) * e) / Math.log(rhoH);
            double yc = yp <= 0.7399 ? 1.0770 * yp : yp < 0.9909 ? -1.1510 * yp * yp + 2.7811 * yp - 0.6302 : 0.5 * yp + 0.5;
            YS_OF_Y[i] = (Math.pow(rhoS, yc) - 1) / (rhoS - 1);
            SRGB_LINEAR[i] = e <= 0.04045 ? e / 12.92 : Math.pow((e + 0.055) / 1.055, 2.4);
            double v = e <= 0.0031308 ? e * 12.92 : 1.055 * Math.pow(e, 1 / 2.4) - 0.055;
            SRGB_ENCODE[i] = (byte) Math.max(0, Math.min(255, Math.round(v * 255)));
        }
    }

    static int at(double v) { return v <= 0 ? 0 : v >= 1 ? STEPS : (int) (v * STEPS + 0.5); }

    /** How a picture's samples are read: from the colour box, the stream, or the default. */
    static final class Colour {
        int primaries = 2, transfer = 2, matrix = 6; boolean full = true; String from = "default";
        double kr, kb;
        boolean hdr() { return transfer == 16 || transfer == 18; }
        void coefficients() {
            if (matrix == 1) { kr = 0.2126; kb = 0.0722; }
            else if (matrix == 9 || matrix == 10) { kr = 0.2627; kb = 0.0593; }
            else { kr = 0.299; kb = 0.114; }
        }
        String describe() { return primaries + "/" + transfer + "/" + matrix + (full ? " full" : " limited") + " (" + from + ")"; }
    }

    /**
     * One pixel's samples, at the given depth, into sRGB bytes at out[o..o+2]. rgb is scratch of three doubles.
     */
    static void pixel(int y, int cb, int cr, int depth, Colour c, double[] rgb, byte[] out, int o) {
        double max = (1 << depth) - 1, half = 1 << (depth - 1), scale = 1 << (depth - 8);
        double l, u, v;
        if (c.full) { l = y / max; u = (cb - half) / max; v = (cr - half) / max; }
        else { l = (y - 16 * scale) / (219 * scale); u = (cb - 128 * scale) / (224 * scale); v = (cr - 128 * scale) / (224 * scale); }
        double r = l + 2 * (1 - c.kr) * v, b = l + 2 * (1 - c.kb) * u;
        double g = (l - c.kr * r - c.kb * b) / (1 - c.kr - c.kb);
        rgb[0] = r; rgb[1] = g; rgb[2] = b;
        if (c.hdr()) { hdr(c.transfer, rgb, out, o); return; }
        if (c.primaries == 12) {
            double lr = SRGB_LINEAR[at(r)], lg = SRGB_LINEAR[at(g)], lb = SRGB_LINEAR[at(b)];
            for (int k = 0; k < 3; k++) out[o + k] = SRGB_ENCODE[at(P3_TO_SRGB[k][0] * lr + P3_TO_SRGB[k][1] * lg + P3_TO_SRGB[k][2] * lb)];
            return;
        }
        for (int k = 0; k < 3; k++) { long q = Math.round(rgb[k] * 255); out[o + k] = (byte) (q < 0 ? 0 : q > 255 ? 255 : q); }
    }

    /** R'G'B' signal (BT.2020, 0..1) of a PQ or HLG picture into sRGB bytes through BT.2446-1 Method A. */
    static void hdr(int transfer, double[] signal, byte[] out, int o) {
        double nr, ng, nb;
        if (transfer == 16) { nr = PQ_NITS[at(signal[0])]; ng = PQ_NITS[at(signal[1])]; nb = PQ_NITS[at(signal[2])]; }
        else {
            double er = HLG_INVERSE[at(signal[0])], eg = HLG_INVERSE[at(signal[1])], eb = HLG_INVERSE[at(signal[2])];
            double ys = Math.max(BT2020_Y[0] * er + BT2020_Y[1] * eg + BT2020_Y[2] * eb, 0);
            double k = PEAK * POW_02[at(ys)];
            nr = k * er; ng = k * eg; nb = k * eb;
        }
        double r = POW_INV24[at(nr / PEAK)], g = POW_INV24[at(ng / PEAK)], b = POW_INV24[at(nb / PEAK)];
        double y = BT2020_Y[0] * r + BT2020_Y[1] * g + BT2020_Y[2] * b;
        double cb = (b - y) / 1.8814, cr = (r - y) / 1.4746;
        double ys = YS_OF_Y[at(y)];
        double scale = y > 0 ? ys / (1.1 * Math.max(y, 1e-9)) : 0;
        cb *= scale; cr *= scale;
        double yt = ys - Math.max(0.1 * cr, 0);
        double sr = yt + 1.4746 * cr, sb = yt + 1.8814 * cb;
        double sg = (yt - 0.2627 * sr - 0.0593 * sb) / 0.6780;
        double lr = POW_24[at(sr)], lg = POW_24[at(sg)], lb = POW_24[at(sb)];
        for (int k = 0; k < 3; k++)
            out[o + k] = SRGB_ENCODE[at(BT2020_TO_SRGB[k][0] * lr + BT2020_TO_SRGB[k][1] * lg + BT2020_TO_SRGB[k][2] * lb)];
    }

    public static void main(String[] args) throws Exception {
        BufferedReader in = new BufferedReader(new InputStreamReader(System.in));
        double[] s = new double[3];
        byte[] out = new byte[3];
        for (String line; (line = in.readLine()) != null; ) {
            if (line.trim().isEmpty()) continue;
            String[] p = line.trim().split("\\s+");
            s[0] = Double.parseDouble(p[1]); s[1] = Double.parseDouble(p[2]); s[2] = Double.parseDouble(p[3]);
            hdr(Integer.parseInt(p[0]), s, out, 0);
            System.out.println(String.format(Locale.ROOT, "%d %d %d", out[0] & 255, out[1] & 255, out[2] & 255));
        }
    }
}
