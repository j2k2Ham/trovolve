// Issue #83: Trovolve's Android route for pictures (ADR 0003), measured on a real phone in Firebase Test Lab.
//
// The decoding is the emulator's own code, unchanged: Probe.java (issue #73: the HEIF reader, the YCbCr made into RGB
// as libheif does, turned upright, Display P3 to sRGB by the matrix), Probe76.java (issue #76: ImageDecoder asked for no
// colour space, a post-processor, Android's conversion to sRGB, and ADR 0003's guard) and Probe84.java (issue #84: the
// HEVC decoders and what each makes of a tile). The workflow copies them in beside this file, adding only a package
// line. What is new here is only what an emulator run did on its host:
//   - the reader's tiles go to the HEVC decoder ADR 0003 names: the software one, found by its properties
//     (Probe84.softwareHevc's rule), not the first one listed, which on a real phone is the maker's hardware decoder;
//   - each picture is reduced to 512 on its long side here, by Pixels83 (Trovolve's Pixels.Resize in Java), so that only
//     what Trovolve measures comes back; the workflow takes Trovolve's measures from it with Trovolve's own code;
//   - the nclx twins are made here from the originals (Nclx83, nclx/make_nclx.py in Java) and checked by checksum;
//   - time, and the process's memory at its peak while each picture is decoded and reduced.
//
// Pictures come in one zip Test Lab pushes to /data/local/tmp/trovolve-83.zip; everything goes to the app's own
// external folder, m83/, which Test Lab brings back:
//   about.txt codecs.txt tiles.txt log.txt done.txt
//   <part>/records.tsv, and <part>/<path in the set>.work.gz for each picture: width and height whole, width and height
//   reduced (little-endian int32), then the reduced RGB, row by row, upright, sRGB.
// The parts, most needed first, each picture started only while there is time left (the instrumentation argument
// "minutes"); last, if there is time, issue #84's tiles through every HEVC decoder (tiles.txt). A slow phone can be
// given twins=false, hardware=false and fallback=p3 (the originals and the 12-1-6 twins only), as every faster phone
// shows the twins' and the hardware decoder's results to be the same on every phone. The order is big, then route
// (with hardware and twins), then fallback:
//   route     the 179 pictures through ADR 0003's route: a HEIC through the reader and the software decoder; any other
//             picture through ImageDecoder, the converting way (Probe76's conv)
//   hardware  each HEIC original's tiles through the maker's hardware HEVC decoder too: its YCbCr against the software
//             decoder's, and its time (no pictures written)
//   twins     the 204 nclx twins through the reader: each twin's HEVC data is checked byte for byte against its
//             original's and, being the same, its decoded YCbCr is the original's (HEVC decoding is exact: the emulator's
//             reader gave the very same measures on API 30, 34 and 36); only the colour handling differs
//   big       a 48-megapixel iPhone-shaped HEIC through the reader, and through ImageDecoder
//   fallback  the HEIC originals and twins through ImageDecoder, the converting way, and the P3 twins through the guard
//             after it (Probe76's guard): ADR 0003's fallback, and the colour space the maker's decoder reports
package com.lostcreekforge.trovolve.probe;

import android.app.ActivityManager;
import android.content.Context;
import android.graphics.Bitmap;
import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaFormat;
import android.media.Image;
import android.os.Build;
import android.os.Bundle;
import android.os.Debug;
import android.os.Looper;
import android.os.SystemClock;
import android.util.Log;

import androidx.test.ext.junit.runners.AndroidJUnit4;
import androidx.test.platform.app.InstrumentationRegistry;

import org.junit.Test;
import org.junit.runner.RunWith;

import java.io.BufferedReader;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.FileReader;
import java.io.InputStream;
import java.io.OutputStream;
import java.io.PrintWriter;
import java.io.StringWriter;
import java.nio.ByteBuffer;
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
public class Measure83 {
    static final String TAG = "Trovolve83";
    static final String PACK = "/data/local/tmp/trovolve-83.zip";
    static final String[] TWINS = { "12-1-6", "12-13-6", "1-13-6" };

