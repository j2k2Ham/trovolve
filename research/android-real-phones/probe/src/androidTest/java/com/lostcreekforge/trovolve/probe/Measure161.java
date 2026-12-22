// Issue #161: on a real phone in Firebase Test Lab, what reads an iPhone-shaped or camera HEIF that Android's software HEVC
// decoder refuses (a 10-bit file, or an image or tile wider than 4096), and how closely to Magick.NET.
//
// The files, in one zip Test Lab pushes to /data/local/tmp/trovolve-161.zip (m161/pack161.sh), in the order of list.txt:
//   other/cameras/   issue #84's 54 camera-shaped files (cameras84.zip): 8- and 10-bit, 4:2:0, 4:2:2 and 4:4:4, grids and
//                    single images, 5712-wide images and tiles, sRGB, PQ and HLG
//   other/samples/   Android CTS's 10-bit HEIC (OPPO's)
//   other/hdr/       issue #92's HDR copies of stand-in photos, PQ and HLG, single 10-bit 4:2:0 images 5712 wide
//
// Each file, while there is time (the instrumentation argument "minutes"), through each route; each picture made into
// 8-bit sRGB, reduced to 512 by Pixels83 (Trovolve's Pixels.Resize in Java) and written as Measure83 writes it, for the
// workflow to measure with Trovolve's own code:
//   hw     Trovolve's HEIF reader (issue #73's Probe.Heif) around the maker's hardware HEVC decoder, asked for the usual
//          flexible YUV 4:2:0; the samples made into sRGB at whatever depth come back (Tone161: the colour box's matrix
//          and range, else the stream's as the decoder reports them; PQ and HLG through issue #92's BT.2446 A)
//   hw10   the same, asked for P010 (10 bits a sample), on a 10-bit file, when the hardware decoder lists P010
//   sw     the same around the software decoder ADR 0003 names (found by Probe84.softwareHevc's rule)
//   conv   ImageDecoder the converting way (issue #76's Probe76 conv: ADR 0003's fallback), with the colour space and
//          bitmap it reports
// Everything goes to the app's own external folder, m161/, which Test Lab brings back: about.txt codecs.txt log.txt
// done.txt, and <route>/records.tsv with <route>/<path>.work.gz.
package com.lostcreekforge.trovolve.probe;

import android.app.ActivityManager;
import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.Rect;
import android.media.Image;
import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaFormat;
import android.os.Build;
import android.os.Bundle;
import android.os.Looper;
import android.os.SystemClock;
import android.util.Log;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;

import org.junit.Test;
import org.junit.runner.RunWith;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.OutputStream;
import java.io.PrintWriter;
import java.io.StringWriter;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.MessageDigest;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.zip.GZIPOutputStream;
import java.util.zip.ZipEntry;
import java.util.zip.ZipInputStream;

import static org.junit.Assert.assertTrue;

@RunWith(AndroidJUnit4.class)
public class Measure161 {
    static final String TAG = "Trovolve161";
    static final String PACK = "/data/local/tmp/trovolve-161.zip";
    static final String[] ROUTES = { "hw", "hw10", "sw", "conv" };
    // MediaCodecInfo.CodecCapabilities.COLOR_FormatYUVP010, and ImageFormat's YCBCR_P010, YUV_422_888 and YUV_444_888
    // (constants of API 33 and 23, written out so that Android 11 runs the same code).
    static final int COLOR_P010 = 54, FLEXIBLE = 0x7F420888, IMAGE_P010 = 0x36, IMAGE_420 = 35, IMAGE_422 = 39, IMAGE_444 = 40;

    File out, set;
    long started, deadline;
    PrintWriter log;
    String hardware, software;
    boolean hardwareP010;
    final Map<String, Records> records = new HashMap<>();

