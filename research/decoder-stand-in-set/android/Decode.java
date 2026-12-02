// Decodes one picture with Android's ImageDecoder, as Trovolve's Android analyzer does (software memory, sRGB), but
// whole, as ADR 0002 has every platform decode before Trovolve's own Pixels reduces it. Run on the emulator through
// app_process, so that Android's own decoders are measured, with no app around it.
// Usage: app_process / Decode <picture>; standard output gets width and height as little-endian int32, then RGB row by row.
import android.graphics.Bitmap;
import android.graphics.ColorSpace;
import android.graphics.ImageDecoder;
import java.io.BufferedOutputStream;
import java.io.File;
import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.OutputStream;

public final class Decode {
    public static void main(String[] args) throws Exception {
        ImageDecoder.Source source = ImageDecoder.createSource(new File(args[0]));
        Bitmap bitmap = ImageDecoder.decodeBitmap(source, new ImageDecoder.OnHeaderDecodedListener() {
            @Override
            public void onHeaderDecoded(ImageDecoder decoder, ImageDecoder.ImageInfo info, ImageDecoder.Source s) {
                decoder.setAllocator(ImageDecoder.ALLOCATOR_SOFTWARE);
                decoder.setTargetColorSpace(ColorSpace.get(ColorSpace.Named.SRGB));
            }
        });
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
        System.exit(0);
    }
}