    File out, set;
    long started, deadline;
    boolean twinsOn, hardwareOn, fallbackAll;
    PrintWriter log;
    final Peak peak = new Peak();

    @Test
    public void measure() throws Exception {
        // MediaCodec wants a looper on the thread that makes it, as in Probe.main.
        if (Looper.myLooper() == null) Looper.prepare();
        Context context = InstrumentationRegistry.getInstrumentation().getTargetContext();
        Bundle args = InstrumentationRegistry.getArguments();
        started = SystemClock.elapsedRealtime();
        deadline = started + Long.parseLong(args.getString("minutes", "36")) * 60_000L;
        // A slow phone can leave out what every other phone shows is the same everywhere (see the comment at the top).
        twinsOn = !"false".equals(args.getString("twins"));
        hardwareOn = !"false".equals(args.getString("hardware"));
        fallbackAll = !"p3".equals(args.getString("fallback"));
        out = new File(context.getExternalFilesDir(null), "m83");
        deleteAll(out);
        assertTrue(out.mkdirs());
        set = new File(context.getFilesDir(), "set83");
        deleteAll(set);
        log = new PrintWriter(new FileOutputStream(new File(out, "log.txt")), true);
        peak.start();
        try {
            about(context);
            say("options: twins " + twinsOn + ", hardware " + hardwareOn + ", fallback " + (fallbackAll ? "all" : "originals and 12-1-6"));
            codecs();
            unpack();
            List<String> route = lines(new File(set, "route.txt"));
            makeTwins();
            bigPart();
            routePart(route);
            fallbackPart(route);
            if (!late("tiles", "the first")) tiles();
            write(new File(out, "done.txt"), "done in " + minutes() + " min\n");
            say("done in " + minutes() + " min");
        } catch (Throwable t) {
            say("STOPPED: " + stack(t));
            throw t;
        } finally {
            peak.stop();
            log.close();
        }
    }

    // ---- What the phone is ----------------------------------------------------------------------------------------

    void about(Context context) throws Exception {
        ActivityManager am = (ActivityManager) context.getSystemService(Context.ACTIVITY_SERVICE);
        ActivityManager.MemoryInfo mi = new ActivityManager.MemoryInfo();
        am.getMemoryInfo(mi);
        StringBuilder s = new StringBuilder();
        s.append("manufacturer ").append(Build.MANUFACTURER).append('\n')
            .append("model ").append(Build.MODEL).append('\n')
            .append("device ").append(Build.DEVICE).append('\n')
            .append("hardware ").append(Build.HARDWARE).append('\n')
            .append("soc ").append(Build.VERSION.SDK_INT >= 31 ? Build.SOC_MANUFACTURER + " " + Build.SOC_MODEL : "?").append('\n')
            .append("release ").append(Build.VERSION.RELEASE).append(" sdk ").append(Build.VERSION.SDK_INT).append('\n')
            .append("fingerprint ").append(Build.FINGERPRINT).append('\n')
            .append("abis ").append(String.join(",", Build.SUPPORTED_ABIS)).append('\n')
            .append("ram MB ").append(mi.totalMem >> 20).append('\n')
            .append("available MB at start ").append(mi.availMem >> 20).append('\n')
            .append("low-memory threshold MB ").append(mi.threshold >> 20).append('\n')
            .append("memoryClass MB ").append(am.getMemoryClass()).append('\n')
            .append("largeMemoryClass MB ").append(am.getLargeMemoryClass()).append('\n')
            .append("java heap max MB (largeHeap) ").append(Runtime.getRuntime().maxMemory() >> 20).append('\n')
            .append("low-RAM device ").append(am.isLowRamDevice()).append('\n')
            .append("cpus ").append(Runtime.getRuntime().availableProcessors()).append('\n');
        write(new File(out, "about.txt"), s.toString());
        say("about: " + Build.MANUFACTURER + " " + Build.MODEL + ", Android " + Build.VERSION.RELEASE + ", " + (mi.totalMem >> 20) + " MB");
    }

