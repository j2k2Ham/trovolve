// Issue #76: the colour space Android 15, 16 and 17's HEIC decoder reports for an nclx HEIC, decoded the way issue #74
// found reads the stand-in set as Magick.NET does on every one of them. Run on the emulator through app_process, as
// android16/Probe16.java is.
//
//   Probe76 try <way> <file>...   each file decoded one way; one line a file:
//       <way> | <file> | header <space> | box <colour box> | ok <w>x<h> <config> <bitmap space> gainmap <b> | guard <yes|no> | <ms> ms
//       or the error in place of "ok ..."
//   Probe76 rgb <way> <file>      width and height as little-endian int32, then RGB in sRGB, upright
//
// The ways:
//   conv    ImageDecoder, software memory, no colour space asked for, a post-processor that changes nothing (so Android
//           16 does not extract the gain map), then Android's own conversion of the bitmap to sRGB (drawn into an sRGB
//           bitmap): issue #74's "decoder's own colour space plus a post-processor".
//   guard   conv, then ADR 0003's guard on the result: when the header (ImageInfo.getColorSpace()) reports sRGB and the
//           primary picture's colour box is nclx naming primaries 12 (P3), the sRGB values are taken as Display P3 and
//           converted to sRGB again (here by Android's ColorSpace conversion, standing in for Trovolve's shared C#
//           matrix conversion). Where the decoder already converted, this converts twice, as Trovolve would.
//   id      ImageDecoder, software memory, sRGB asked for: what Trovolve's Android analyzer does today.
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.ColorSpace;
import android.graphics.ImageDecoder;
import android.graphics.PixelFormat;
import java.io.BufferedOutputStream;
import java.io.File;
import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.OutputStream;
import java.nio.file.Files;

public final class Probe76 {
    static final ColorSpace SRGB = ColorSpace.get(ColorSpace.Named.SRGB);
    static final ColorSpace P3 = ColorSpace.get(ColorSpace.Named.DISPLAY_P3);

    public static void main(String[] args) throws Exception {
        switch (args[0]) {
            case "try":
                for (int i = 2; i < args.length; i++) attempt(args[1], args[i]);
                break;
            case "rgb": rgb(decode(args[1], args[2]).bitmap); break;
            default: throw new IllegalArgumentException(args[0]);
        }
        System.exit(0);
    }

    static final class Decoded {
        Bitmap bitmap; ColorSpace header; ColorSpace decoded; Bitmap.Config config; String box; boolean guard; String gainmap;
    }

    static void attempt(String way, String path) {
        long start = System.nanoTime();
        String box = "?";
        try {
            box = describe(primaryColour(Files.readAllBytes(new File(path).toPath())));
            Decoded d = decode(way, path);
            long ms = (System.nanoTime() - start) / 1000000;
            System.out.println(way + " | " + path + " | header " + name(d.header) + " | box " + box + " | ok "
                + d.bitmap.getWidth() + "x" + d.bitmap.getHeight() + " " + d.config + " " + name(d.decoded) + " gainmap " + d.gainmap
                + " | guard " + (d.guard ? "yes" : "no") + " | " + ms + " ms");
        } catch (Throwable ex) {
            System.out.println(way + " | " + path + " | header ? | box " + box + " | " + ex.getClass().getSimpleName() + ": " + ex.getMessage());
        }
    }

    static String name(ColorSpace cs) { return cs == null ? "none" : cs.getName(); }

    static Decoded decode(String way, String path) throws Exception {
        final Decoded d = new Decoded();
        final boolean native_ = !way.equals("id");
        d.bitmap = ImageDecoder.decodeBitmap(ImageDecoder.createSource(new File(path)), (decoder, info, source) -> {
            d.header = info.getColorSpace();
            decoder.setAllocator(ImageDecoder.ALLOCATOR_SOFTWARE);
            if (native_) decoder.setPostProcessor(canvas -> PixelFormat.UNKNOWN);
            else decoder.setTargetColorSpace(SRGB);
        });
        d.decoded = d.bitmap.getColorSpace();
        d.config = d.bitmap.getConfig();
        d.gainmap = hasGainmap(d.bitmap);
        d.bitmap = toSrgb(d.bitmap);
        if (way.equals("guard")) {
            int[] colour = primaryColour(Files.readAllBytes(new File(path).toPath()));
            d.guard = d.header != null && d.header.isSrgb() && colour != null && colour[0] == 12;
            if (d.guard) {
                d.bitmap.setColorSpace(P3);
                d.bitmap = draw(d.bitmap);
            }
        }
        return d;
    }

    static String hasGainmap(Bitmap b) {
        try { return String.valueOf(Bitmap.class.getMethod("hasGainmap").invoke(b)); } catch (Throwable ex) { return "unknown"; }
    }

    static Bitmap toSrgb(Bitmap b) {
        if (b.getConfig() == Bitmap.Config.ARGB_8888 && (b.getColorSpace() == null || b.getColorSpace().equals(SRGB))) {
            return b.isMutable() ? b : b.copy(Bitmap.Config.ARGB_8888, true);
        }
        return draw(b);
    }

