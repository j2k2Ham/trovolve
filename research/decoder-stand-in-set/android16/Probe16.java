// Issue #74: why Android 16's emulator fails on an iPhone HEIC with a gain map. Run on the emulator through app_process,
// as android/Decode.java is, so that Android's own decoders are measured with no app around them.
//
//   Probe16 methods                  the gain-map members of ImageDecoder, BitmapFactory.Options and Bitmap
//   Probe16 try <way> <file>...      each file decoded one way; one line a file: <way> | <file> | ok ... or the error
//   Probe16 rgb <way> <file>         as android/Decode.java: width and height as little-endian int32, then RGB in sRGB
//
// The ways of decoding:
//   id       ImageDecoder, software memory, sRGB asked for: what Trovolve's Android analyzer does (android/Decode.java)
//   native   ImageDecoder, software memory, no colour space asked for
//   small    ImageDecoder as id, at a quarter of the size
//   ng       ImageDecoder as id, with any setter of ImageDecoder whose name speaks of a gain map called with false
//   lowram   ImageDecoder as id, with MEMORY_POLICY_LOW_RAM, under which hwui does not extract the gain map
//   pp       ImageDecoder as id, with a post-processor that changes nothing, under which hwui does not extract it either
//   ppnative ImageDecoder as native, with the post-processor of pp
//   bf       BitmapFactory.decodeFile, ARGB_8888, sRGB asked for; turned upright by the Exif orientation, as
//            BitmapFactory never turns a picture
//   region   BitmapRegionDecoder, the whole picture as one region, ARGB_8888, sRGB asked for; turned upright as bf
//   mmr      MediaMetadataRetriever.getPrimaryImage, ARGB_8888: the media framework's own HEIF decoder
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.BitmapRegionDecoder;
import android.graphics.Canvas;
import android.graphics.ColorSpace;
import android.graphics.ImageDecoder;
import android.graphics.Matrix;
import android.graphics.PixelFormat;
import android.graphics.Rect;
import android.media.ExifInterface;
import android.media.MediaMetadataRetriever;
import java.io.BufferedOutputStream;
import java.io.File;
import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.OutputStream;
import java.lang.reflect.Field;
import java.lang.reflect.Method;

public final class Probe16 {
    public static void main(String[] args) throws Exception {
        switch (args[0]) {
            case "methods": methods(); break;
            case "try":
                for (int i = 2; i < args.length; i++) attempt(args[1], args[i]);
                break;
            case "rgb": rgb(decode(args[1], args[2])); break;
            default: throw new IllegalArgumentException(args[0]);
        }
        System.exit(0);
    }

    static void methods() {
        Class<?>[] types = { ImageDecoder.class, ImageDecoder.ImageInfo.class, BitmapFactory.Options.class, Bitmap.class };
        for (Class<?> type : types) {
            for (Method m : type.getDeclaredMethods()) {
                if (m.getName().toLowerCase().contains("gainmap")) System.out.println(type.getSimpleName() + " method " + m);
            }
            for (Field f : type.getDeclaredFields()) {
                if (f.getName().toLowerCase().contains("gainmap")) System.out.println(type.getSimpleName() + " field " + f);
            }
        }
    }

    static void attempt(String way, String path) {
        long start = System.nanoTime();
        try {
            Bitmap b = decode(way, path);
            long ms = (System.nanoTime() - start) / 1000000;
            ColorSpace cs = b.getColorSpace();
            System.out.println(way + " | " + path + " | ok " + b.getWidth() + "x" + b.getHeight() + " " + b.getConfig() + " "
                + (cs == null ? "none" : cs.getName()) + " gainmap " + hasGainmap(b) + " " + ms + " ms");
        } catch (Throwable ex) {
            System.out.println(way + " | " + path + " | " + ex.getClass().getSimpleName() + ": " + ex.getMessage());
        }
    }

    static String hasGainmap(Bitmap b) {
        try {
            return String.valueOf(Bitmap.class.getMethod("hasGainmap").invoke(b));
        } catch (Throwable ex) {
            return "unknown";
        }
    }