    void codecs() throws Exception {
        StringWriter w = new StringWriter();
        java.io.PrintStream old = System.out;
        java.io.ByteArrayOutputStream bytes = new java.io.ByteArrayOutputStream();
        System.setOut(new java.io.PrintStream(bytes, true));
        try { Probe84.codecs(); } finally { System.setOut(old); }
        String text = bytes.toString("UTF-8");
        String soft = softwareHevcName(), hard = hardwareHevcName();
        text += "chosen for the reader (ADR 0003): " + soft + "\nhardware decoder compared: " + hard + "\n";
        write(new File(out, "codecs.txt"), text);
        say("codecs: software " + soft + ", hardware " + hard);
    }

    // ADR 0003's decoder for the reader, by Probe84.softwareHevc's rule: software-only and not an alias.
    static String softwareHevcName() {
        for (MediaCodecInfo info : Probe84.hevcDecoders())
            if (info.isSoftwareOnly() && !info.isAlias()) return info.getName();
        return null;
    }

    static String hardwareHevcName() {
        for (MediaCodecInfo info : Probe84.hevcDecoders())
            if (info.isHardwareAccelerated() && !info.isAlias()) return info.getName();
        return null;
    }

    // ---- The pictures -----------------------------------------------------------------------------------------------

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
        // Every file checked against the pack's own sums.
        int checked = 0;
        for (String line : lines(new File(set, "SHA256SUMS"))) {
            String sum = line.substring(0, 64), rel = line.substring(66);
            String got = sha256(Files.readAllBytes(new File(set, rel).toPath()));
            if (!got.equalsIgnoreCase(sum)) throw new IllegalStateException(rel + " arrived changed: " + got);
            checked++;
        }
        say("unpacked " + n + " files, " + checked + " checked by SHA-256, in " + (SystemClock.elapsedRealtime() - t) / 1000 + " s");
    }

    void makeTwins() throws Exception {
        Map<String, String> sums = new HashMap<>();
        for (String line : lines(new File(set, "NCLX-SHA256SUMS"))) sums.put(line.substring(66), line.substring(0, 64));
        int made = 0;
        File[] originals = new File(set, "originals").listFiles((d, n) -> n.startsWith("IMG_") && n.toUpperCase(Locale.ROOT).endsWith(".HEIC"));
        Arrays.sort(originals);
        for (File original : originals) {
            byte[] data = Files.readAllBytes(original.toPath());
            for (String v : TWINS) {
                String[] p = v.split("-");
                byte[] twin = Nclx83.rewrite(data, Integer.parseInt(p[0]), Integer.parseInt(p[1]), Integer.parseInt(p[2]));
                String rel = v + "/" + original.getName();
                if (!sha256(twin).equalsIgnoreCase(sums.get(rel))) throw new IllegalStateException("twin " + rel + " is not nclx/make_nclx.py's");
                File f = new File(set, "nclx/" + rel);
                f.getParentFile().mkdirs();
                Files.write(f.toPath(), twin);
                made++;
            }
        }
        if (made != sums.size()) throw new IllegalStateException(made + " twins made, " + sums.size() + " in NCLX-SHA256SUMS");
        say("made " + made + " nclx twins, each as nclx/make_nclx.py makes it");
    }

    void tiles() throws Exception {
        File[] files = new File(set, "tiles").listFiles();
        if (files == null) return;
        Arrays.sort(files);
        java.io.PrintStream old = System.out;
        java.io.ByteArrayOutputStream bytes = new java.io.ByteArrayOutputStream();
        System.setOut(new java.io.PrintStream(bytes, true));
        try { for (File f : files) Probe84.tiles(f.getPath()); } finally { System.setOut(old); }
        write(new File(out, "tiles.txt"), bytes.toString("UTF-8").replace(set.getPath() + "/", ""));
        say("tiles: " + files.length + " files through every HEVC decoder");
    }

    // ---- route, hardware and twins --------------------------------------------------------------------------------------

    void routePart(List<String> route) throws Exception {
        Records records = new Records("route"), hardware = new Records("hardware"), twins = new Records("twins");
        String soft = softwareHevcName(), hard = hardwareHevcName();
        int done = 0;
        for (String rel : route) {
            if (late("route", rel)) break;
            File file = new File(set, rel);
            byte[] bytes = Files.readAllBytes(file.toPath());
            boolean heic = rel.toUpperCase(Locale.ROOT).endsWith(".HEIC");
            Row row = records.row(rel, bytes);
            Probe.Heif h = null;
            Probe.Planes planes = null;
            try {
                if (heic) {
                    h = Probe.Heif.read(bytes);
                    row.colour = h.p3 ? "p3" : "values";
                    long[] codecMs = new long[1];
                    peak.reset();
                    long t = SystemClock.elapsedRealtime();
                    planes = planes(h, soft, codecMs);
                    byte[] rgb = upright(planes, h, h.p3);
                    row.ms = SystemClock.elapsedRealtime() - t;
                    row.codecMs = codecMs[0];
                    row.codec = soft;
                    finish(row, rgb, h, planes);
                    writeWork("route", rel, row);
                } else {
                    peak.reset();
                    long t = SystemClock.elapsedRealtime();
                    Probe76.Decoded d = Probe76.decode("conv", file.getPath());
                    byte[] rgb = rgbOf(d.bitmap);
                    row.ms = SystemClock.elapsedRealtime() - t;
                    row.codec = "ImageDecoder conv";
                    row.header = Probe76.name(d.header);
                    row.bitmap = Probe76.name(d.decoded) + " " + d.config;
                    row.w = d.bitmap.getWidth(); row.h = d.bitmap.getHeight();
                    d.bitmap.recycle();
                    row.reduce(rgb, peak);
                    writeWork("route", rel, row);
                }
            } catch (Throwable ex) {
                row.error = oneLine(ex);
            }
            records.add(row);
            done++;
            if (heic && planes != null && rel.startsWith("originals/")) {
                if (hardwareOn && hard != null && !late("hardware", rel)) hardware.add(hardwareRow(rel, bytes, h, planes, hard));
                if (twinsOn && rel.contains("/IMG_") && !late("twins", rel)) for (String v : TWINS) twins.add(twinRow(v, file.getName(), h, planes));
            }
        }
        records.close(); hardware.close(); twins.close();
        say("route: " + done + " of " + route.size() + " pictures, " + records.errors + " errors; hardware " + hardware.count + "; twins " + twins.count);
    }

    // The original's tiles through the maker's hardware decoder: is its YCbCr the software decoder's?
    Row hardwareRow(String rel, byte[] bytes, Probe.Heif h, Probe.Planes soft, String hard) {
        Row row = new Row(rel, bytes);
        try {
            long[] codecMs = new long[1];
            Probe.Planes p = planes(h, hard, codecMs);
            row.codecMs = codecMs[0];
            row.codec = hard;
            int diff = differ(soft.y, p.y) + differ(soft.cb, p.cb) + differ(soft.cr, p.cr);
            row.note = diff == 0 ? "same YCbCr as the software decoder" : diff + " of " + (soft.y.length + soft.cb.length * 2) + " samples differ, at most " + most(soft, p);
            row.w = p.w; row.h = p.h;
        } catch (Throwable ex) {
            row.error = oneLine(ex);
        }
        return row;
    }

    // A twin through the reader: its HEVC data the original's, so its YCbCr the original's; its own colour box read.
    Row twinRow(String variant, String name, Probe.Heif original, Probe.Planes planes) {
        String rel = "nclx/" + variant + "/" + name;
        Row row;
        try {
            byte[] bytes = Files.readAllBytes(new File(set, rel).toPath());
            row = new Row(rel, bytes);
            try {
                Probe.Heif h = Probe.Heif.read(bytes);
                if (!sameCoding(original, h)) throw new IllegalStateException("its HEVC data is not its original's");
                row.colour = h.p3 ? "p3" : "values";
                row.codec = "the original's YCbCr (same HEVC data)";
                peak.reset();
                long t = SystemClock.elapsedRealtime();
                byte[] rgb = upright(planes, h, h.p3);
                row.ms = SystemClock.elapsedRealtime() - t;
                finish(row, rgb, h, planes);
                writeWork("twins", rel, row);
            } catch (Throwable ex) {
                row.error = oneLine(ex);
            }
        } catch (Throwable ex) {
            row = new Row(rel, new byte[0]);
            row.error = oneLine(ex);
        }
        return row;
    }

    static boolean sameCoding(Probe.Heif a, Probe.Heif b) {
        if (a.width != b.width || a.height != b.height || a.columns != b.columns || a.quarters != b.quarters || a.mirror != b.mirror || a.tiles.size() != b.tiles.size()) return false;
        for (int i = 0; i < a.tiles.size(); i++)
            if (!Arrays.equals(a.tiles.get(i).data, b.tiles.get(i).data) || !Arrays.equals(a.tiles.get(i).sets, b.tiles.get(i).sets)) return false;
        return true;
    }

    // ---- big: 48 megapixels ------------------------------------------------------------------------------------------

    void bigPart() throws Exception {
        Records records = new Records("big");
        File[] files = new File(set, "big").listFiles();
        if (files != null) for (File f : files) {
            String rel = "big/" + f.getName();
            if (late("big", rel)) break;
            byte[] bytes = Files.readAllBytes(f.toPath());
            Row row = records.row(rel, bytes);
            try {
                Probe.Heif h = Probe.Heif.read(bytes);
                row.colour = h.p3 ? "p3" : "values";
                long[] codecMs = new long[1];
                System.gc();
                peak.reset();
                long t = SystemClock.elapsedRealtime();
                Probe.Planes planes = planes(h, softwareHevcName(), codecMs);
                byte[] rgb = upright(planes, h, h.p3);
                row.ms = SystemClock.elapsedRealtime() - t;
                row.codecMs = codecMs[0];
                row.codec = softwareHevcName();
                finish(row, rgb, h, planes);
                writeWork("big", rel, row);
            } catch (Throwable ex) {
                row.error = oneLine(ex);
            }
            records.add(row);
            // The same file through ImageDecoder, the fallback: does a 48-megapixel bitmap fit?
            Row fb = records.row("fallback:" + rel, bytes);
            try {
                System.gc();
                peak.reset();
                long t = SystemClock.elapsedRealtime();
                Probe76.Decoded d = Probe76.decode("conv", f.getPath());
                byte[] rgb = rgbOf(d.bitmap);
                fb.ms = SystemClock.elapsedRealtime() - t;
                fb.codec = "ImageDecoder conv";
                fb.header = Probe76.name(d.header);
                fb.bitmap = Probe76.name(d.decoded) + " " + d.config;
                fb.w = d.bitmap.getWidth(); fb.h = d.bitmap.getHeight();
                d.bitmap.recycle();
                fb.reduce(rgb, peak);
            } catch (Throwable ex) {
                fb.error = oneLine(ex);
            }
            records.add(fb);
        }
        records.close();
        say("big: " + records.count + " records, " + records.errors + " errors");
    }

    // ---- fallback: ImageDecoder on HEIC ---------------------------------------------------------------------------------

    void fallbackPart(List<String> route) throws Exception {
        Records records = new Records("fallback");
        List<String> heic = new ArrayList<>();
        for (String rel : route) if (rel.toUpperCase(Locale.ROOT).endsWith(".HEIC")) heic.add(rel);
        for (String v : TWINS) if (fallbackAll || v.equals("12-1-6")) for (String rel : route)
            if (rel.startsWith("originals/IMG_") && rel.toUpperCase(Locale.ROOT).endsWith(".HEIC")) heic.add("nclx/" + v + "/" + rel.substring("originals/".length()));
        for (String rel : heic) {
            if (late("fallback", rel)) break;
            File file = new File(set, rel);
            byte[] bytes = Files.readAllBytes(file.toPath());
            Row conv = records.row("conv:" + rel, bytes);
            Row guard = null;
            try {
                peak.reset();
                long t = SystemClock.elapsedRealtime();
                Probe76.Decoded d = Probe76.decode("conv", file.getPath());
                byte[] rgb = rgbOf(d.bitmap);
                conv.ms = SystemClock.elapsedRealtime() - t;
                conv.codec = "ImageDecoder conv";
                conv.header = Probe76.name(d.header);
                conv.bitmap = Probe76.name(d.decoded) + " " + d.config + " gainmap " + d.gainmap;
                int[] colour = Probe76.primaryColour(bytes);
                conv.colour = Probe76.describe(colour);
                conv.w = d.bitmap.getWidth(); conv.h = d.bitmap.getHeight();
                conv.reduce(rgb, peak);
                writeWork("fallback/conv", rel, conv);
                // ADR 0003's guard, as Probe76.decode("guard") applies it, on the same decoded bitmap.
                boolean fires = d.header != null && d.header.isSrgb() && colour != null && colour[0] == 12;
                conv.guard = fires ? "yes" : "no";
                if (rel.startsWith("nclx/12-")) {
                    guard = records.row("guard:" + rel, bytes);
                    guard.codec = "ImageDecoder conv, then the guard";
                    guard.header = conv.header; guard.bitmap = conv.bitmap; guard.colour = conv.colour; guard.guard = conv.guard;
                    Bitmap b = d.bitmap;
                    if (fires) { b.setColorSpace(Probe76.P3); b = Probe76.draw(b); }
                    guard.ms = conv.ms;
                    guard.w = b.getWidth(); guard.h = b.getHeight();
                    guard.reduce(rgbOf(b), null);
                    writeWork("fallback/guard", rel, guard);
                    if (b != d.bitmap) b.recycle();
                }
                d.bitmap.recycle();
            } catch (Throwable ex) {
                conv.error = oneLine(ex);
            }
            records.add(conv);
            if (guard != null) records.add(guard);
        }
        records.close();
        say("fallback: " + records.count + " records, " + records.errors + " errors");
    }

    // ---- Decoding ------------------------------------------------------------------------------------------------------

    // Probe.planes with the decoder named, not the first one listed; otherwise line for line the same.
    static Probe.Planes planes(Probe.Heif h, String codecName, long[] ms) throws Exception {
        long start = System.nanoTime();
        Probe.Heif.Item first = h.tiles.get(0);
        int max = 0;
        for (Probe.Heif.Item t : h.tiles) max = Math.max(max, t.data.length + t.sets.length + 64);
        MediaFormat format = MediaFormat.createVideoFormat("video/hevc", first.w, first.h);
        format.setByteBuffer("csd-0", ByteBuffer.wrap(first.sets));
        format.setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);
        format.setInteger(MediaFormat.KEY_MAX_INPUT_SIZE, max);
        MediaCodec codec = MediaCodec.createByCodecName(codecName);
        try {
            codec.configure(format, null, null, 0);
            codec.start();
            Probe.Planes p = new Probe.Planes(h.width, h.height);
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
                if (out < 0) {
                    if (System.nanoTime() - idle > 30_000_000_000L) throw new IllegalStateException("codec stalled at " + got + " of " + n);
                    continue;
                }
                idle = System.nanoTime();
                if (info.size > 0) {
                    Image img = codec.getOutputImage(out);
                    int index = (int) (info.presentationTimeUs / 1000);
                    Probe.place(p, img, index % h.columns * first.w, index / h.columns * first.h);
                    img.close();
                    got++;
                }
                codec.releaseOutputBuffer(out, false);
                if ((info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) break;
            }
            codec.stop();
            if (got < n) throw new IllegalStateException("codec gave " + got + " of " + n + " tiles");
            if (ms != null) ms[0] = (System.nanoTime() - start) / 1_000_000;
            return p;
        } finally {
            codec.release();
        }
    }

    // Probe.writeUpright into memory: the RGB whole, upright, in sRGB.
    static byte[] upright(Probe.Planes p, Probe.Heif h, boolean p3) {
        Probe.Upright u = new Probe.Upright(p.w, p.h, h.quarters, h.mirror);
        byte[] rgb = new byte[u.w * u.h * 3];
        int[] c = new int[3];
        int[] at = new int[2];
        int o = 0;
        for (int y = 0; y < u.h; y++)
            for (int x = 0; x < u.w; x++) {
                u.coded(x, y, at);
                p.rgb(at[0], at[1], true, c);
                if (p3) Probe.p3ToSrgb(c);
                rgb[o++] = (byte) c[0]; rgb[o++] = (byte) c[1]; rgb[o++] = (byte) c[2];
            }
        return rgb;
    }

    void finish(Row row, byte[] rgb, Probe.Heif h, Probe.Planes p) {
        Probe.Upright u = new Probe.Upright(p.w, p.h, h.quarters, h.mirror);
        row.w = u.w; row.h = u.h;
        row.reduce(rgb, peak);
    }

    // Probe76.rgb into memory.
    static byte[] rgbOf(Bitmap bitmap) {
        int width = bitmap.getWidth(), height = bitmap.getHeight();
        byte[] rgb = new byte[width * height * 3];
        int[] row = new int[width];
        int o = 0;
        for (int y = 0; y < height; y++) {
            bitmap.getPixels(row, 0, width, 0, y, width, 1);
            for (int x = 0; x < width; x++) { rgb[o++] = (byte) (row[x] >> 16); rgb[o++] = (byte) (row[x] >> 8); rgb[o++] = (byte) row[x]; }
        }
        return rgb;
    }

    static int differ(byte[] a, byte[] b) {
        if (a.length != b.length) return Math.max(a.length, b.length);
        int n = 0;
        for (int i = 0; i < a.length; i++) if (a[i] != b[i]) n++;
        return n;
    }

    static int most(Probe.Planes a, Probe.Planes b) {
        int m = 0;
        byte[][] x = { a.y, a.cb, a.cr }, y = { b.y, b.cb, b.cr };
        for (int k = 0; k < 3; k++) for (int i = 0; i < Math.min(x[k].length, y[k].length); i++) m = Math.max(m, Math.abs((x[k][i] & 255) - (y[k][i] & 255)));
        return m;
    }

    // ---- Records ----------------------------------------------------------------------------------------------------------

    final class Row {
        final String rel, sha256;
        String error, codec = "", colour = "", header = "", bitmap = "", guard = "", note = "";
        long ms = -1, codecMs = -1, reduceMs = -1, peakMb = -1, baseMb = -1;
        int w, h;
        byte[] work; int ww, wh;

        Row(String rel, byte[] bytes) { this.rel = rel; this.sha256 = sha256(bytes); }

        // Reduced to 512 as Trovolve does (StandIn's Reduce, PictureAnalyzer's), then the peak memory read.
        void reduce(byte[] rgb, Peak peak) {
            long t = SystemClock.elapsedRealtime();
            int[] fit = Pixels83.fit(w, h, 512);
            ww = fit[0]; wh = fit[1];
            work = Math.max(w, h) <= 512 ? rgb : Pixels83.resize(rgb, w, h, ww, wh);
            reduceMs = SystemClock.elapsedRealtime() - t;
            if (peak != null) { peakMb = peak.peakKb() >> 10; baseMb = peak.baseKb() >> 10; }
        }

        String tsv() {
            return String.join("\t", rel, error == null ? "ok" : "error: " + error, String.valueOf(w), String.valueOf(h), String.valueOf(ms),
                String.valueOf(codecMs), String.valueOf(reduceMs), codec, colour, header, bitmap, guard, String.valueOf(peakMb), String.valueOf(baseMb), note, sha256);
        }
    }

    final class Records implements AutoCloseable {
        final PrintWriter w;
        int count, errors;
        Records(String part) throws Exception {
            File f = new File(out, part + "/records.tsv");
            f.getParentFile().mkdirs();
            w = new PrintWriter(new FileOutputStream(f), true);
            w.println("file\tstatus\tw\th\tms\tcodec ms\treduce ms\tcodec\tcolour\theader\tbitmap\tguard\tpeak MB\tbase MB\tnote\tsha256");
        }
        Row row(String rel, byte[] bytes) { return new Row(rel, bytes); }
        void add(Row r) { w.println(r.tsv()); count++; if (r.error != null) errors++; r.work = null; }
        @Override public void close() { w.close(); }
    }

    void writeWork(String part, String rel, Row row) throws Exception {
        File f = new File(out, part + "/" + rel + ".work.gz");
        f.getParentFile().mkdirs();
        try (OutputStream o = new GZIPOutputStream(new FileOutputStream(f), 1 << 16)) {
            o.write(le(row.w)); o.write(le(row.h)); o.write(le(row.ww)); o.write(le(row.wh));
            o.write(row.work);
        }
    }

    // ---- Memory ------------------------------------------------------------------------------------------------------

    // The process's resident memory, read every 10 ms: its peak since the last reset, and what it was then.
    static final class Peak implements Runnable {
        volatile boolean running;
        volatile long peak, base;
        Thread thread;
        void start() { running = true; thread = new Thread(this, "peak"); thread.setDaemon(true); thread.start(); }
        void stop() { running = false; }
        void reset() { base = rssKb(); peak = base; }
        long peakKb() { return Math.max(peak, rssKb()); }
        long baseKb() { return base; }
        @Override public void run() {
            while (running) {
                long r = rssKb();
                if (r > peak) peak = r;
                SystemClock.sleep(10);
            }
        }
        static long rssKb() {
            try (BufferedReader r = new BufferedReader(new FileReader("/proc/self/status"))) {
                for (String line; (line = r.readLine()) != null; )
                    if (line.startsWith("VmRSS:")) return Long.parseLong(line.replaceAll("[^0-9]", ""));
            } catch (Exception ignored) {
                // A reading missed is a reading missed; the next one counts.
            }
            return -1;
        }
    }

    // ---- Small things --------------------------------------------------------------------------------------------------

    boolean late(String part, String rel) {
        if (SystemClock.elapsedRealtime() < deadline) return false;
        say(part + ": out of time at " + rel + " after " + minutes() + " min");
        return true;
    }

    String minutes() { return String.format(Locale.ROOT, "%.1f", (SystemClock.elapsedRealtime() - started) / 60000.0); }

    void say(String s) { Log.i(TAG, s); log.println(minutes() + " min | " + s); }

    static List<String> lines(File f) throws Exception {
        List<String> l = new ArrayList<>();
        for (String s : new String(Files.readAllBytes(f.toPath()), StandardCharsets.UTF_8).split("\n")) if (!s.trim().isEmpty()) l.add(s.trim());
        return l;
    }

    static void write(File f, String s) throws Exception { Files.write(f.toPath(), s.getBytes(StandardCharsets.UTF_8)); }

    static byte[] le(int v) { return new byte[] { (byte) v, (byte) (v >> 8), (byte) (v >> 16), (byte) (v >> 24) }; }

    static String sha256(byte[] b) {
        try {
            StringBuilder s = new StringBuilder();
            for (byte x : MessageDigest.getInstance("SHA-256").digest(b)) s.append(String.format(Locale.ROOT, "%02x", x));
            return s.toString();
        } catch (Exception ex) { throw new IllegalStateException(ex); }
    }

    static String oneLine(Throwable t) { return (t.getClass().getSimpleName() + ": " + t.getMessage()).replace('\n', ' ').replace('\t', ' '); }

    static String stack(Throwable t) { StringWriter w = new StringWriter(); t.printStackTrace(new PrintWriter(w)); return w.toString(); }

    static void deleteAll(File f) {
        File[] children = f.listFiles();
        if (children != null) for (File c : children) deleteAll(c);
        f.delete();
    }
}
