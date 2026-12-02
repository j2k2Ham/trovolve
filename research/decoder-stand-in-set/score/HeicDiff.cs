// Issue #67: what sets WIC's HEIC pixels apart. Each HEIC decoded by WIC and by Magick.NET (libheif) as it is stored (not
// turned, no colour transform), both turned to YCbCr (BT.601, full range, as an iPhone's HEIC is), and compared:
//   - luma and chroma apart;
//   - how often chroma is flat over each 2 x 2 block (as nearest-neighbour upsampling leaves it), on even and odd blocks;
//   - the difference at the edges of the 512-pixel tiles an iPhone's HEIC is built from, against elsewhere;
//   - WIC's chroma taken per 2 x 2 block and upsampled again: bilinearly, centred or co-sited on the left; or repeated over
//     the block, as nearest-neighbour upsampling does.
#if WINDOWS
using ImageMagick;

namespace StandInProbe;

static class HeicDiff
{
    public static (double Y, double Cb, double Cr) YCbCr(double r, double g, double b) =>
        (0.299 * r + 0.587 * g + 0.114 * b, 128 - 0.168736 * r - 0.331264 * g + 0.5 * b, 128 + 0.5 * r - 0.418688 * g - 0.081312 * b);
    public static (double R, double G, double B) Rgb(double y, double cb, double cr) =>
        (y + 1.402 * (cr - 128), y - 0.344136 * (cb - 128) - 0.714136 * (cr - 128), y + 1.772 * (cb - 128));

