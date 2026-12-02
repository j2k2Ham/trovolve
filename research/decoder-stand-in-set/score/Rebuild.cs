// Issue #67: WIC's HEIC pixels rebuilt as libheif makes them. WIC turns the decoded YCbCr (whole numbers, chroma at half
// size) into RGB by rounding down, with chroma smoothed between samples; libheif repeats each chroma sample over its 2 x 2
// block and rounds to nearest. From WIC's RGB, each channel's midpoint gives back the luma to within half a level, so the
// whole-number luma is recovered exactly where nothing was clipped; the chroma of each block is its mean, rounded. RGB is
// then made again, rounded to nearest.
#if WINDOWS
using ImageMagick;

namespace StandInProbe;

static class Rebuild
{
    // The chroma's 2 x 2 blocks start at the top left whatever the irot: every alignment was tried (Phases.cs), and this one
    // always rebuilt closest to libheif.
    public static (int X, int Y) Phase(byte[] heic) => (0, 0);

    // How chroma is rebuilt: "mean" (each block's mean, repeated), "unsmooth" (WIC's fitted filter undone, then repeated),
    // or "asis" (WIC's own chroma at each pixel, only the rounding put right). From STANDIN_CHROMA; "mean" unless set.
    public static readonly string Chroma = Environment.GetEnvironmentVariable("STANDIN_CHROMA") ?? "mean";
    static bool UnsmoothChroma => Chroma == "unsmooth";

    public static byte[] Picture(byte[] rgb, int w, int h, (int X, int Y) phase = default)
    {
        int n = w * h, cw = (w + 1) / 2, ch = (h + 1) / 2;
        var y8 = new double[n]; var pcb = new double[n]; var pcr = new double[n];
        for (var i = 0; i < n; i++)
        {
            var (Y, Cb, Cr) = HeicDiff.YCbCr(rgb[i * 3] + 0.5, rgb[i * 3 + 1] + 0.5, rgb[i * 3 + 2] + 0.5);
            y8[i] = Math.Round(Y); pcb[i] = Cb; pcr[i] = Cr;
        }
        var cb = Samples(pcb, w, h); var cr = Samples(pcr, w, h);
        var output = new byte[n * 3];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x; var b = (y / 2) * cw + x / 2;
                var (r, g, bl) = Chroma == "asis" ? HeicDiff.Rgb(y8[i], pcb[i], pcr[i]) : HeicDiff.Rgb(y8[i], cb[b], cr[b]);
                output[i * 3] = (byte)Math.Clamp(Math.Round(r), 0, 255);
                output[i * 3 + 1] = (byte)Math.Clamp(Math.Round(g), 0, 255);
                output[i * 3 + 2] = (byte)Math.Clamp(Math.Round(bl), 0, 255);
            }
        return output;
    }

    // The whole-number chroma samples, one per 2 x 2 block, that WIC's upsampled chroma was made from: each block's mean to
    // start with, then corrected until WIC's upsampling of them (Smooth) gives back what WIC gave.
    static double[] Samples(double[] c, int w, int h)
    {
        int cw = (w + 1) / 2, ch = (h + 1) / 2;
        var s = new double[cw * ch]; var k = new int[cw * ch];
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) { s[(y / 2) * cw + x / 2] += c[y * w + x]; k[(y / 2) * cw + x / 2]++; }
        for (var b = 0; b < s.Length; b++) s[b] /= k[b];
        if (UnsmoothChroma)
            for (var round = 0; round < 12; round++)
            {
                var m = Smooth(s, w, h);
                var fix = new double[s.Length];
                for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) fix[(y / 2) * cw + x / 2] += c[y * w + x] - m[y * w + x];
                for (var b = 0; b < s.Length; b++) s[b] += fix[b] / k[b];
            }
        for (var b = 0; b < s.Length; b++) s[b] = Math.Round(s[b]);
        return s;
    }

    // WIC's chroma upsampling as fitted on test HEIC files with random 2 x 2 colour blocks (FitChroma.cs, heic67/synth.swift,
    // qualities 0.9 and 0.97 alike): for each place in a block, the weights of the 3 x 3 samples around it (rows above, same,
    // below; columns left, same, right), each set scaled to add up to one.
    static readonly double[][] Kernels = [.. new double[][]
    {
        [0.0325, 0.1085, 0.033, 0.0985, 0.574, 0.098, 0, 0, 0],      // top left
        [0, 0.0965, 0.0655, 0, 0.4165, 0.319, 0, 0, 0],              // top right
        [0, 0, 0, 0.0985, 0.5735, 0.098, 0.031, 0.1095, 0.0325],     // bottom left
        [0, 0, 0, 0, 0.418, 0.3195, 0, 0.098, 0.0665],               // bottom right
    }.Select(k => k.Select(v => v / k.Sum()).ToArray())];

    public static double[] Smooth(double[] s, int w, int h)
    {
        int cw = (w + 1) / 2, ch = (h + 1) / 2;
        var o = new double[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var k = Kernels[(y % 2) * 2 + x % 2];
                int sx = x / 2, sy = y / 2;
                double v = 0;
                for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var wt = k[(dy + 1) * 3 + dx + 1];
                        if (wt != 0) v += wt * s[Math.Clamp(sy + dy, 0, ch - 1) * cw + Math.Clamp(sx + dx, 0, cw - 1)];
                    }
                o[y * w + x] = v;
            }
        return o;
    }

    public static async Task RunAsync(string[] files)
    {
        Console.WriteLine("| Picture | WIC vs libheif: mean, exact | rebuilt vs libheif: mean, exact | each channel rebuilt − libheif: −1 / 0 / +1 / further |\n|---|---|---|---|");
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var (wic, w, h) = WicProbe.Stored(bytes);
            using var image = new MagickImage(bytes, new MagickReadSettings { Format = MagickFormat.Heic });
            var mg = image.GetPixels().ToByteArray(PixelMapping.RGB)!;
            var rebuilt = Picture(wic, w, h, Phase(bytes));
            string Stats(byte[] a)
            {
                double d = 0; long same = 0;
                for (var i = 0; i < a.Length; i++) { d += Math.Abs(a[i] - mg[i]); if (a[i] == mg[i]) same++; }
                return $"{d / a.Length:0.000}, {(double)same / a.Length:P1}";
            }
            long m1 = 0, z = 0, p1 = 0, far = 0;
            for (var i = 0; i < rebuilt.Length; i++) switch (rebuilt[i] - mg[i]) { case -1: m1++; break; case 0: z++; break; case 1: p1++; break; default: far++; break; }
            double t = rebuilt.Length;
            Console.WriteLine($"| {Path.GetFileName(path)} | {Stats(wic)} | {Stats(rebuilt)} | {m1 / t:P1} / {z / t:P1} / {p1 / t:P1} / {far / t:P2} |");
        }
    }
}
#endif