    @Test
    public void measure() throws Exception {
        if (Looper.myLooper() == null) Looper.prepare();
        Context context = InstrumentationRegistry.getInstrumentation().getTargetContext();
        Bundle args = InstrumentationRegistry.getArguments();
        started = SystemClock.elapsedRealtime();
        deadline = started + Long.parseLong(args.getString("minutes", "36")) * 60_000L;
        List<String> routes = Arrays.asList(args.getString("routes", String.join(":", ROUTES)).split(":"));
        out = new File(context.getExternalFilesDir(null), "m161");
        Measure83.deleteAll(out);
        assertTrue(out.mkdirs());
        set = new File(context.getFilesDir(), "set161");
        Measure83.deleteAll(set);
        log = new PrintWriter(new FileOutputStream(new File(out, "log.txt")), true);
        try {
            about(context);
            say("routes: " + routes);
            codecs();
            unpack();
            for (String r : ROUTES) if (routes.contains(r)) records.put(r, new Records(r));
            List<String> files = Measure83.lines(new File(set, "list.txt"));
            int n = 0;
            for (String rel : files) {
                if (late(rel)) break;
                byte[] bytes = Files.readAllBytes(new File(set, rel).toPath());
                for (String r : ROUTES) if (records.containsKey(r)) one(r, rel, bytes);
                n++;
            }
            for (Records r : records.values()) r.close();
            Measure83.write(new File(out, "done.txt"), "done " + n + " of " + files.size() + " files in " + minutes() + " min\n");
            say("done " + n + " of " + files.size() + " files in " + minutes() + " min");
        } catch (Throwable t) {
            say("STOPPED: " + stack(t));
            throw t;
        } finally {
            log.close();
        }
    }

    // ---- What the phone is ------------------------------------------------------------------------------------------

    void about(Context context) throws Exception {
        ActivityManager am = (ActivityManager) context.getSystemService(Context.ACTIVITY_SERVICE);
        ActivityManager.MemoryInfo mi = new ActivityManager.MemoryInfo();
        am.getMemoryInfo(mi);
        String s = "manufacturer " + Build.MANUFACTURER + "\nmodel " + Build.MODEL + "\ndevice " + Build.DEVICE + "\nhardware " + Build.HARDWARE
            + "\nsoc " + (Build.VERSION.SDK_INT >= 31 ? Build.SOC_MANUFACTURER + " " + Build.SOC_MODEL : "?")
            + "\nrelease " + Build.VERSION.RELEASE + " sdk " + Build.VERSION.SDK_INT + "\nfingerprint " + Build.FINGERPRINT
            + "\nram MB " + (mi.totalMem >> 20) + "\njava heap max MB (largeHeap) " + (Runtime.getRuntime().maxMemory() >> 20)
            + "\ncpus " + Runtime.getRuntime().availableProcessors() + "\n";
        Measure83.write(new File(out, "about.txt"), s);
        say("about: " + Build.MANUFACTURER + " " + Build.MODEL + ", Android " + Build.VERSION.RELEASE
            + (Build.VERSION.SDK_INT >= 31 ? ", " + Build.SOC_MANUFACTURER + " " + Build.SOC_MODEL : ""));
    }

    void codecs() throws Exception {
        java.io.PrintStream old = System.out;
        java.io.ByteArrayOutputStream bytes = new java.io.ByteArrayOutputStream();
        System.setOut(new java.io.PrintStream(bytes, true));
        try { Probe84.codecs(); } finally { System.setOut(old); }
        software = Measure83.softwareHevcName();
        for (MediaCodecInfo info : Probe84.hevcDecoders()) {
            if (!info.isHardwareAccelerated() || info.isAlias() || info.getName().endsWith(".secure")) continue;
            hardware = info.getName();
            for (int c : info.getCapabilitiesForType("video/hevc").colorFormats) if (c == COLOR_P010) hardwareP010 = true;
            break;
        }
        String text = bytes.toString("UTF-8") + "software (ADR 0003's): " + software + "\nhardware: " + hardware
            + "\nhardware lists P010: " + hardwareP010 + "\n";
        Measure83.write(new File(out, "codecs.txt"), text);
        say("codecs: software " + software + ", hardware " + hardware + (hardwareP010 ? " (lists P010)" : " (no P010)"));
    }

