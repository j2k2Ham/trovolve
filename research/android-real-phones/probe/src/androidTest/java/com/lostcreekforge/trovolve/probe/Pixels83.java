// Trovolve's Pixels.Resize and DecodedPicture.Fit (Trovolve.Infrastructure/Imaging/Pixels.cs and
// Trovolve.Domain/Services/IPictureDecoder.cs, the same at 6eb3e31 as on feature/os-decoders), in Java, so that a phone
// can reduce a picture to 512 as Trovolve does and send back only that. Same float arithmetic in the same order, and
// rounding half to even as .NET's MathF.Round and Math.Round do (Math.rint), so the bytes are the same. The workflow
// checks it: the emulator's reader gave the very same measures on API 30, 34 and 36 (issue #73), reduced by the C#.
package com.lostcreekforge.trovolve.probe;

final class Pixels83 {
    private Pixels83() { }

    static int[] fit(int width, int height, int maxEdge) {
        int longest = Math.max(width, height);
        if (longest <= maxEdge) return new int[] { width, height };
        double scale = (double) maxEdge / longest;
        return width >= height
            ? new int[] { maxEdge, Math.max(1, (int) Math.rint(height * scale)) }
            : new int[] { Math.max(1, (int) Math.rint(width * scale)), maxEdge };
    }

    static byte[] resize(byte[] rgb, int width, int height, int toWidth, int toHeight) {
        if (width == toWidth && height == toHeight) return rgb.clone();
        int[] acrossFirst = new int[toWidth], downFirst = new int[toHeight];
        float[][] acrossWeights = spans(width, toWidth, acrossFirst), downWeights = spans(height, toHeight, downFirst);

        float[] narrowed = new float[height * toWidth * 3];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < toWidth; x++) {
                int first = acrossFirst[x];
                float[] weights = acrossWeights[x];
                float r = 0, g = 0, b = 0;
                for (int k = 0; k < weights.length; k++) {
                    int at = (y * width + first + k) * 3;
                    r += (rgb[at] & 255) * weights[k];
                    g += (rgb[at + 1] & 255) * weights[k];
                    b += (rgb[at + 2] & 255) * weights[k];
                }
                int to = (y * toWidth + x) * 3;
                narrowed[to] = r; narrowed[to + 1] = g; narrowed[to + 2] = b;
            }

        byte[] resized = new byte[toWidth * toHeight * 3];
        for (int y = 0; y < toHeight; y++) {
            int first = downFirst[y];
            float[] weights = downWeights[y];
            for (int x = 0; x < toWidth * 3; x++) {
                float value = 0;
                for (int k = 0; k < weights.length; k++) value += narrowed[(first + k) * toWidth * 3 + x] * weights[k];
                float rounded = (float) Math.rint(value);
                resized[y * toWidth * 3 + x] = (byte) (int) Math.max(0f, Math.min(255f, rounded));
            }
        }
        return resized;
    }

    private static float[][] spans(int from, int to, int[] firsts) {
        double scale = (double) from / to;
        float[][] weights = new float[to][];
        for (int i = 0; i < to; i++) {
            double start = i * scale, end = (i + 1) * scale;
            int first = (int) Math.floor(start);
            int last = Math.min(from - 1, (int) Math.ceil(end) - 1);
            float[] w = new float[last - first + 1];
            for (int k = first; k <= last; k++) w[k - first] = (float) ((Math.min(end, k + 1) - Math.max(start, k)) / (end - start));
            firsts[i] = first;
            weights[i] = w;
        }
        return weights;
    }
}
