// Issue #67: where WIC's HEIC luma parts from libheif's (Magick.NET). For each HEIC as stored: the signed difference in luma
// (WIC − libheif) by libheif's luma level, by how colourful the pixel is, and over 64-pixel blocks (a pattern across the
// picture, which affLuma sees, against noise, which reducing averages away).
#if WINDOWS
using ImageMagick;

namespace StandInProbe;

static class LumaDiff
{
    public static async Task RunAsync(string[] files)
    {
        var byLevel = new double[8, 2]; var byChroma = new double[6, 2];
        var channel = new long[9];
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var (wic, w, h) = WicProbe.Stored(bytes);
            using var image = new MagickImage(bytes, new MagickReadSettings { Format = MagickFormat.Heic });
            var mg = image.GetPixels().ToByteArray(PixelMapping.RGB)!;
            int bw = w / 64, bh = h / 64;
            var block = new double[bw * bh]; var count = new int[bw * bh];
            double total = 0;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var i = y * w + x;
                    var (wy, _, _) = HeicDiff.YCbCr(wic[i * 3], wic[i * 3 + 1], wic[i * 3 + 2]);
                    var (my, mcb, mcr) = HeicDiff.YCbCr(mg[i * 3], mg[i * 3 + 1], mg[i * 3 + 2]);
                    for (var k = 0; k < 3; k++) channel[Math.Clamp(wic[i * 3 + k] - mg[i * 3 + k], -4, 4) + 4]++;
                    var d = wy - my;
                    total += d;
                    var l = Math.Min(7, (int)(my / 32)); byLevel[l, 0] += d; byLevel[l, 1]++;
                    var c = Math.Min(5, (int)(Math.Sqrt((mcb - 128) * (mcb - 128) + (mcr - 128) * (mcr - 128)) / 10)); byChroma[c, 0] += d; byChroma[c, 1]++;
                    if (x / 64 < bw && y / 64 < bh) { block[(y / 64) * bw + x / 64] += d; count[(y / 64) * bw + x / 64]++; }
                }
            var means = block.Select((b, k) => b / count[k]).ToArray();
            var mean = means.Average();
            var sd = Math.Sqrt(means.Select(m => (m - mean) * (m - mean)).Average());
            Console.WriteLine($"{Path.GetFileName(path)}: mean WIC − libheif {total / (w * h):+0.000;-0.000}; over 64-pixel blocks sd {sd:0.000}, range {means.Min():+0.00;-0.00} to {means.Max():+0.00;-0.00}");
        }
        var all = channel.Sum();
        Console.WriteLine("\nEach channel, WIC − libheif: " + string.Join("  ", Enumerable.Range(0, 9).Select(k => $"{(k == 0 ? "≤" : k == 8 ? "≥" : "")}{k - 4:+0;-0;0}: {(double)channel[k] / all:P1}")));
        Console.WriteLine("By libheif's luma: " + string.Join("  ", Enumerable.Range(0, 8).Where(l => byLevel[l, 1] > 0).Select(l => $"{l * 32}-{l * 32 + 31}: {byLevel[l, 0] / byLevel[l, 1]:+0.00;-0.00}")));
        Console.WriteLine("By chroma (distance from grey): " + string.Join("  ", Enumerable.Range(0, 6).Where(c => byChroma[c, 1] > 0).Select(c => $"{c * 10}{(c == 5 ? "+" : $"-{c * 10 + 9}")}: {byChroma[c, 0] / byChroma[c, 1]:+0.00;-0.00} ({byChroma[c, 1] / byChroma.Cast<double>().Where((_, k) => k % 2 == 1).Sum():P0})")));
    }
}
#endif