    void unpack() throws Exception {
        long t = SystemClock.elapsedRealtime();
        int n = 0;
        try (ZipInputStream zip = new ZipInputStream(new FileInputStream(PACK))) {
            byte[] buffer = new byte[1 << 16];
            for (ZipEntry e; (e = zip.getNextEntry()) != null; ) {
                File f = new File(set, e.getName());
                if (!f.getCanonicalPath().startsWith(set.getCanonicalPath() + File.separator)) throw new SecurityException(e.getName());
                if (e.isDirectory()) { f.mkdirs(); continue; }
                f.getParentFile().mkdirs();
                try (OutputStream o = new FileOutputStream(f)) { for (int r; (r = zip.read(buffer)) > 0; ) o.write(buffer, 0, r); }
                n++;
            }
        }
        int checked = 0;
        for (String line : Measure83.lines(new File(set, "SHA256SUMS"))) {
            String sum = line.substring(0, 64), rel = line.substring(66);
            if (!Measure83.sha256(Files.readAllBytes(new File(set, rel).toPath())).equalsIgnoreCase(sum)) throw new IllegalStateException(rel + " arrived changed");
            checked++;
        }
        say("unpacked " + n + " files, " + checked + " checked by SHA-256, in " + (SystemClock.elapsedRealtime() - t) / 1000 + " s");
    }

    // ---- One file, one route --------------------------------------------------------------------------------------------

    void one(String route, String rel, byte[] bytes) throws Exception {
        Records rs = records.get(route);
        Row row = new Row(rel, Measure83.sha256(bytes));
        try {
            if (route.equals("conv")) conv(row, new File(set, rel));
            else {
                Probe.Heif h = Probe.Heif.read(bytes);
                int[] coding = coding(bytes);
                row.coding = "4:" + new String[] { "0:0", "2:0", "2:2", "4:4" }[coding[0]] + " " + coding[1] + "-bit, " + h.tiles.size() + " x " + h.tiles.get(0).w + "x" + h.tiles.get(0).h;
                String codec = route.equals("sw") ? software : hardware;
                if (codec == null) throw new IllegalStateException("no " + (route.equals("sw") ? "software" : "hardware") + " HEVC decoder");
                if (route.equals("hw10") && coding[1] == 8) return;
                if (route.equals("hw10") && !hardwareP010) throw new IllegalStateException("the hardware decoder lists no P010");
                row.codec = codec;
                long t = SystemClock.elapsedRealtime();
                Planes p = planes(h, codec, route.equals("hw10") ? COLOR_P010 : FLEXIBLE, row);
                row.codecMs = SystemClock.elapsedRealtime() - t;
                Tone161.Colour c = colour(bytes, p);
                row.colour = c.describe();
                byte[] rgb = rgb(p, h, c);
                row.ms = SystemClock.elapsedRealtime() - t;
                Probe.Upright u = new Probe.Upright(p.w, p.h, h.quarters, h.mirror);
                row.w = u.w; row.h = u.h;
                row.reduce(rgb);
            }
            write(route, row);
        } catch (Throwable ex) {
            row.error = Measure83.oneLine(ex);
        }
        rs.add(row);
    }

    void conv(Row row, File file) throws Exception {
        long t = SystemClock.elapsedRealtime();
        Probe76.Decoded d = Probe76.decode("conv", file.getPath());
        byte[] rgb = Measure83.rgbOf(d.bitmap);
        row.ms = SystemClock.elapsedRealtime() - t;
        row.codec = "ImageDecoder conv";
        row.colour = Probe76.describe(Probe76.primaryColour(Files.readAllBytes(file.toPath())));
        row.note = "header " + Probe76.name(d.header) + ", bitmap " + Probe76.name(d.decoded) + " " + d.config + ", gainmap " + d.gainmap;
        row.w = d.bitmap.getWidth(); row.h = d.bitmap.getHeight();
        d.bitmap.recycle();
        row.reduce(rgb);
    }

    // ---- The HEIF ------------------------------------------------------------------------------------------------------

    // The coding of the first hvcC in the file (every tile of these files shares it): chroma format and luma bit depth.
    static int[] coding(byte[] f) {
        Probe.Heif.Box meta = Probe.Heif.one(f, 0, f.length, "meta");
        Probe.Heif.Box iprp = Probe.Heif.one(f, meta.body + 4, meta.end, "iprp");
        Probe.Heif.Box ipco = Probe.Heif.one(f, iprp.body, iprp.end, "ipco");
        Probe.Heif.Box hvcC = Probe.Heif.one(f, ipco.body, ipco.end, "hvcC");
        return new int[] { f[hvcC.body + 16] & 3, (f[hvcC.body + 17] & 7) + 8 };
    }

