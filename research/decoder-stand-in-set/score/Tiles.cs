// Issue #67: is WIC's luma offset from libheif set per 512-pixel tile? The mean difference (WIC − libheif) over 64-pixel
// blocks, and how much of its spread lies between tiles rather than within them; and whether the offset follows how bright
// the tile is or how flat.
#if WINDOWS
using ImageMagick;

namespace StandInProbe;

static class Tiles
{
    public static async Task RunAsync(string[] files)
    {
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var (wic, w, h) = WicProbe.Stored(bytes);
            using var image = new MagickImage(bytes, new MagickReadSettings { Format = MagickFormat.Heic });
            var mg = image.GetPixels().ToByteArray(PixelMapping.RGB)!;
            int bw = w / 64, bh = h / 64;
            var d = new double[bw * bh]; var lum = new double[bw * bh]; var flat = new double[bw * bh];
            for (var by = 0; by < bh; by++)
                for (var bx = 0; bx < bw; bx++)
                {
                    double s = 0, l = 0, l2 = 0;
                    for (var y = by * 64; y < by * 64 + 64; y++)
                        for (var x = bx * 64; x < bx * 64 + 64; x++)
                        {
                            var i = (y * w + x) * 3;
                            var a = 0.299 * wic[i] + 0.587 * wic[i + 1] + 0.114 * wic[i + 2];
                            var b = 0.299 * mg[i] + 0.587 * mg[i + 1] + 0.114 * mg[i + 2];
                            s += a - b; l += b; l2 += b * b;
                        }
                    var k = by * bw + bx;
                    d[k] = s / 4096; lum[k] = l / 4096; flat[k] = Math.Sqrt(Math.Max(0, l2 / 4096 - lum[k] * lum[k]));
                }
            var tile = Enumerable.Range(0, d.Length).GroupBy(k => (k % bw) / 8 + 100 * ((k / bw) / 8)).ToList();
            var mean = d.Average();
            var total = d.Sum(v => (v - mean) * (v - mean));
            var between = tile.Sum(g => g.Count() * Math.Pow(g.Average(k => d[k]) - mean, 2));
            double Corr(double[] x) { var mx = x.Average(); return d.Zip(x).Sum(p => (p.First - mean) * (p.Second - mx)) / Math.Sqrt(total * x.Sum(v => (v - mx) * (v - mx))); }
            var flatOnes = Enumerable.Range(0, d.Length).Where(k => flat[k] < 3).Select(k => d[k]).ToList();
            var busy = Enumerable.Range(0, d.Length).Where(k => flat[k] > 15).Select(k => d[k]).ToList();
            Console.WriteLine($"{Path.GetFileName(path)}: 64-px blocks {d.Length}, offset {d.Min():+0.00;-0.00} to {d.Max():+0.00;-0.00}; share of spread between 512 tiles {between / total:P0}; " +
                              $"corr with brightness {Corr(lum):+0.00;-0.00}, with detail {Corr(flat):+0.00;-0.00}; flat blocks (sd<3) {flatOnes.Count} mean {(flatOnes.Count > 0 ? flatOnes.Average() : double.NaN):+0.00;-0.00} sd {(flatOnes.Count > 1 ? Math.Sqrt(flatOnes.Average(v => (v - flatOnes.Average()) * (v - flatOnes.Average()))) : double.NaN):0.00}, busy (sd>15) {busy.Count} mean {(busy.Count > 0 ? busy.Average() : double.NaN):+0.00;-0.00}");
        }
    }
}
#endif
