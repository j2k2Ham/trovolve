// Issue #84: what Android's HEVC decoders do with tiles an iPhone never writes (10-bit, 4:2:2, 4:4:4, wider than 4096).
// Compiled beside issue #73's Probe.java, whose HEIF reader it uses, and run on the emulator through app_process.
//
//   Probe84 codecs             every HEVC decoder: hardware or software, its profiles, colour formats and sizes
//   Probe84 tiles <heic>...    each file's first tile offered to every HEVC decoder, each on its own: the format it
//                              gives back (colour format, image format, bytes per sample), or why it gives nothing
import android.media.Image;
import android.media.MediaCodec;
import android.media.MediaCodecInfo;
import android.media.MediaCodecList;
import android.media.MediaFormat;
import android.os.Build;
import android.os.Looper;
import java.io.File;
import java.nio.ByteBuffer;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.List;

public final class Probe84 {
    public static void main(String[] args) throws Exception {
        if (Looper.myLooper() == null) Looper.prepare();
        if (args[0].equals("codecs")) codecs();
        else for (int i = 1; i < args.length; i++) tiles(args[i]);
        System.out.flush();
        System.exit(0);
    }

    static List<MediaCodecInfo> hevcDecoders() {
        List<MediaCodecInfo> list = new ArrayList<>();
        for (MediaCodecInfo info : new MediaCodecList(MediaCodecList.ALL_CODECS).getCodecInfos()) {
            if (info.isEncoder()) continue;
            for (String type : info.getSupportedTypes()) if (type.equalsIgnoreCase("video/hevc")) list.add(info);
        }
        return list;
    }

    // ADR 0003's decoder for the reader: the platform's software HEVC decoder (c2.android.hevc.decoder, or on Android 11's
    // emulator OMX.google.hevc.decoder), not the first one listed, which on Android 17's emulator is goldfish's and fails.
    static MediaCodec softwareHevc() throws Exception {
        for (MediaCodecInfo info : hevcDecoders())
            if (Build.VERSION.SDK_INT >= 29 && info.isSoftwareOnly() && !info.isAlias()) return MediaCodec.createByCodecName(info.getName());
        return MediaCodec.createDecoderByType("video/hevc");
    }

    static void codecs() {
        for (MediaCodecInfo info : hevcDecoders()) {
            MediaCodecInfo.CodecCapabilities caps = info.getCapabilitiesForType("video/hevc");
            StringBuilder s = new StringBuilder(info.getName());
            if (Build.VERSION.SDK_INT >= 29) s.append(info.isHardwareAccelerated() ? " hardware" : " software").append(info.isAlias() ? " alias" : "");
            s.append(" | profiles");
            for (MediaCodecInfo.CodecProfileLevel pl : caps.profileLevels) s.append(' ').append(profile(pl.profile));
            s.append(" | colour formats");
            for (int c : caps.colorFormats) s.append(' ').append(c);
            MediaCodecInfo.VideoCapabilities v = caps.getVideoCapabilities();
            s.append(" | widths ").append(v.getSupportedWidths()).append(" heights ").append(v.getSupportedHeights());
            System.out.println(s);
        }
    }

    static String profile(int p) {
        switch (p) {
            case MediaCodecInfo.CodecProfileLevel.HEVCProfileMain: return "Main";
            case MediaCodecInfo.CodecProfileLevel.HEVCProfileMain10: return "Main10";
            case MediaCodecInfo.CodecProfileLevel.HEVCProfileMainStill: return "MainStill";
            case MediaCodecInfo.CodecProfileLevel.HEVCProfileMain10HDR10: return "Main10HDR10";
            case MediaCodecInfo.CodecProfileLevel.HEVCProfileMain10HDR10Plus: return "Main10HDR10Plus";
            default: return "0x" + Integer.toHexString(p);
        }
    }

    static void tiles(String path) {
        String name = new File(path).getName();
        Probe.Heif.Item tile;
        try {
            Probe.Heif h = Probe.Heif.read(Files.readAllBytes(new File(path).toPath()));
            tile = h.tiles.get(0);
        } catch (Throwable t) {
            System.out.println(name + " | reader | ERROR " + t);
            return;
        }
        for (MediaCodecInfo info : hevcDecoders()) {
            String result;
            try { result = one(info.getName(), tile); }
            catch (Throwable t) { result = "ERROR " + t.toString().replace('\n', ' '); }
            System.out.println(name + " | " + tile.w + "x" + tile.h + " | " + info.getName() + " | " + result);
        }
    }

    static String one(String codecName, Probe.Heif.Item tile) throws Exception {
        MediaFormat format = MediaFormat.createVideoFormat("video/hevc", tile.w, tile.h);
        format.setByteBuffer("csd-0", ByteBuffer.wrap(tile.sets));
        format.setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Flexible);
        format.setInteger(MediaFormat.KEY_MAX_INPUT_SIZE, tile.data.length + tile.sets.length + 64);
        MediaCodec codec = MediaCodec.createByCodecName(codecName);
        try {
            codec.configure(format, null, null, 0);
            codec.start();
            byte[] d = tile.annexB();
            boolean queued = false, eos = false;
            MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
            long start = System.nanoTime();
            while (System.nanoTime() - start < 10_000_000_000L) {
                if (!eos) {
                    int in = codec.dequeueInputBuffer(5000);
                    if (in >= 0) {
                        if (!queued) { ByteBuffer b = codec.getInputBuffer(in); b.clear(); b.put(d); codec.queueInputBuffer(in, 0, d.length, 0, 0); queued = true; }
                        else { codec.queueInputBuffer(in, 0, 0, 1000, MediaCodec.BUFFER_FLAG_END_OF_STREAM); eos = true; }
                    }
                }
                int out = codec.dequeueOutputBuffer(info, 5000);
                if (out < 0) continue;
                if (info.size > 0) {
                    Image img = codec.getOutputImage(out);
                    MediaFormat of = codec.getOutputFormat();
                    String s = "decoded: colour format " + of.getInteger(MediaFormat.KEY_COLOR_FORMAT)
                        + (img == null ? ", no Image" : ", image format " + img.getFormat() + ", " + img.getWidth() + "x" + img.getHeight()
                           + ", luma pixel stride " + img.getPlanes()[0].getPixelStride() + ", chroma pixel stride " + img.getPlanes()[1].getPixelStride())
                        + (of.containsKey("color-standard") ? ", standard " + of.getInteger("color-standard") : "")
                        + (of.containsKey("color-range") ? ", range " + of.getInteger("color-range") : "")
                        + (of.containsKey("color-transfer") ? ", transfer " + of.getInteger("color-transfer") : "");
                    if (img != null) img.close();
                    codec.releaseOutputBuffer(out, false);
                    return s;
                }
                codec.releaseOutputBuffer(out, false);
                if ((info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) return "no picture before the end of the stream";
            }
            return "no picture in 10 s";
        } finally {
            codec.release();
        }
    }
}