    // The colour box ADR 0003's reader reads: the primary's nclx, or, where the primary has none (a grid whose colour is
    // on its tiles, as cameras write it), the first tile's. An ICC profile is taken as its values, or as Display P3 when
    // it says so. Without nclx, the matrix and range the decoder reports from the stream, else BT.601 full.
    static Tone161.Colour colour(byte[] f, Planes p) {
        Tone161.Colour c = new Tone161.Colour();
        int[] box = itemColour(f, primary(f));
        String where = "primary";
        if (box == null) { int tile = firstTile(f); if (tile >= 0) { box = itemColour(f, tile); where = "tile"; } }
        if (box != null && box.length == 4) {
            c.primaries = box[0]; c.transfer = box[1]; c.matrix = box[2]; c.full = box[3] != 0; c.from = "nclx on " + where;
        } else {
            if (box != null && box.length == 1) { c.primaries = box[0] == 12 ? 12 : 2; c.from = "icc on " + where + (box[0] == 12 ? ", Display P3" : ""); }
            if (p.standard > 0) c.matrix = p.standard == MediaFormat.COLOR_STANDARD_BT709 ? 1 : p.standard == MediaFormat.COLOR_STANDARD_BT2020 ? 9 : 6;
            if (p.range > 0) c.full = p.range == MediaFormat.COLOR_RANGE_FULL;
            if (p.standard > 0 || p.range > 0) c.from += (box == null ? "" : ", ") + "the stream's " + p.standard + "/" + p.range;
        }
        c.coefficients();
        return c;
    }

    static int primary(byte[] f) {
        Probe.Heif.Box meta = Probe.Heif.one(f, 0, f.length, "meta");
        Probe.Heif.Box pitm = Probe.Heif.one(f, meta.body + 4, meta.end, "pitm");
        return f[pitm.body] == 0 ? Probe.Heif.u16(f, pitm.body + 4) : (int) Probe.Heif.u32(f, pitm.body + 4);
    }

    static int firstTile(byte[] f) {
        Probe.Heif.Box meta = Probe.Heif.one(f, 0, f.length, "meta");
        Probe.Heif.Box iref = Probe.Heif.one(f, meta.body + 4, meta.end, "iref");
        if (iref == null) return -1;
        boolean wide = f[iref.body] != 0;
        int primary = primary(f);
        for (Probe.Heif.Box r : Probe.Heif.children(f, iref.body + 4, iref.end)) {
            if (!r.type.equals("dimg")) continue;
            int[] p = { r.body };
            int from = (int) Probe.Heif.read(f, p, wide ? 4 : 2);
            int n = (int) Probe.Heif.read(f, p, 2);
            if (from == primary && n > 0) return (int) Probe.Heif.read(f, p, wide ? 4 : 2);
        }
        return -1;
    }

    // An item's colr: {primaries, transfer, matrix, full} for nclx (nclx winning), {12} for an ICC profile naming Display
    // P3 in its description, {2} for any other, null for none.
    static int[] itemColour(byte[] f, int item) {
        Probe.Heif.Box meta = Probe.Heif.one(f, 0, f.length, "meta");
        Probe.Heif.Box iprp = Probe.Heif.one(f, meta.body + 4, meta.end, "iprp");
        Probe.Heif.Box ipco = Probe.Heif.one(f, iprp.body, iprp.end, "ipco");
        Probe.Heif.Box ipma = Probe.Heif.one(f, iprp.body, iprp.end, "ipma");
        List<Probe.Heif.Box> props = Probe.Heif.children(f, ipco.body, ipco.end);
        int v = f[ipma.body], flags = f[ipma.body + 3];
        int[] p = { ipma.body + 4 };
        int count = (int) Probe.Heif.read(f, p, 4);
        int[] found = null;
        for (int e = 0; e < count; e++) {
            int id = (int) Probe.Heif.read(f, p, v < 1 ? 2 : 4);
            int n = f[p[0]++] & 255;
            for (int k = 0; k < n; k++) {
                int index = (flags & 1) != 0 ? (int) (Probe.Heif.read(f, p, 2) & 0x7fff) : f[p[0]++] & 0x7f;
                if (id != item || index == 0) continue;
                Probe.Heif.Box b = props.get(index - 1);
                if (!b.type.equals("colr")) continue;
                String kind = new String(f, b.body, 4, StandardCharsets.US_ASCII);
                if (kind.equals("nclx")) found = new int[] { Probe.Heif.u16(f, b.body + 4), Probe.Heif.u16(f, b.body + 6), Probe.Heif.u16(f, b.body + 8), f[b.body + 10] & 0x80 };
                else if (found == null) {
                    String profile = new String(f, b.body + 4, Math.max(0, b.end - b.body - 4), StandardCharsets.ISO_8859_1);
                    found = new int[] { profile.contains("P3") ? 12 : 2 };
                }
            }
        }
        return found;
    }

