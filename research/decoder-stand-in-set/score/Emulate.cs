// Issue #67: WIC emulated from libheif. libheif's pixels (Magick.NET, as stored) turned back into YCbCr samples (luma per
// pixel, chroma per 2 x 2 block), then made into RGB as WIC is measured to: chroma by the fitted filter (Rebuild.Smooth),
// each channel rounded down; or only one of the two. affLuma on the signature against WIC's own pixels says how much of the
// gap each explains.
#if WINDOWS
using ImageMagick;

namespace StandInProbe;

static class Emulate
{
    public static async Task RunAsync(string[] files)
    {
        Console.WriteLine("| Picture | libheif vs WIC | rounded down | chroma smoothed | both |\n|---|---|---|---|---|");
        var sums = new double[4];
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var (wic, w, h) = WicProbe.Stored(bytes);
            using var image = new MagickImage(bytes, new MagickReadSettings { Format = MagickFormat.Heic });
            var mg = image.GetPixels().ToByteArray(PixelMapping.RGB)!;
            int n = w * h, cw = (w + 1) / 2, ch = (h + 1) / 2;
            var y8 = new double[n]; var scb = new double[cw * ch]; var scr = new double[cw * ch];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var i = y * w + x;
                    var (Y, Cb, Cr) = HeicDiff.YCbCr(mg[i * 3], mg[i * 3 + 1], mg[i * 3 + 2]);
                    y8[i] = Math.Round(Y);
                    if (x % 2 == 0 && y % 2 == 0) { scb[(y / 2) * cw + x / 2] = Math.Round(Cb); scr[(y / 2) * cw + x / 2] = Math.Round(Cr); }
                }
            var smoothCb = Rebuild.Smooth(scb, w, h); var smoothCr = Rebuild.Smooth(scr, w, h);
            byte[] Make(bool floor, bool smooth)
            {
                var o = new byte[n * 3];
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        var i = y * w + x; var b = (y / 2) * cw + x / 2;
                        var (r, g, bl) = HeicDiff.Rgb(y8[i], smooth ? smoothCb[i] : scb[b], smooth ? smoothCr[i] : scr[b]);
                        double F(double v) => Math.Clamp(floor ? Math.Floor(v) : Math.Round(v), 0, 255);
                        o[i * 3] = (byte)F(r); o[i * 3 + 1] = (byte)F(g); o[i * 3 + 2] = (byte)F(bl);
                    }
                return o;
            }
            var target = Steps.SignatureLuma(wic, w, h);
            double[] d = [Steps.AffLuma(Steps.SignatureLuma(mg, w, h), target), Steps.AffLuma(Steps.SignatureLuma(Make(true, false), w, h), target),
                          Steps.AffLuma(Steps.SignatureLuma(Make(false, true), w, h), target), Steps.AffLuma(Steps.SignatureLuma(Make(true, true), w, h), target)];
            for (var k = 0; k < 4; k++) sums[k] += d[k];
            Console.WriteLine($"| {Path.GetFileName(path)} | {d[0]:0.000} | {d[1]:0.000} | {d[2]:0.000} | {d[3]:0.000} |");
        }
        Console.WriteLine($"| mean of {files.Length} | {sums[0] / files.Length:0.000} | {sums[1] / files.Length:0.000} | {sums[2] / files.Length:0.000} | {sums[3] / files.Length:0.000} |");
    }
}
#endif