    // Android's own conversion: the bitmap drawn into an sRGB one.
    static Bitmap draw(Bitmap b) {
        Bitmap target = Bitmap.createBitmap(b.getWidth(), b.getHeight(), Bitmap.Config.ARGB_8888, false, SRGB);
        new Canvas(target).drawBitmap(b, 0, 0, null);
        return target;
    }

    static String describe(int[] c) {
        if (c == null) return "none";
        if (c.length == 1) return "icc";
        return "nclx " + c[0] + "/" + c[1] + "/" + c[2] + (c[3] != 0 ? " full" : " limited");
    }

    // The primary picture's colour box, as Trovolve's own HEIF reader reads it: null for none, {0} for an ICC profile,
    // {primaries, transfer, matrix, full range} for nclx. When the primary has both, nclx wins (none here has both).
    static int[] primaryColour(byte[] b) {
        int[] meta = find(b, 0, b.length, "meta");
        if (meta == null) return null;
        int s = meta[1] + 4, e = meta[2];
        int[] pitm = find(b, s, e, "pitm"), iprp = find(b, s, e, "iprp");
        if (pitm == null || iprp == null) return null;
        int primary = b[pitm[1]] == 0 ? u(b, pitm[1] + 4, 2) : u(b, pitm[1] + 4, 4);
        int[] ipco = find(b, iprp[1], iprp[2], "ipco"), ipma = find(b, iprp[1], iprp[2], "ipma");
        if (ipco == null || ipma == null) return null;
        java.util.List<int[]> props = new java.util.ArrayList<>();
        for (int p = ipco[1]; p + 8 <= ipco[2]; ) {
            int n = u(b, p, 4);
            props.add(new int[] { p, p + 8, p + n, u(b, p + 4, 4) });
            if (n < 8) break;
            p += n;
        }
        int v = b[ipma[1]] & 0xff, flags = u(b, ipma[1] + 1, 3), count = u(b, ipma[1] + 4, 4), p = ipma[1] + 8;
        int[] found = null;
        for (int i = 0; i < count; i++) {
            int id = u(b, p, v < 1 ? 2 : 4); p += v < 1 ? 2 : 4;
            int c = b[p] & 0xff; p++;
            for (int k = 0; k < c; k++) {
                int index;
                if ((flags & 1) != 0) { index = u(b, p, 2) & 0x7fff; p += 2; } else { index = b[p] & 0x7f; p++; }
                if (id != primary || index == 0 || index > props.size()) continue;
                int[] box = props.get(index - 1);
                if (box[3] != 0x636f6c72) continue; // colr
                String kind = new String(b, box[1], 4, java.nio.charset.StandardCharsets.ISO_8859_1);
                if (kind.equals("nclx")) {
                    found = new int[] { u(b, box[1] + 4, 2), u(b, box[1] + 6, 2), u(b, box[1] + 8, 2), (b[box[1] + 10] & 0x80) };
                } else if (found == null) {
                    found = new int[] { 0 };
                }
            }
        }
        return found;
    }

    static int[] find(byte[] b, int s, int e, String type) {
        for (int p = s; p + 8 <= e; ) {
            long n = u(b, p, 4) & 0xffffffffL; int h = 8;
            if (n == 1) { n = ((long) u(b, p + 8, 4) << 32) | (u(b, p + 12, 4) & 0xffffffffL); h = 16; }
            if (n == 0) n = e - p;
            if (new String(b, p + 4, 4, java.nio.charset.StandardCharsets.ISO_8859_1).equals(type)) return new int[] { p, p + h, (int) Math.min(e, p + n) };
            if (n < 8) return null;
            p += n;
        }
        return null;
    }

    static int u(byte[] b, int p, int size) {
        int v = 0;
        for (int i = 0; i < size; i++) v = (v << 8) | (b[p + i] & 0xff);
        return v;
    }

    static void rgb(Bitmap bitmap) throws Exception {
        int width = bitmap.getWidth(), height = bitmap.getHeight();
        OutputStream out = new BufferedOutputStream(new FileOutputStream(FileDescriptor.out), 1 << 20);
        out.write(new byte[] { (byte) width, (byte) (width >> 8), (byte) (width >> 16), (byte) (width >> 24),
            (byte) height, (byte) (height >> 8), (byte) (height >> 16), (byte) (height >> 24) });
        int[] row = new int[width];
        byte[] rgb = new byte[width * 3];
        for (int y = 0; y < height; y++) {
            bitmap.getPixels(row, 0, width, 0, y, width, 1);
            for (int x = 0; x < width; x++) {
                rgb[x * 3] = (byte) (row[x] >> 16);
                rgb[x * 3 + 1] = (byte) (row[x] >> 8);
                rgb[x * 3 + 2] = (byte) row[x];
            }
            out.write(rgb);
        }
        out.flush();
    }
}