    public static async Task RunAsync(string[] files)
    {
        Console.WriteLine("| Picture | Y | Cb | Cr | flat 2×2 chroma, WIC even / odd | Magick even / odd | tile edge / elsewhere | re-upsampled centred: Cb Cr RGB | co-sited: Cb Cr RGB | block repeated: Cb Cr RGB | WIC as is: RGB |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var (wic, w, h) = WicProbe.Stored(bytes);
            using var image = new MagickImage(bytes, new MagickReadSettings { Format = MagickFormat.Heic });
            if (image.Width != w || image.Height != h) { Console.WriteLine($"| {Path.GetFileName(path)} | size differs: {w}×{h} against {image.Width}×{image.Height} |"); continue; }
            var mg = image.GetPixels().ToByteArray(PixelMapping.RGB)!;
            int n = w * h;
            double[] wy = new double[n], wcb = new double[n], wcr = new double[n], my = new double[n], mcb = new double[n], mcr = new double[n];
            for (var i = 0; i < n; i++)
            {
                (wy[i], wcb[i], wcr[i]) = YCbCr(wic[i * 3], wic[i * 3 + 1], wic[i * 3 + 2]);
                (my[i], mcb[i], mcr[i]) = YCbCr(mg[i * 3], mg[i * 3 + 1], mg[i * 3 + 2]);
            }
            double dy = 0, dcb = 0, dcr = 0, edge = 0, rest = 0; long edges = 0, rests = 0;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var i = y * w + x;
                    var d = Math.Abs(wy[i] - my[i]) + Math.Abs(wcb[i] - mcb[i]) + Math.Abs(wcr[i] - mcr[i]);
                    dy += Math.Abs(wy[i] - my[i]); dcb += Math.Abs(wcb[i] - mcb[i]); dcr += Math.Abs(wcr[i] - mcr[i]);
                    if (x % 512 is 0 or 511 || y % 512 is 0 or 511) { edge += d; edges++; } else { rest += d; rests++; }
                }
            string Flat(double[] cb, double[] cr, int o)
            {
                long flat = 0, all = 0;
                for (var y = o; y + 1 < h; y += 2)
                    for (var x = o; x + 1 < w; x += 2)
                    {
                        int a = y * w + x, b = a + 1, c = a + w, e = c + 1;
                        var rb = Math.Max(Math.Max(cb[a], cb[b]), Math.Max(cb[c], cb[e])) - Math.Min(Math.Min(cb[a], cb[b]), Math.Min(cb[c], cb[e]));
                        var rr = Math.Max(Math.Max(cr[a], cr[b]), Math.Max(cr[c], cr[e])) - Math.Min(Math.Min(cr[a], cr[b]), Math.Min(cr[c], cr[e]));
                        all++; if (rb <= 1.5 && rr <= 1.5) flat++;
                    }
                return $"{(double)flat / all:P0}";
            }
            string Again(int how)
            {
                var (cb2, cr2) = (Upsample(wcb, w, h, how), Upsample(wcr, w, h, how));
                double ecb = 0, ecr = 0, ergb = 0;
                for (var i = 0; i < n; i++)
                {
                    ecb += Math.Abs(cb2[i] - mcb[i]); ecr += Math.Abs(cr2[i] - mcr[i]);
                    var (r, g, b) = Rgb(wy[i], cb2[i], cr2[i]);
                    ergb += Math.Abs(Math.Clamp(Math.Round(r), 0, 255) - mg[i * 3]) + Math.Abs(Math.Clamp(Math.Round(g), 0, 255) - mg[i * 3 + 1]) + Math.Abs(Math.Clamp(Math.Round(b), 0, 255) - mg[i * 3 + 2]);
                }
                return $"{ecb / n:0.00} {ecr / n:0.00} {ergb / n / 3:0.00}";
            }
            double asIs = 0; for (var i = 0; i < n * 3; i++) asIs += Math.Abs(wic[i] - mg[i]);
            Console.WriteLine($"| {Path.GetFileName(path)} | {dy / n:0.00} | {dcb / n:0.00} | {dcr / n:0.00} | {Flat(wcb, wcr, 0)} / {Flat(wcb, wcr, 1)} | {Flat(mcb, mcr, 0)} / {Flat(mcb, mcr, 1)} | {edge / edges:0.00} / {rest / rests:0.00} | {Again(0)} | {Again(1)} | {Again(2)} | {asIs / n / 3:0.00} |");
        }
    }

    // Chroma taken per 2 x 2 block (its mean) and upsampled bilinearly: the samples at the block's centre, or co-sited with
    // its left column (HEVC's default chroma location) and centred vertically.
    public static double[] Upsample(double[] c, int w, int h, int how)
    {
        int cw = (w + 1) / 2, ch = (h + 1) / 2;
        var s = new double[cw * ch];
        for (var y = 0; y < ch; y++)
            for (var x = 0; x < cw; x++)
            {
                double t = 0; var k = 0;
                for (var dy = 0; dy < 2; dy++)
                    for (var dx = 0; dx < 2; dx++)
                    {
                        int px = 2 * x + dx, py = 2 * y + dy;
                        if (px < w && py < h) { t += c[py * w + px]; k++; }
                    }
                s[y * cw + x] = t / k;
            }
        var o = new double[w * h];
        if (how == 2)
        {
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) o[y * w + x] = s[(y / 2) * cw + x / 2];
            return o;
        }
        var cosited = how == 1;
        for (var y = 0; y < h; y++)
        {
            var fy = Math.Clamp((y - 0.5) / 2, 0, ch - 1);
            var y0 = Math.Min((int)fy, Math.Max(0, ch - 2)); var ty = fy - y0; var y1 = Math.Min(y0 + 1, ch - 1);
            for (var x = 0; x < w; x++)
            {
                var fx = Math.Clamp(cosited ? x / 2.0 : (x - 0.5) / 2, 0, cw - 1);
                var x0 = Math.Min((int)fx, Math.Max(0, cw - 2)); var tx = fx - x0; var x1 = Math.Min(x0 + 1, cw - 1);
                double a = s[y0 * cw + x0], b = s[y0 * cw + x1], c2 = s[y1 * cw + x0], d = s[y1 * cw + x1];
                o[y * w + x] = (a * (1 - tx) + b * tx) * (1 - ty) + (c2 * (1 - tx) + d * tx) * ty;
            }
        }
        return o;
    }
}
#endif
