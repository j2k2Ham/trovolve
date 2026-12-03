// Issue #73: why Android 11 decodes an iPhone HEIC unlike every other decoder, and what Trovolve could do about it.
// Run on the emulator through app_process, as android/Decode.java is, so that Android's own decoders are measured.
//
//   Probe mc <picture>      a HEIC through a HEIF reader of Trovolve's own around MediaCodec: each tile's HEVC decoded
//                           to YCbCr by the system's codec and made into RGB as libheif does (BT.601, full range, each
//                           chroma sample repeated over its 2 x 2 block, rounded), turned upright by irot and imir, then
//                           Display P3 to sRGB by the matrix (ADR 0003's conversion). Any other picture as Decode does.
//   Probe fix <picture>     a HEIC through ImageDecoder in its own colour space, Android 11's limited-range reading
//                           undone (the full-range reading put in its place), then Display P3 to sRGB by the matrix.
//   Probe analyse <picture>...  for each HEIC: ImageDecoder's own pixels (no colour conversion) against MediaCodec's
//                           YCbCr made into RGB in full range and in limited range; a least-squares fit of ImageDecoder's
//                           pixels on Y, Cb and Cr; BitmapFactory against ImageDecoder; the codec's output format; timings.
//
// mc and fix write as Decode does: width and height as little-endian int32, then RGB row by row, upright, in sRGB.
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.ColorSpace;
import android.graphics.ImageDecoder;
import android.graphics.Rect;
import android.media.Image;
import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaFormat;
import android.os.Looper;
import java.io.BufferedOutputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.OutputStream;
import java.io.PrintStream;
import java.nio.ByteBuffer;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;

public final class Probe {
    public static void main(String[] args) throws Exception {
        // MediaCodec wants a looper on the thread that makes it, though in synchronous mode it never posts to it.
        if (Looper.myLooper() == null) Looper.prepare();
        String mode = args[0];
        if (mode.equals("analyse")) {
            for (int i = 1; i < args.length; i++) {
                try { analyse(args[i]); }
                catch (Throwable t) { System.out.println(name(args[i]) + " | ERROR " + t); }
            }
            System.out.flush();
            System.exit(0);
        }
        String path = args[1];
        boolean heic = path.toUpperCase(Locale.ROOT).endsWith(".HEIC");
        if (!heic) { writeSrgb(decode(path, true)); System.exit(0); }
        if (mode.equals("mc")) {
            byte[] f = Files.readAllBytes(new File(path).toPath());
            Heif h = Heif.read(f);
            Planes p = planes(h, null);
            writeUpright(p, h, h.p3, true);
        } else if (mode.equals("fix")) {
            Bitmap b = decode(path, false);
            writeFixed(b, false);
        } else if (mode.equals("fix2")) {
            Bitmap b = decode(path, false);
            writeFixed(b, true);
        } else throw new IllegalArgumentException(mode);
        System.exit(0);
    }

    static String name(String path) { return new File(path).getName(); }

    // ImageDecoder as Trovolve's Android analyzer uses it: software memory, and sRGB unless asked for its own space.
    static Bitmap decode(String path, final boolean srgb) throws Exception {
        return ImageDecoder.decodeBitmap(ImageDecoder.createSource(new File(path)), new ImageDecoder.OnHeaderDecodedListener() {
            @Override
            public void onHeaderDecoded(ImageDecoder decoder, ImageDecoder.ImageInfo info, ImageDecoder.Source s) {
                decoder.setAllocator(ImageDecoder.ALLOCATOR_SOFTWARE);
                if (srgb) decoder.setTargetColorSpace(ColorSpace.get(ColorSpace.Named.SRGB));
            }
        });
    }

    // ---- Colour -------------------------------------------------------------------------------------------------

