// Issue #63: does WIC's colour engine work through a 3D table? The exact Display P3 to sRGB conversion (clipped) sampled on
// an N x N x N grid of the picture's own values and interpolated, trilinearly and tetrahedrally, held to WIC's pixels.
#if WINDOWS
using Trovolve.Domain.ValueObjects;
using Trovolve.Domain.Services;

namespace StandInProbe;

static class Grid
{
    static readonly double[,] P3ToSrgb = { { 1.2249401, -0.2249404, 0 }, { -0.0420569, 1.0420571, 0 }, { -0.0196376, -0.0786361, 1.0982735 } };
    static double Lin(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    static double Enc(double l) => l <= 0.0031308 ? 12.92 * l : 1.055 * Math.Pow(l, 1 / 2.4) - 0.055;

    static double[] Exact(double r, double g, double b)
    {
        double[] l = [Lin(r), Lin(g), Lin(b)];
        return [.. Enumerable.Range(0, 3).Select(k => Enc(Math.Clamp(P3ToSrgb[k, 0] * l[0] + P3ToSrgb[k, 1] * l[1] + P3ToSrgb[k, 2] * l[2], 0, 1)))];
    }

    public static async Task RunAsync(string[] files)
    {
        int[] sizes = [9, 17, 33, 65];
        Console.WriteLine("| Picture | exact | " + string.Join(" | ", sizes.Select(n => $"{n}³ trilinear | {n}³ tetrahedral")) + " |\n|---|---|" + string.Concat(sizes.Select(_ => "---|---|")));
        var tables = sizes.ToDictionary(n => n, n =>
        {
            var t = new double[n * n * n][];
            for (var r = 0; r < n; r++) for (var g = 0; g < n; g++) for (var b = 0; b < n; b++)
                t[(r * n + g) * n + b] = Exact(r / (n - 1.0), g / (n - 1.0), b / (n - 1.0));
            return t;
        });
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var wic = await new WicProbe("wic8").DecodeAsync(bytes, PictureFormat.Jpeg, default);
            var raw = await new WicProbe("wicraw").DecodeAsync(bytes, PictureFormat.Jpeg, default);
            var cols = new List<string> { $"{Compare(raw, wic, (r, g, b) => Exact(r / 255.0, g / 255.0, b / 255.0)):0.000}" };
            foreach (var n in sizes)
            {
                cols.Add($"{Compare(raw, wic, (r, g, b) => Trilinear(tables[n], n, r, g, b)):0.000}");
                cols.Add($"{Compare(raw, wic, (r, g, b) => Tetrahedral(tables[n], n, r, g, b)):0.000}");
            }
            Console.WriteLine($"| {Path.GetFileName(path)} | {string.Join(" | ", cols)} |");
        }
    }

    // The mean difference per channel, in grey levels, of the conversion given against WIC's pixels.
    static double Compare(DecodedPicture raw, DecodedPicture wic, Func<byte, byte, byte, double[]> convert)
    {
        var cache = new Dictionary<int, double[]>();
        double total = 0;
        for (var i = 0; i < raw.Rgb.Length; i += 3)
        {
            var key = raw.Rgb[i] << 16 | raw.Rgb[i + 1] << 8 | raw.Rgb[i + 2];
            if (!cache.TryGetValue(key, out var v)) cache[key] = v = convert(raw.Rgb[i], raw.Rgb[i + 1], raw.Rgb[i + 2]);
            for (var k = 0; k < 3; k++) total += Math.Abs(Math.Round(Math.Clamp(v[k], 0, 1) * 255) - wic.Rgb[i + k]);
        }
        return total / raw.Rgb.Length;
    }

    static (int I, double F) Cell(byte v, int n) { var p = v / 255.0 * (n - 1); var i = Math.Min((int)p, n - 2); return (i, p - i); }

    static double[] Trilinear(double[][] t, int n, byte r, byte g, byte b)
    {
        var (ri, rf) = Cell(r, n); var (gi, gf) = Cell(g, n); var (bi, bf) = Cell(b, n);
        var o = new double[3];
        for (var dr = 0; dr < 2; dr++) for (var dg = 0; dg < 2; dg++) for (var db = 0; db < 2; db++)
        {
            var w = (dr == 1 ? rf : 1 - rf) * (dg == 1 ? gf : 1 - gf) * (db == 1 ? bf : 1 - bf);
            var c = t[((ri + dr) * n + gi + dg) * n + bi + db];
            for (var k = 0; k < 3; k++) o[k] += w * c[k];
        }
        return o;
    }

    static double[] Tetrahedral(double[][] t, int n, byte r, byte g, byte b)
    {
        var (ri, rf) = Cell(r, n); var (gi, gf) = Cell(g, n); var (bi, bf) = Cell(b, n);
        double[] C(int dr, int dg, int db) => t[((ri + dr) * n + gi + dg) * n + bi + db];
        var c000 = C(0, 0, 0); var c111 = C(1, 1, 1);
        double[] a, bb; double x, y, z;
        if (rf >= gf && gf >= bf) { (a, bb, x, y, z) = (C(1, 0, 0), C(1, 1, 0), rf, gf, bf); }
        else if (rf >= bf && bf >= gf) { (a, bb, x, y, z) = (C(1, 0, 0), C(1, 0, 1), rf, bf, gf); }
        else if (bf >= rf && rf >= gf) { (a, bb, x, y, z) = (C(0, 0, 1), C(1, 0, 1), bf, rf, gf); }
        else if (gf >= rf && rf >= bf) { (a, bb, x, y, z) = (C(0, 1, 0), C(1, 1, 0), gf, rf, bf); }
        else if (gf >= bf && bf >= rf) { (a, bb, x, y, z) = (C(0, 1, 0), C(0, 1, 1), gf, bf, rf); }
        else { (a, bb, x, y, z) = (C(0, 0, 1), C(0, 1, 1), bf, gf, rf); }
        return [.. Enumerable.Range(0, 3).Select(k => c000[k] + (a[k] - c000[k]) * x + (bb[k] - a[k]) * y + (c111[k] - bb[k]) * z)];
    }
}
#endif