    static Bitmap decode(String way, String path) throws Exception {
        final ColorSpace srgb = ColorSpace.get(ColorSpace.Named.SRGB);
        switch (way) {
            case "id":
            case "native":
            case "small":
            case "lowram":
            case "pp":
            case "ppnative":
            case "ng": {
                final String w = way;
                final String[] note = new String[1];
                Bitmap b = ImageDecoder.decodeBitmap(ImageDecoder.createSource(new File(path)), (decoder, info, source) -> {
                    decoder.setAllocator(ImageDecoder.ALLOCATOR_SOFTWARE);
                    if (!w.endsWith("native")) decoder.setTargetColorSpace(srgb);
                    if (w.equals("small")) decoder.setTargetSize(info.getSize().getWidth() / 4, info.getSize().getHeight() / 4);
                    if (w.equals("ng")) note[0] = noGainmap(decoder);
                    if (w.equals("lowram")) decoder.setMemorySizePolicy(ImageDecoder.MEMORY_POLICY_LOW_RAM);
                    if (w.startsWith("pp")) decoder.setPostProcessor(canvas -> PixelFormat.UNKNOWN);
                });
                if (note[0] != null) System.err.println(note[0]);
                return b;
            }
            case "bf": {
                BitmapFactory.Options o = new BitmapFactory.Options();
                o.inPreferredConfig = Bitmap.Config.ARGB_8888;
                o.inPreferredColorSpace = srgb;
                Bitmap b = BitmapFactory.decodeFile(path, o);
                if (b == null) throw new IllegalStateException("BitmapFactory gave null");
                return upright(b, path);
            }
            case "region": {
                BitmapRegionDecoder r = BitmapRegionDecoder.newInstance(path, false);
                if (r == null) throw new IllegalStateException("BitmapRegionDecoder gave null");
                BitmapFactory.Options o = new BitmapFactory.Options();
                o.inPreferredConfig = Bitmap.Config.ARGB_8888;
                o.inPreferredColorSpace = srgb;
                Bitmap b = r.decodeRegion(new Rect(0, 0, r.getWidth(), r.getHeight()), o);
                r.recycle();
                if (b == null) throw new IllegalStateException("BitmapRegionDecoder gave null");
                return upright(b, path);
            }
            case "mmr": {
                MediaMetadataRetriever m = new MediaMetadataRetriever();
                try {
                    m.setDataSource(path);
                    MediaMetadataRetriever.BitmapParams p = new MediaMetadataRetriever.BitmapParams();
                    p.setPreferredConfig(Bitmap.Config.ARGB_8888);
                    Bitmap b = m.getPrimaryImage(p);
                    if (b == null) throw new IllegalStateException("getPrimaryImage gave null");
                    return b;
                } finally {
                    m.release();
                }
            }
            default: throw new IllegalArgumentException(way);
        }
    }

    // BitmapFactory and BitmapRegionDecoder leave a picture as stored; Trovolve measures it upright.
    static Bitmap upright(Bitmap b, String path) throws Exception {
        ExifInterface exif = new ExifInterface(path);
        int orientation = exif.getAttributeInt(ExifInterface.TAG_ORIENTATION, ExifInterface.ORIENTATION_NORMAL);
        int degrees;
        switch (orientation) {
            case ExifInterface.ORIENTATION_NORMAL: degrees = 0; break;
            case ExifInterface.ORIENTATION_ROTATE_90: degrees = 90; break;
            case ExifInterface.ORIENTATION_ROTATE_180: degrees = 180; break;
            case ExifInterface.ORIENTATION_ROTATE_270: degrees = 270; break;
            default: throw new IllegalStateException("orientation " + orientation + " is not turned upright here");
        }
        if (degrees == 0) return b;
        Matrix m = new Matrix();
        m.postRotate(degrees);
        return Bitmap.createBitmap(b, 0, 0, b.getWidth(), b.getHeight(), m, false);
    }

    // Any setter of ImageDecoder that speaks of a gain map and takes a boolean, called with false: none is public.
    static String noGainmap(ImageDecoder decoder) {
        StringBuilder said = new StringBuilder();
        for (Method m : ImageDecoder.class.getDeclaredMethods()) {
            Class<?>[] p = m.getParameterTypes();
            if (m.getName().toLowerCase().contains("gainmap") && p.length == 1 && p[0] == boolean.class) {
                try {
                    m.setAccessible(true);
                    m.invoke(decoder, false);
                    said.append("called ").append(m.getName()).append("(false); ");
                } catch (Throwable ex) {
                    said.append(m.getName()).append(" refused: ").append(ex).append("; ");
                }
            }
        }
        return said.length() == 0 ? "no gain-map setter on ImageDecoder" : said.toString();
    }

    // Trovolve's measures take sRGB: a bitmap in another colour space is drawn into an sRGB one, Android converting.
    static void rgb(Bitmap bitmap) throws Exception {
        ColorSpace srgb = ColorSpace.get(ColorSpace.Named.SRGB);
        if (bitmap.getConfig() != Bitmap.Config.ARGB_8888 || (bitmap.getColorSpace() != null && !bitmap.getColorSpace().equals(srgb))) {
            Bitmap target = Bitmap.createBitmap(bitmap.getWidth(), bitmap.getHeight(), Bitmap.Config.ARGB_8888, false, srgb);
            new Canvas(target).drawBitmap(bitmap, 0, 0, null);
            bitmap = target;
        }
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