    static final double[][] P3_TO_SRGB = { { 1.2249401, -0.2249404, 0 }, { -0.0420569, 1.0420571, 0 }, { -0.0196376, -0.0786361, 1.0982735 } };
    static final double[] LIN = new double[256];
    static final byte[] ENC = new byte[65536];
    static {
        for (int i = 0; i < 256; i++) { double v = i / 255.0; LIN[i] = v <= 0.04045 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); }
        for (int i = 0; i < 65536; i++) {
            double v = i / 65535.0;
            double e = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.pow(v, 1 / 2.4) - 0.055;
            ENC[i] = (byte) Math.max(0, Math.min(255, Math.round(e * 255)));
        }
    }

    static int clamp(double v) { long r = Math.round(v); return r < 0 ? 0 : r > 255 ? 255 : (int) r; }

    static void p3ToSrgb(int[] rgb) {
        double r = LIN[rgb[0]], g = LIN[rgb[1]], b = LIN[rgb[2]];
        for (int k = 0; k < 3; k++) {
            double v = P3_TO_SRGB[k][0] * r + P3_TO_SRGB[k][1] * g + P3_TO_SRGB[k][2] * b;
            v = v < 0 ? 0 : v > 1 ? 1 : v;
            rgb[k] = ENC[(int) Math.round(v * 65535)] & 255;
        }
    }

    static final double[][] SRGB_TO_P3 = invert(P3_TO_SRGB);

    static double[][] invert(double[][] m) {
        double[][] o = new double[3][];
        for (int k = 0; k < 3; k++) {
            double[] e = new double[3]; e[k] = 1;
            double[] col = solve(m, e);
            o[k] = col;
        }
        double[][] t = new double[3][3];
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) t[i][j] = o[j][i];
        return t;
    }

    // The P3 to sRGB step undone: what Android 11 seems to apply after its limited-range reading (issue #73).
    static void srgbToP3(int[] rgb) {
        double r = LIN[rgb[0]], g = LIN[rgb[1]], b = LIN[rgb[2]];
        for (int k = 0; k < 3; k++) {
            double v = SRGB_TO_P3[k][0] * r + SRGB_TO_P3[k][1] * g + SRGB_TO_P3[k][2] * b;
            v = v < 0 ? 0 : v > 1 ? 1 : v;
            rgb[k] = ENC[(int) Math.round(v * 65535)] & 255;
        }
    }

    // Candidate readings of a pixel's YCbCr, to find which ImageDecoder's pixels are.
    static final String[] CANDIDATES = { "full", "limited", "full, P3>sRGB", "limited, P3>sRGB", "limited, P3>sRGB twice", "full, P3>sRGB twice" };

    static void candidate(int i, int y, int cb, int cr, int[] o) {
        if (i == 0 || i == 2 || i == 5) full(y, cb, cr, o); else limited(y, cb, cr, o);
        if (i >= 2) p3ToSrgb(o);
        if (i >= 4) p3ToSrgb(o);
    }

    // libheif's reading of an iPhone HEIC: BT.601, full range (the stream says so: matrix 6, video_full_range_flag 1).
    static void full(int y, int cb, int cr, int[] o) {
        o[0] = clamp(y + 1.402 * (cr - 128));
        o[1] = clamp(y - 0.344136 * (cb - 128) - 0.714136 * (cr - 128));
        o[2] = clamp(y + 1.772 * (cb - 128));
    }

    // BT.601 read as limited ("video") range, as libyuv's I420ToABGR does.
    static void limited(int y, int cb, int cr, int[] o) {
        double l = 1.164383 * (y - 16);
        o[0] = clamp(l + 1.596027 * (cr - 128));
        o[1] = clamp(l - 0.391762 * (cb - 128) - 0.812968 * (cr - 128));
        o[2] = clamp(l + 2.017232 * (cb - 128));
    }

    // Android 11's limited-range reading undone: RGB back to the YCbCr it came from, then read in full range.
    static void unLimit(int[] c) {
        double r = c[0], g = c[1], b = c[2];
        double y = 16 + (65.481 * r + 128.553 * g + 24.966 * b) / 255;
        double cb = 128 + (-37.797 * r - 74.203 * g + 112.0 * b) / 255;
        double cr = 128 + (112.0 * r - 93.786 * g - 18.214 * b) / 255;
        c[0] = clamp(y + 1.402 * (cr - 128));
        c[1] = clamp(y - 0.344136 * (cb - 128) - 0.714136 * (cr - 128));
        c[2] = clamp(y + 1.772 * (cb - 128));
    }

    // ---- Output ---------------------------------------------------------------------------------------------------

    static OutputStream header(int w, int h) throws Exception {
        OutputStream out = new BufferedOutputStream(new FileOutputStream(FileDescriptor.out), 1 << 20);
        out.write(new byte[] { (byte) w, (byte) (w >> 8), (byte) (w >> 16), (byte) (w >> 24), (byte) h, (byte) (h >> 8), (byte) (h >> 16), (byte) (h >> 24) });
        return out;
    }

    static void writeSrgb(Bitmap bitmap) throws Exception {
        int w = bitmap.getWidth(), h = bitmap.getHeight();
        OutputStream out = header(w, h);
        int[] row = new int[w];
        byte[] rgb = new byte[w * 3];
        for (int y = 0; y < h; y++) {
            bitmap.getPixels(row, 0, w, 0, y, w, 1);
            for (int x = 0; x < w; x++) { rgb[x * 3] = (byte) (row[x] >> 16); rgb[x * 3 + 1] = (byte) (row[x] >> 8); rgb[x * 3 + 2] = (byte) row[x]; }
            out.write(rgb);
        }
        out.flush();
    }

    static void writeFixed(Bitmap bitmap, boolean gamut) throws Exception {
        boolean p3 = bitmap.getColorSpace() != null && bitmap.getColorSpace().equals(ColorSpace.get(ColorSpace.Named.DISPLAY_P3));
        int w = bitmap.getWidth(), h = bitmap.getHeight();
        OutputStream out = header(w, h);
        int[] row = new int[w];
        int[] c = new int[3];
        byte[] rgb = new byte[w * 3];
        for (int y = 0; y < h; y++) {
            bitmap.getPixels(row, 0, w, 0, y, w, 1);
            for (int x = 0; x < w; x++) {
                c[0] = (row[x] >> 16) & 255; c[1] = (row[x] >> 8) & 255; c[2] = row[x] & 255;
                if (gamut) srgbToP3(c);
                unLimit(c);
                if (p3) p3ToSrgb(c);
                rgb[x * 3] = (byte) c[0]; rgb[x * 3 + 1] = (byte) c[1]; rgb[x * 3 + 2] = (byte) c[2];
            }
            out.write(rgb);
        }
        out.flush();
    }

    static void writeUpright(Planes p, Heif h, boolean p3, boolean fullRange) throws Exception {
        Upright u = new Upright(p.w, p.h, h.quarters, h.mirror);
        OutputStream out = header(u.w, u.h);
        byte[] rgb = new byte[u.w * 3];
        int[] c = new int[3];
        int[] at = new int[2];
        for (int y = 0; y < u.h; y++) {
            for (int x = 0; x < u.w; x++) {
                u.coded(x, y, at);
                p.rgb(at[0], at[1], fullRange, c);
                if (p3) p3ToSrgb(c);
                rgb[x * 3] = (byte) c[0]; rgb[x * 3 + 1] = (byte) c[1]; rgb[x * 3 + 2] = (byte) c[2];
            }
            out.write(rgb);
        }
        out.flush();
    }

    // Where an upright pixel was in the coded picture: irot turns anticlockwise a quarter at a time, then imir mirrors
    // (0 left to right, 1 top to bottom), as libheif and Trovolve's own reader do.
    static final class Upright {
        final int w, h, quarters; final int mirror; final int[] ws, hs;
        Upright(int codedW, int codedH, int quarters, int mirror) {
            this.quarters = quarters; this.mirror = mirror;
            ws = new int[quarters + 1]; hs = new int[quarters + 1];
            ws[0] = codedW; hs[0] = codedH;
            for (int q = 1; q <= quarters; q++) { ws[q] = hs[q - 1]; hs[q] = ws[q - 1]; }
            w = ws[quarters]; h = hs[quarters];
        }
        void coded(int x, int y, int[] o) {
            if (mirror == 0) x = w - 1 - x; else if (mirror == 1) y = h - 1 - y;
            for (int q = quarters; q >= 1; q--) {
                // One anticlockwise turn took (sx, sy) of a ws[q-1]-wide picture to (sy, ws[q-1] - 1 - sx).
                int sx = ws[q - 1] - 1 - y, sy = x;
                x = sx; y = sy;
            }
            o[0] = x; o[1] = y;
        }
    }

    // ---- MediaCodec -----------------------------------------------------------------------------------------------

    static final class Planes {
        final int w, h, cw; final byte[] y, cb, cr;
        Planes(int w, int h) { this.w = w; this.h = h; cw = (w + 1) / 2; y = new byte[w * h]; cb = new byte[cw * ((h + 1) / 2)]; cr = new byte[cb.length]; }
        void rgb(int x, int yy, boolean fullRange, int[] o) {
            int l = y[yy * w + x] & 255, c = (yy / 2) * cw + x / 2;
            if (fullRange) full(l, cb[c] & 255, cr[c] & 255, o); else limited(l, cb[c] & 255, cr[c] & 255, o);
        }
    }

    static String lastFormat = "";

    // Each tile decoded by the system's HEVC decoder and put in its place.
    static Planes planes(Heif h, long[] ms) throws Exception {
        long start = System.nanoTime();
        Heif.Item first = h.tiles.get(0);
        int max = 0;
        for (Heif.Item t : h.tiles) max = Math.max(max, t.data.length + t.sets.length + 64);
        MediaFormat format = MediaFormat.createVideoFormat("video/hevc", first.w, first.h);
        format.setByteBuffer("csd-0", ByteBuffer.wrap(first.sets));
        format.setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);
        format.setInteger(MediaFormat.KEY_MAX_INPUT_SIZE, max);
        MediaCodec codec = MediaCodec.createDecoderByType("video/hevc");
        String codecName = codec.getName();
        codec.configure(format, null, null, 0);
        codec.start();
        Planes p = new Planes(h.width, h.height);
        int n = h.tiles.size(), next = 0, got = 0;
        boolean eos = false;
        MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
        long idle = System.nanoTime();
        while (got < n) {
            if (!eos) {
                int in = codec.dequeueInputBuffer(5000);
                if (in >= 0) {
                    if (next < n) {
                        byte[] d = h.tiles.get(next).annexB();
                        ByteBuffer b = codec.getInputBuffer(in);
                        b.clear(); b.put(d);
                        codec.queueInputBuffer(in, 0, d.length, next * 1000L, 0);
                        next++;
                    } else {
                        codec.queueInputBuffer(in, 0, 0, n * 1000L, MediaCodec.BUFFER_FLAG_END_OF_STREAM);
                        eos = true;
                    }
                }
            }
            int out = codec.dequeueOutputBuffer(info, 5000);
            if (out == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) { lastFormat = codecName + " " + codec.getOutputFormat(); continue; }
            if (out < 0) {
                if (System.nanoTime() - idle > 30_000_000_000L) throw new IllegalStateException("codec stalled at " + got + " of " + n);
                continue;
            }
            idle = System.nanoTime();
            if (info.size > 0) {
                Image img = codec.getOutputImage(out);
                int index = (int) (info.presentationTimeUs / 1000);
                place(p, img, index % h.columns * first.w, index / h.columns * first.h);
                img.close();
                got++;
            }
            codec.releaseOutputBuffer(out, false);
            if ((info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) break;
        }
        if (lastFormat.isEmpty()) lastFormat = codecName + " " + codec.getOutputFormat();
        codec.stop();
        codec.release();
        if (got < n) throw new IllegalStateException("codec gave " + got + " of " + n + " tiles");
        if (ms != null) ms[0] = (System.nanoTime() - start) / 1_000_000;
        return p;
    }

    static void place(Planes p, Image img, int ox, int oy) {
        Rect crop = img.getCropRect();
        Image.Plane[] planes = img.getPlanes();
        int tw = crop.width(), th = crop.height();
        copy(planes[0], crop.left, crop.top, tw, th, p.y, p.w, ox, oy, p.w, p.h);
        int cw = (p.w + 1) / 2, ch = (p.h + 1) / 2;
        copy(planes[1], crop.left / 2, crop.top / 2, (tw + 1) / 2, (th + 1) / 2, p.cb, cw, ox / 2, oy / 2, cw, ch);
        copy(planes[2], crop.left / 2, crop.top / 2, (tw + 1) / 2, (th + 1) / 2, p.cr, cw, ox / 2, oy / 2, cw, ch);
    }

    static void copy(Image.Plane plane, int left, int top, int w, int h, byte[] to, int stride, int ox, int oy, int W, int H) {
        ByteBuffer b = plane.getBuffer();
        int rs = plane.getRowStride(), ps = plane.getPixelStride();
        for (int r = 0; r < h && oy + r < H; r++)
            for (int c = 0; c < w && ox + c < W; c++)
                to[(oy + r) * stride + ox + c] = b.get((top + r) * rs + (left + c) * ps);
    }

    // ---- Analysis -------------------------------------------------------------------------------------------------

    static void analyse(String path) throws Exception {
        PrintStream o = System.out;
        String n = name(path);
        byte[] f = Files.readAllBytes(new File(path).toPath());
        Heif h = Heif.read(f);
        long t0 = System.nanoTime();
        Bitmap srgb = decode(path, true);
        long tSrgb = (System.nanoTime() - t0) / 1_000_000;
        srgb.recycle();
        t0 = System.nanoTime();
        Bitmap own = decode(path, false);
        long tOwn = (System.nanoTime() - t0) / 1_000_000;
        long[] ms = new long[1];
        Planes p = planes(h, ms);
        Upright u = new Upright(p.w, p.h, h.quarters, h.mirror);
        o.println(n + " | " + h.width + "x" + h.height + " in " + h.tiles.size() + " tiles of " + h.tiles.get(0).w + "x" + h.tiles.get(0).h
            + ", irot " + h.quarters + ", imir " + h.mirror + " | ImageDecoder " + own.getWidth() + "x" + own.getHeight() + " " + own.getConfig() + " " + own.getColorSpace().getName()
            + " | ms: ImageDecoder sRGB " + tSrgb + ", own space " + tOwn + ", MediaCodec tiles " + ms[0]);
        o.println(n + " | codec output: " + lastFormat);
        if (own.getWidth() != u.w || own.getHeight() != u.h) { o.println(n + " | sizes differ"); return; }

        // ImageDecoder's own pixels against the codec's YCbCr read both ways, and the least-squares fit of each channel
        // on (Y, Cb, Cr, 1), over pixels none of whose channels is clipped.
        long t1 = System.nanoTime();
        int w = u.w, hh = u.h;
        int[] row = new int[w];
        int[] at = new int[2], a = new int[3], b = new int[3], c = new int[3], fx = new int[3];
        long[] exactFull = new long[3], exactLim = new long[3], exactFix = new long[3];
        double[] absFull = new double[3], absLim = new double[3], absFix = new double[3], signFull = new double[3];
        double[][][] ata = new double[3][4][4];
        double[][] atb = new double[3][4];
        long clipped = 0, total = (long) w * hh;
        long[] histLimMinusOwn = new long[9];
        for (int y = 0; y < hh; y++) {
            own.getPixels(row, 0, w, 0, y, w, 1);
            for (int x = 0; x < w; x++) {
                u.coded(x, y, at);
                int cx = at[0], cy = at[1];
                int Y = p.y[cy * p.w + cx] & 255, ci = (cy / 2) * p.cw + cx / 2, Cb = p.cb[ci] & 255, Cr = p.cr[ci] & 255;
                a[0] = (row[x] >> 16) & 255; a[1] = (row[x] >> 8) & 255; a[2] = row[x] & 255;
                full(Y, Cb, Cr, b); limited(Y, Cb, Cr, c);
                fx[0] = a[0]; fx[1] = a[1]; fx[2] = a[2]; unLimit(fx);
                boolean clip = false;
                for (int k = 0; k < 3; k++) {
                    if (a[k] == b[k]) exactFull[k]++;
                    if (a[k] == c[k]) exactLim[k]++;
                    if (fx[k] == b[k]) exactFix[k]++;
                    absFull[k] += Math.abs(a[k] - b[k]); absLim[k] += Math.abs(a[k] - c[k]); absFix[k] += Math.abs(fx[k] - b[k]);
                    signFull[k] += a[k] - b[k];
                    if (a[k] <= 1 || a[k] >= 254) clip = true;
                }
                histLimMinusOwn[Math.max(0, Math.min(8, c[1] - a[1] + 4))]++;
                if (clip) { clipped++; continue; }
                double[] v = { Y, Cb - 128, Cr - 128, 1 };
                for (int k = 0; k < 3; k++)
                    for (int i = 0; i < 4; i++) { atb[k][i] += v[i] * a[k]; for (int j = 0; j < 4; j++) ata[k][i][j] += v[i] * v[j]; }
            }
        }
        long tCmp = (System.nanoTime() - t1) / 1_000_000;
        String[] ch = { "R", "G", "B" };
        StringBuilder s = new StringBuilder(n + " | own vs codec in full range: exact");
        for (int k = 0; k < 3; k++) s.append(String.format(Locale.ROOT, " %s %.1f%%", ch[k], 100.0 * exactFull[k] / total));
        s.append(", mean |diff|");
        for (int k = 0; k < 3; k++) s.append(String.format(Locale.ROOT, " %.2f", absFull[k] / total));
        s.append(", mean diff");
        for (int k = 0; k < 3; k++) s.append(String.format(Locale.ROOT, " %+.2f", signFull[k] / total));
        o.println(s);
        s = new StringBuilder(n + " | own vs codec in limited range: exact");
        for (int k = 0; k < 3; k++) s.append(String.format(Locale.ROOT, " %s %.1f%%", ch[k], 100.0 * exactLim[k] / total));
        s.append(", mean |diff|");
        for (int k = 0; k < 3; k++) s.append(String.format(Locale.ROOT, " %.2f", absLim[k] / total));
        s.append(", G limited − own histogram −4..+4:");
        for (long v : histLimMinusOwn) s.append(' ').append(String.format(Locale.ROOT, "%.3f", (double) v / total));
        o.println(s);
        s = new StringBuilder(n + " | own with limited range undone vs codec in full range: exact");
        for (int k = 0; k < 3; k++) s.append(String.format(Locale.ROOT, " %s %.1f%%", ch[k], 100.0 * exactFix[k] / total));
        s.append(", mean |diff|");
        for (int k = 0; k < 3; k++) s.append(String.format(Locale.ROOT, " %.2f", absFix[k] / total));
        s.append(String.format(Locale.ROOT, "; pixels with a channel at 0-1 or 254-255 in own: %.2f%%", 100.0 * clipped / total));
        o.println(s);
        s = new StringBuilder(n + " | fit own = a*Y + b*(Cb-128) + c*(Cr-128) + d:");
        for (int k = 0; k < 3; k++) {
            double[] x = solve(ata[k], atb[k]);
            s.append(String.format(Locale.ROOT, " %s %.4f %.4f %.4f %+.2f;", ch[k], x[0], x[1], x[2], x[3]));
        }
        s.append(" (full range: 1, 0/1.402; 1, -0.344/-0.714; 1, 1.772/0, d 0. limited: 1.164, .../1.596; -0.392/-0.813; 2.017/0, d -18.6)");
        o.println(s);

        // ImageDecoder's pixels, in its own space and in sRGB, against each candidate reading of the codec's YCbCr.
        Bitmap toSrgb = decode(path, true);
        int nc = CANDIDATES.length;
        long[][] ex = new long[2][nc];
        double[][] ab = new double[2][nc];
        int[] row2 = new int[w];
        int[] cc = new int[3];
        for (int y = 0; y < hh; y++) {
            own.getPixels(row, 0, w, 0, y, w, 1);
            toSrgb.getPixels(row2, 0, w, 0, y, w, 1);
            for (int x = 0; x < w; x++) {
                u.coded(x, y, at);
                int cx = at[0], cy = at[1];
                int Y = p.y[cy * p.w + cx] & 255, ci = (cy / 2) * p.cw + cx / 2, Cb = p.cb[ci] & 255, Cr = p.cr[ci] & 255;
                for (int i = 0; i < nc; i++) {
                    candidate(i, Y, Cb, Cr, cc);
                    for (int k = 0; k < 3; k++) {
                        int o1 = (row[x] >> (16 - 8 * k)) & 255, o2 = (row2[x] >> (16 - 8 * k)) & 255;
                        if (o1 == cc[k]) ex[0][i]++;
                        if (o2 == cc[k]) ex[1][i]++;
                        ab[0][i] += Math.abs(o1 - cc[k]); ab[1][i] += Math.abs(o2 - cc[k]);
                    }
                }
            }
        }
        for (int t = 0; t < 2; t++) {
            StringBuilder cs = new StringBuilder(n + (t == 0 ? " | own space" : " | sRGB target") + " against candidates (exact share of channel values, mean |diff|):");
            for (int i = 0; i < nc; i++) cs.append(String.format(Locale.ROOT, " [%s] %.1f%% %.2f;", CANDIDATES[i], 100.0 * ex[t][i] / (3.0 * total), ab[t][i] / (3.0 * total)));
            o.println(cs);
        }
        toSrgb.recycle();

        // BitmapFactory against ImageDecoder, both in their own space.
        t1 = System.nanoTime();
        Bitmap bf = BitmapFactory.decodeFile(path);
        long tBf = (System.nanoTime() - t1) / 1_000_000;
        long same = 0;
        if (bf != null && bf.getWidth() == w && bf.getHeight() == hh) {
            int[] r2 = new int[w];
            for (int y = 0; y < hh; y++) {
                own.getPixels(row, 0, w, 0, y, w, 1); bf.getPixels(r2, 0, w, 0, y, w, 1);
                for (int x = 0; x < w; x++) if ((row[x] & 0xFFFFFF) == (r2[x] & 0xFFFFFF)) same++;
            }
        }
        o.println(n + " | BitmapFactory: " + (bf == null ? "null" : bf.getWidth() + "x" + bf.getHeight() + " " + bf.getColorSpace().getName())
            + String.format(Locale.ROOT, ", pixels identical to ImageDecoder's %.2f%%", 100.0 * same / total) + ", " + tBf + " ms; comparing took " + tCmp + " ms");

        // Trovolve's own route's cost: MediaCodec's planes made into sRGB, whole.
        t1 = System.nanoTime();
        int[] q = new int[3];
        long sum = 0;
        for (int y = 0; y < hh; y++) for (int x = 0; x < w; x++) { u.coded(x, y, at); p.rgb(at[0], at[1], true, q); p3ToSrgb(q); sum += q[1]; }
        long tConv = (System.nanoTime() - t1) / 1_000_000;
        t1 = System.nanoTime();
        for (int y = 0; y < hh; y++) {
            own.getPixels(row, 0, w, 0, y, w, 1);
            for (int x = 0; x < w; x++) { q[0] = (row[x] >> 16) & 255; q[1] = (row[x] >> 8) & 255; q[2] = row[x] & 255; unLimit(q); p3ToSrgb(q); sum += q[0]; }
        }
        long tFix = (System.nanoTime() - t1) / 1_000_000;
        o.println(n + " | ms: own conversion of the planes to sRGB " + tConv + ", undoing limited range and to sRGB " + tFix + " (" + (sum & 1) + ")");
        own.recycle();
        if (bf != null) bf.recycle();
    }

    static double[] solve(double[][] m, double[] v) {
        int n = v.length;
        double[][] a = new double[n][n + 1];
        for (int i = 0; i < n; i++) { System.arraycopy(m[i], 0, a[i], 0, n); a[i][n] = v[i]; }
        for (int c = 0; c < n; c++) {
            int best = c;
            for (int r = c + 1; r < n; r++) if (Math.abs(a[r][c]) > Math.abs(a[best][c])) best = r;
            double[] t = a[c]; a[c] = a[best]; a[best] = t;
            for (int r = 0; r < n; r++) {
                if (r == c || a[c][c] == 0) continue;
                double k = a[r][c] / a[c][c];
                for (int j = c; j <= n; j++) a[r][j] -= k * a[c][j];
            }
        }
        double[] x = new double[n];
        for (int i = 0; i < n; i++) x[i] = a[i][i] == 0 ? Double.NaN : a[i][n] / a[i][i];
        return x;
    }

    // ---- The HEIF -------------------------------------------------------------------------------------------------

    // A HEIF reader of the kind Trovolve would need around the system's HEVC decoder (score/HeifFile.cs in Java): the
    // primary item, its grid's tiles in order or the item itself, each coded item's bytes and HEVC parameter sets, the
    // primary item's rotation and mirror, and whether its colour is Display P3 (an ICC profile, which every original
    // of the stand-in set carries as Display P3, or nclx primaries 12).
    static final class Heif {
        static final class Item {
            byte[] sets, data; int lengthSize, w, h;
            byte[] annexB() {
                ByteArrayOutputStream o = new ByteArrayOutputStream(sets.length + data.length + 64);
                o.write(sets, 0, sets.length);
                for (int p = 0; p + lengthSize <= data.length;) {
                    int len = 0;
                    for (int k = 0; k < lengthSize; k++) len = (len << 8) | (data[p + k] & 255);
                    p += lengthSize;
                    o.write(0); o.write(0); o.write(0); o.write(1);
                    o.write(data, p, len);
                    p += len;
                }
                return o.toByteArray();
            }
        }

        int width, height, columns = 1, rows = 1, quarters, mirror = -1;
        boolean p3;
        List<Item> tiles = new ArrayList<>();

        static final class Box { String type; int body, end; }

        static Box at(byte[] f, int at) {
            long size = u32(f, at);
            Box b = new Box();
            b.type = new String(f, at + 4, 4, java.nio.charset.StandardCharsets.US_ASCII);
            b.body = at + 8;
            if (size == 1) { size = (u32(f, at + 8) << 32) | u32(f, at + 12); b.body += 8; }
            else if (size == 0) size = f.length - at;
            b.end = (int) (at + size);
            return b;
        }

        static List<Box> children(byte[] f, int from, int to) {
            List<Box> l = new ArrayList<>();
            for (int a = from; a + 8 <= to;) { Box b = at(f, a); l.add(b); if (b.end <= a) break; a = b.end; }
            return l;
        }

        static Box one(byte[] f, int from, int to, String type) {
            for (Box b : children(f, from, to)) if (b.type.equals(type)) return b;
            return null;
        }

        static long u32(byte[] f, int p) { return ((long) (f[p] & 255) << 24) | ((f[p + 1] & 255) << 16) | ((f[p + 2] & 255) << 8) | (f[p + 3] & 255); }
        static int u16(byte[] f, int p) { return ((f[p] & 255) << 8) | (f[p + 1] & 255); }

        static long read(byte[] f, int[] p, int bytes) {
            long v = 0;
            for (int i = 0; i < bytes; i++) v = (v << 8) | (f[p[0]++] & 255);
            return v;
        }

        static Heif read(byte[] f) {
            Box meta = one(f, 0, f.length, "meta");
            int start = meta.body + 4, end = meta.end;
            Box pitm = one(f, start, end, "pitm");
            int primary = f[pitm.body] == 0 ? u16(f, pitm.body + 4) : (int) u32(f, pitm.body + 4);

            Map<Integer, String> types = new HashMap<>();
            Box iinf = one(f, start, end, "iinf");
            int iinfBody = iinf.body + 4 + (f[iinf.body] == 0 ? 2 : 4);
            for (Box infe : children(f, iinfBody, iinf.end)) {
                if (!infe.type.equals("infe")) continue;
                int v = f[infe.body];
                int[] p = { infe.body + 4 };
                int id = (int) read(f, p, v >= 3 ? 4 : 2);
                p[0] += 2;
                types.put(id, new String(f, p[0], 4, java.nio.charset.StandardCharsets.US_ASCII));
            }

            Map<Integer, byte[]> locations = new HashMap<>();
            Box iloc = one(f, start, end, "iloc");
            Box idat = one(f, start, end, "idat");
            {
                int v = f[iloc.body];
                int[] p = { iloc.body + 4 };
                int offsetSize = (f[p[0]] >> 4) & 15, lengthSize = f[p[0]] & 15, baseSize = (f[p[0] + 1] >> 4) & 15, indexSize = v >= 1 ? f[p[0] + 1] & 15 : 0;
                p[0] += 2;
                int count = (int) read(f, p, v < 2 ? 2 : 4);
                for (int i = 0; i < count; i++) {
                    int id = (int) read(f, p, v < 2 ? 2 : 4);
                    int method = v >= 1 ? (int) (read(f, p, 2) & 15) : 0;
                    p[0] += 2;
                    long base = read(f, p, baseSize);
                    int extents = (int) read(f, p, 2);
                    ByteArrayOutputStream bytes = new ByteArrayOutputStream();
                    for (int e = 0; e < extents; e++) {
                        if (indexSize > 0) read(f, p, indexSize);
                        long offset = read(f, p, offsetSize), length = read(f, p, lengthSize);
                        long from = (method == 1 ? idat.body : 0) + base + offset;
                        if (length == 0) length = (method == 1 ? idat.end : f.length) - from;
                        bytes.write(f, (int) from, (int) length);
                    }
                    locations.put(id, bytes.toByteArray());
                }
            }

            Box iprp = one(f, start, end, "iprp");
            Box ipco = one(f, iprp.body, iprp.end, "ipco");
            List<Box> props = children(f, ipco.body, ipco.end);
            Map<Integer, List<Box>> associated = new HashMap<>();
            Box ipma = one(f, iprp.body, iprp.end, "ipma");
            {
                int v = f[ipma.body], flags = f[ipma.body + 3];
                int[] p = { ipma.body + 4 };
                int count = (int) read(f, p, 4);
                for (int e = 0; e < count; e++) {
                    int id = (int) read(f, p, v < 1 ? 2 : 4);
                    int n = f[p[0]++] & 255;
                    List<Box> list = new ArrayList<>();
                    associated.put(id, list);
                    for (int k = 0; k < n; k++) {
                        int index = (flags & 1) != 0 ? (int) (read(f, p, 2) & 0x7fff) : f[p[0]++] & 0x7f;
                        if (index > 0) list.add(props.get(index - 1));
                    }
                }
            }

            Heif h = new Heif();
            List<Integer> ids = new ArrayList<>();
            if (types.get(primary).equals("grid")) {
                byte[] g = locations.get(primary);
                h.rows = (g[2] & 255) + 1; h.columns = (g[3] & 255) + 1;
                boolean large = (g[1] & 1) != 0;
                h.width = large ? (int) u32(g, 4) : u16(g, 4);
                h.height = large ? (int) u32(g, 8) : u16(g, 6);
                Box iref = one(f, start, end, "iref");
                boolean wide = f[iref.body] != 0;
                for (Box r : children(f, iref.body + 4, iref.end)) {
                    if (!r.type.equals("dimg")) continue;
                    int[] p = { r.body };
                    int from = (int) read(f, p, wide ? 4 : 2);
                    int n = (int) read(f, p, 2);
                    if (from != primary) continue;
                    for (int k = 0; k < n; k++) ids.add((int) read(f, p, wide ? 4 : 2));
                }
            } else ids.add(primary);
            for (int id : ids) h.tiles.add(item(f, id, associated.get(id), locations.get(id)));
            if (!types.get(primary).equals("grid")) { h.width = h.tiles.get(0).w; h.height = h.tiles.get(0).h; }
            for (Box b : associated.get(primary)) {
                if (b.type.equals("irot")) h.quarters = f[b.body] & 3;
                if (b.type.equals("imir")) h.mirror = f[b.body] & 1;
                if (b.type.equals("colr")) {
                    String kind = new String(f, b.body, 4, java.nio.charset.StandardCharsets.US_ASCII);
                    if (kind.equals("prof") || kind.equals("rICC")) h.p3 = true;
                    else if (kind.equals("nclx") && u16(f, b.body + 4) == 12) h.p3 = true;
                }
            }
            return h;
        }

        static Item item(byte[] f, int id, List<Box> props, byte[] data) {
            Box hvcC = null, ispe = null;
            for (Box b : props) { if (b.type.equals("hvcC")) hvcC = b; if (b.type.equals("ispe")) ispe = b; }
            Item it = new Item();
            it.lengthSize = (f[hvcC.body + 21] & 3) + 1;
            ByteArrayOutputStream sets = new ByteArrayOutputStream();
            int p = hvcC.body + 22;
            int arrays = f[p++] & 255;
            for (int a = 0; a < arrays; a++) {
                p++;
                int nalus = u16(f, p); p += 2;
                for (int k = 0; k < nalus; k++) {
                    int len = u16(f, p); p += 2;
                    sets.write(0); sets.write(0); sets.write(0); sets.write(1);
                    sets.write(f, p, len);
                    p += len;
                }
            }
            it.sets = sets.toByteArray();
            it.data = data;
            it.w = (int) u32(f, ispe.body + 4);
            it.h = (int) u32(f, ispe.body + 8);
            return it;
        }
    }
}