    // ---- Decoding --------------------------------------------------------------------------------------------------------

    /** The decoded picture's samples, at the depth and subsampling the decoder handed back. */
    static final class Planes {
        int w, h, depth, cw, ch, sx, sy, standard = -1, range = -1, transfer = -1;
        short[] y, cb, cr;
        void make(int w, int h, int depth, int sx, int sy) {
            this.w = w; this.h = h; this.depth = depth; this.sx = sx; this.sy = sy;
            cw = (w + (1 << sx) - 1) >> sx; ch = (h + (1 << sy) - 1) >> sy;
            y = new short[w * h]; cb = new short[cw * ch]; cr = new short[cw * ch];
        }
    }

    // Each tile decoded by the decoder named, asked for the colour format given, and put in its place (Probe.planes, at
    // any depth and subsampling the decoder gives back).
    static Planes planes(Probe.Heif h, String codecName, int colourFormat, Row row) throws Exception {
        Probe.Heif.Item first = h.tiles.get(0);
        int max = 0;
        for (Probe.Heif.Item t : h.tiles) max = Math.max(max, t.data.length + t.sets.length + 64);
        MediaFormat format = MediaFormat.createVideoFormat("video/hevc", first.w, first.h);
        format.setByteBuffer("csd-0", ByteBuffer.wrap(first.sets));
        format.setInteger(MediaFormat.KEY_COLOR_FORMAT, colourFormat);
        format.setInteger(MediaFormat.KEY_MAX_INPUT_SIZE, max);
        MediaCodec codec = MediaCodec.createByCodecName(codecName);
        Planes p = new Planes();
        try {
            codec.configure(format, null, null, 0);
            codec.start();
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
                int o = codec.dequeueOutputBuffer(info, 5000);
                if (o == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) continue;
                if (o < 0) {
                    if (System.nanoTime() - idle > 15_000_000_000L) throw new IllegalStateException("codec stalled at " + got + " of " + n);
                    continue;
                }
                idle = System.nanoTime();
                if (info.size > 0) {
                    int index = (int) (info.presentationTimeUs / 1000);
                    MediaFormat of = codec.getOutputFormat();
                    if (p.y == null) describe(of, row, p);
                    Image img = codec.getOutputImage(o);
                    if (img != null) { place(p, img, h, index % h.columns * first.w, index / h.columns * first.h, row); img.close(); }
                    else placeBuffer(p, codec.getOutputBuffer(o), of, h, index % h.columns * first.w, index / h.columns * first.h, first, row);
                    got++;
                }
                codec.releaseOutputBuffer(o, false);
                if ((info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) break;
            }
            codec.stop();
            if (got < n) throw new IllegalStateException("codec gave " + got + " of " + n + " tiles");
            return p;
        } finally {
            codec.release();
        }
    }

    static void describe(MediaFormat of, Row row, Planes p) {
        if (of.containsKey(MediaFormat.KEY_COLOR_STANDARD)) p.standard = of.getInteger(MediaFormat.KEY_COLOR_STANDARD);
        if (of.containsKey(MediaFormat.KEY_COLOR_RANGE)) p.range = of.getInteger(MediaFormat.KEY_COLOR_RANGE);
        if (of.containsKey(MediaFormat.KEY_COLOR_TRANSFER)) p.transfer = of.getInteger(MediaFormat.KEY_COLOR_TRANSFER);
        row.note = "output colour format " + (of.containsKey(MediaFormat.KEY_COLOR_FORMAT) ? of.getInteger(MediaFormat.KEY_COLOR_FORMAT) : -1)
            + ", standard " + p.standard + ", range " + p.range + ", transfer " + p.transfer;
    }

