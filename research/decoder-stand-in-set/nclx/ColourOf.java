// Issue #70: the colour space Android's ImageDecoder gives each picture named, before Trovolve asks for sRGB.
// Run on the emulator through app_process, as android/Decode.java is. Prints one line a file:
// <file> | <colour space name> | primaries ... | transfer ...
import android.graphics.ColorSpace;
import android.graphics.ImageDecoder;
import java.io.File;
import java.util.Arrays;

public final class ColourOf {
    public static void main(String[] args) {
        for (String path : args) {
            try {
                ColorSpace space = ImageDecoder.decodeBitmap(ImageDecoder.createSource(new File(path)),
                    (decoder, info, source) -> {
                        decoder.setAllocator(ImageDecoder.ALLOCATOR_SOFTWARE);
                        decoder.setTargetSize(64, 64);
                    }).getColorSpace();
                StringBuilder line = new StringBuilder(path).append(" | ").append(space == null ? "none" : space.getName());
                if (space instanceof ColorSpace.Rgb) {
                    ColorSpace.Rgb rgb = (ColorSpace.Rgb) space;
                    line.append(" | primaries ").append(Arrays.toString(rgb.getPrimaries()));
                    ColorSpace.Rgb.TransferParameters t = rgb.getTransferParameters();
                    line.append(" | transfer ").append(t == null ? "not parametric" : "g " + t.g + " a " + t.a + " b " + t.b + " c " + t.c + " d " + t.d + " e " + t.e + " f " + t.f);
                }
                System.out.println(line);
            } catch (Exception ex) {
                System.out.println(path + " | " + ex);
            }
        }
        System.exit(0);
    }
}
