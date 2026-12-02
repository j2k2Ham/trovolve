// Issue #63: where WIC's colour transform parts from a plain conversion, pixel by pixel. For each JPEG given: WIC's
// transform (wic16), Trovolve's own conversion (wicown) and Magick.NET, each pixel binned by how far its colour lies
// outside sRGB (from the picture's own values through the Display P3 matrix) and, inside sRGB, by its saturation.
#if WINDOWS
using Trovolve.Domain.ValueObjects;
using Trovolve.Tests;

namespace StandInProbe;

static class PixDiff
{
    static readonly double[,] P3ToSrgb = { { 1.2249401, -0.2249404, 0 }, { -0.0420569, 1.0420571, 0 }, { -0.0196376, -0.0786361, 1.0982735 } };
    static double Lin(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);

    public static async Task RunAsync(string[] files)
    {
        var bins = new SortedDictionary<string, double[]>(); // count, |wic-own|, |wic-magick|, |own-magick|, signed wic-own luma, wic sat, own sat
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var wic = await new WicProbe("wic16").DecodeAsync(bytes, PictureFormat.Jpeg, default);
            var own = await new WicProbe("wicown").DecodeAsync(bytes, PictureFormat.Jpeg, default);
            var raw = await new WicProbe("wicraw").DecodeAsync(bytes, PictureFormat.Jpeg, default);
            var mg = await new MagickPictureDecoder().DecodeAsync(bytes, PictureFormat.Jpeg, default);
            for (var i = 0; i < wic.Rgb.Length; i += 3)
            {
                double[] l = [Lin(raw.Rgb[i] / 255.0), Lin(raw.Rgb[i + 1] / 255.0), Lin(raw.Rgb[i + 2] / 255.0)];
                var over = 0.0;
                for (var r = 0; r < 3; r++)
                {
                    var s = P3ToSrgb[r, 0] * l[0] + P3ToSrgb[r, 1] * l[1] + P3ToSrgb[r, 2] * l[2];
                    over = Math.Max(over, Math.Max(-s, s - 1));
                }
                int max = Math.Max(own.Rgb[i], Math.Max(own.Rgb[i + 1], own.Rgb[i + 2])), min = Math.Min(own.Rgb[i], Math.Min(own.Rgb[i + 1], own.Rgb[i + 2]));
                var sat = max == 0 ? 0 : (max - min) / (double)max;
                var key = over > 1e-4 ? $"outside sRGB by {(over < 0.05 ? "<0.05" : over < 0.2 ? "0.05-0.2" : ">0.2")}" : $"inside, saturation {Math.Min(9, (int)(sat * 10)) / 10.0:0.0}";
                if (!bins.TryGetValue(key, out var b)) bins[key] = b = new double[7];
                double D(byte[] a, byte[] c) => (Math.Abs(a[i] - c[i]) + Math.Abs(a[i + 1] - c[i + 1]) + Math.Abs(a[i + 2] - c[i + 2])) / 3.0;
                double Y(byte[] a) => 0.299 * a[i] + 0.587 * a[i + 1] + 0.114 * a[i + 2];
                double Sat(byte[] a) { int mx = Math.Max(a[i], Math.Max(a[i + 1], a[i + 2])), mn = Math.Min(a[i], Math.Min(a[i + 1], a[i + 2])); return mx == 0 ? 0 : (mx - mn) / (double)mx; }
                b[0]++; b[1] += D(wic.Rgb, own.Rgb); b[2] += D(wic.Rgb, mg.Rgb); b[3] += D(own.Rgb, mg.Rgb); b[4] += Y(wic.Rgb) - Y(own.Rgb); b[5] += Sat(wic.Rgb); b[6] += Sat(own.Rgb);
            }
            Console.Error.WriteLine(Path.GetFileName(path));
        }
        var total = bins.Values.Sum(b => b[0]);
        Console.WriteLine("| Pixels | Share | WIC vs own | WIC vs Magick | own vs Magick | WIC − own, luma | saturation WIC / own |\n|---|---|---|---|---|---|---|");
        foreach (var (k, b) in bins)
            Console.WriteLine($"| {k} | {b[0] / total:P1} | {b[1] / b[0]:0.00} | {b[2] / b[0]:0.00} | {b[3] / b[0]:0.00} | {b[4] / b[0]:+0.00;-0.00} | {b[5] / b[0]:0.000} / {b[6] / b[0]:0.000} |");
    }
}
#endif