    static void place(Planes p, Image img, Probe.Heif h, int ox, int oy, Row row) {
        int fmt = img.getFormat();
        int depth = fmt == IMAGE_P010 ? 10 : 8, sx = fmt == IMAGE_444 ? 0 : 1, sy = fmt == IMAGE_420 || fmt == IMAGE_P010 ? 1 : 0;
        if (fmt != IMAGE_420 && fmt != IMAGE_P010 && fmt != IMAGE_422 && fmt != IMAGE_444) throw new IllegalStateException("image format 0x" + Integer.toHexString(fmt));
        if (p.y == null) {
            p.make(h.width, h.height, depth, sx, sy);
            row.note += ", image format 0x" + Integer.toHexString(fmt) + ", " + depth + "-bit samples back";
        }
        Rect crop = img.getCropRect();
        Image.Plane[] planes = img.getPlanes();
        int tw = crop.width(), th = crop.height();
        boolean wide = depth > 8;
        copy(planes[0], crop.left, crop.top, tw, th, wide, p.y, p.w, ox, oy, p.w, p.h);
        copy(planes[1], crop.left >> sx, crop.top >> sy, (tw + (1 << sx) - 1) >> sx, (th + (1 << sy) - 1) >> sy, wide, p.cb, p.cw, ox >> sx, oy >> sy, p.cw, p.ch);
        copy(planes[2], crop.left >> sx, crop.top >> sy, (tw + (1 << sx) - 1) >> sx, (th + (1 << sy) - 1) >> sy, wide, p.cr, p.cw, ox >> sx, oy >> sy, p.cw, p.ch);
    }

    static void copy(Image.Plane plane, int left, int top, int w, int h, boolean wide, short[] to, int stride, int ox, int oy, int W, int H) {
        ByteBuffer b = plane.getBuffer().order(ByteOrder.LITTLE_ENDIAN);
        int rs = plane.getRowStride(), ps = plane.getPixelStride();
        for (int r = 0; r < h && oy + r < H; r++)
            for (int c = 0; c < w && ox + c < W; c++) {
                int at = (top + r) * rs + (left + c) * ps;
                to[(oy + r) * stride + ox + c] = wide ? (short) ((b.getShort(at) & 0xffff) >>> 6) : (short) (b.get(at) & 255);
            }
    }

    // Where a decoder gives no Image: the buffer laid out as its colour format says (NV12, I420 or P010).
    static void placeBuffer(Planes p, ByteBuffer b, MediaFormat of, Probe.Heif h, int ox, int oy, Probe.Heif.Item tile, Row row) {
        b = b.duplicate().order(ByteOrder.LITTLE_ENDIAN);
        int fmt = of.getInteger(MediaFormat.KEY_COLOR_FORMAT);
        boolean wide = fmt == COLOR_P010;
        if (fmt != 21 && fmt != 19 && !wide) throw new IllegalStateException("no Image, buffer colour format " + fmt);
        int bytes = wide ? 2 : 1;
        int stride = of.containsKey(MediaFormat.KEY_STRIDE) ? of.getInteger(MediaFormat.KEY_STRIDE) : tile.w * bytes;
        int slice = of.containsKey(MediaFormat.KEY_SLICE_HEIGHT) ? of.getInteger(MediaFormat.KEY_SLICE_HEIGHT) : tile.h;
        if (p.y == null) { p.make(h.width, h.height, wide ? 10 : 8, 1, 1); row.note += ", no Image, buffer format " + fmt + ", " + (wide ? 10 : 8) + "-bit samples back"; }
        int base = b.position();
        for (int r = 0; r < tile.h && oy + r < p.h; r++)
            for (int c = 0; c < tile.w && ox + c < p.w; c++) p.y[(oy + r) * p.w + ox + c] = sample(b, base + r * stride + c * bytes, wide);
        int chroma = base + stride * slice;
        for (int r = 0; r < (tile.h + 1) / 2 && (oy >> 1) + r < p.ch; r++)
            for (int c = 0; c < (tile.w + 1) / 2 && (ox >> 1) + c < p.cw; c++) {
                int i = ((oy >> 1) + r) * p.cw + (ox >> 1) + c;
                if (fmt == 19) {
                    int q = chroma + r * (stride / 2) + c;
                    p.cb[i] = sample(b, q, false);
                    p.cr[i] = sample(b, q + (stride / 2) * (slice / 2), false);
                } else {
                    int q = chroma + r * stride + c * 2 * bytes;
                    p.cb[i] = sample(b, q, wide);
                    p.cr[i] = sample(b, q + bytes, wide);
                }
            }
    }

    static short sample(ByteBuffer b, int at, boolean wide) { return wide ? (short) ((b.getShort(at) & 0xffff) >>> 6) : (short) (b.get(at) & 255); }

    // The samples into sRGB, upright, each chroma sample repeated over its block.
    static byte[] rgb(Planes p, Probe.Heif h, Tone161.Colour c) {
        Probe.Upright u = new Probe.Upright(p.w, p.h, h.quarters, h.mirror);
        byte[] rgb = new byte[u.w * u.h * 3];
        double[] scratch = new double[3];
        int[] at = new int[2];
        int o = 0;
        boolean straight = h.quarters == 0 && h.mirror < 0;
        for (int y = 0; y < u.h; y++)
            for (int x = 0; x < u.w; x++) {
                int cx = x, cy = y;
                if (!straight) { u.coded(x, y, at); cx = at[0]; cy = at[1]; }
                int ci = (cy >> p.sy) * p.cw + (cx >> p.sx);
                Tone161.pixel(p.y[cy * p.w + cx], p.cb[ci], p.cr[ci], p.depth, c, scratch, rgb, o);
                o += 3;
            }
        return rgb;
    }

    // ---- Records ---------------------------------------------------------------------------------------------------------

    final class Row {
        final String rel, sha256;
        String error, codec = "", colour = "", coding = "", note = "";
        long ms = -1, codecMs = -1, reduceMs = -1;
        int w, h, ww, wh;
        byte[] work;
        Row(String rel, String sha256) { this.rel = rel; this.sha256 = sha256; }
        void reduce(byte[] rgb) {
            long t = SystemClock.elapsedRealtime();
            int[] fit = Pixels83.fit(w, h, 512);
            ww = fit[0]; wh = fit[1];
            work = Math.max(w, h) <= 512 ? rgb : Pixels83.resize(rgb, w, h, ww, wh);
            reduceMs = SystemClock.elapsedRealtime() - t;
        }
        String tsv() {
            return String.join("\t", rel, error == null ? "ok" : "error: " + error, String.valueOf(w), String.valueOf(h), String.valueOf(ms),
                String.valueOf(codecMs), String.valueOf(reduceMs), codec, coding, colour, note.replace('\t', ' '), sha256);
        }
    }

    final class Records implements AutoCloseable {
        final PrintWriter w;
        Records(String route) throws Exception {
            File f = new File(out, route + "/records.tsv");
            f.getParentFile().mkdirs();
            w = new PrintWriter(new FileOutputStream(f), true);
            w.println("file\tstatus\tw\th\tms\tcodec ms\treduce ms\tcodec\tcoding\tcolour\tnote\tsha256");
        }
        void add(Row r) {
            w.println(r.tsv());
            say(r.rel + " | " + r.codec + " | " + (r.error == null ? r.w + "x" + r.h + " " + r.ms + " ms | " + r.colour + " | " + r.note : "ERROR " + r.error));
            r.work = null;
        }
        @Override public void close() { w.close(); }
    }

    void write(String route, Row row) throws Exception {
        File f = new File(out, route + "/" + row.rel + ".work.gz");
        f.getParentFile().mkdirs();
        try (OutputStream o = new GZIPOutputStream(new FileOutputStream(f), 1 << 16)) {
            o.write(Measure83.le(row.w)); o.write(Measure83.le(row.h)); o.write(Measure83.le(row.ww)); o.write(Measure83.le(row.wh));
            o.write(row.work);
        }
    }

    // ---- Small things ----------------------------------------------------------------------------------------------------

    boolean late(String rel) {
        if (SystemClock.elapsedRealtime() < deadline) return false;
        say("out of time at " + rel + " after " + minutes() + " min");
        return true;
    }

    String minutes() { return String.format(Locale.ROOT, "%.1f", (SystemClock.elapsedRealtime() - started) / 60000.0); }

    void say(String s) { Log.i(TAG, s); log.println(minutes() + " min | " + s); }

    static String stack(Throwable t) { StringWriter w = new StringWriter(); t.printStackTrace(new PrintWriter(w)); return w.toString(); }
}
