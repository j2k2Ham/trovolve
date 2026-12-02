// Issue #67: where in the pipeline WIC's HEIC parts from libheif's, by affLuma on the signature Trovolve keeps. Each HEIC
// through WIC and Magick.NET, compared as stored (not turned, no colour transform), and through each decoder as Trovolve's
// probes run it (WicProbe "wicownc", MagickPictureDecoder), with the sizes each gives.
#if WINDOWS
using ImageMagick;
using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Imaging;
using Trovolve.Domain.ValueObjects;
using Trovolve.Tests;

namespace StandInProbe;

static class Steps
{
    public static double[] SignatureLuma(byte[] rgb, int w, int h) => Luma(rgb, w, h);
    public static double AffLuma(double[] x, double[] y) => Aff(x, y);

    static double[] Luma(byte[] rgb, int w, int h)
    {
        byte[] work = rgb; int ww = w, wh = h;
        if (Math.Max(w, h) > ImageFingerprint.WorkEdge)
        {
            (ww, wh) = DecodedPicture.Fit(w, h, ImageFingerprint.WorkEdge);
            work = Pixels.Resize(rgb, w, h, ww, wh);
        }
        var s = Pixels.Resize(work, ww, wh, ImageFingerprint.SignatureEdge, ImageFingerprint.SignatureEdge);
        return [.. Enumerable.Range(0, s.Length / 3).Select(i => 0.299 * s[i * 3] + 0.587 * s[i * 3 + 1] + 0.114 * s[i * 3 + 2])];
    }

    static double Aff(double[] x, double[] y)
    {
        double mx = x.Average(), my = y.Average();
        double sx = Math.Sqrt(x.Select(v => (v - mx) * (v - mx)).Average()), sy = Math.Sqrt(y.Select(v => (v - my) * (v - my)).Average());
        return x.Zip(y).Select(p => Math.Abs((p.First - mx) / sx - (p.Second - my) / sy)).Average() * (sx + sy) / 2;
    }

    public static async Task RunAsync(string[] files)
    {
        Console.WriteLine("| Picture | stored: sizes, affLuma | rebuilt stored | probes: sizes, affLuma |\n|---|---|---|---|");
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var (wic, w, h) = WicProbe.Stored(bytes);
            using var image = new MagickImage(bytes, new MagickReadSettings { Format = MagickFormat.Heic });
            var mg = image.GetPixels().ToByteArray(PixelMapping.RGB)!;
            var stored = Aff(Luma(wic, w, h), Luma(mg, (int)image.Width, (int)image.Height));
            var rebuilt = Aff(Luma(Rebuild.Picture(wic, w, h, Rebuild.Phase(bytes)), w, h), Luma(mg, (int)image.Width, (int)image.Height));
            var a = await new WicProbe("wicownc").DecodeAsync(bytes, PictureFormat.Heic, default);
            var b = await new MagickPictureDecoder().DecodeAsync(bytes, PictureFormat.Heic, default);
            var probes = a.Width == b.Width && a.Height == b.Height ? Aff(Luma(a.Rgb, a.Width, a.Height), Luma(b.Rgb, b.Width, b.Height)) : double.NaN;
            var r = await new WicProbe("wicownr").DecodeAsync(bytes, PictureFormat.Heic, default);
            var note = WicProbe.LastNote is null ? "own conversion not used" : "own conversion";
            var rebuiltProbe = Aff(Luma(r.Rgb, r.Width, r.Height), Luma(b.Rgb, b.Width, b.Height));
            Console.WriteLine($"| {Path.GetFileName(path)} | {w}×{h} / {image.Width}×{image.Height}, {stored:0.000} | {rebuilt:0.000} | {a.Width}×{a.Height} / {b.Width}×{b.Height}, {probes:0.000} | {rebuiltProbe:0.000} ({note}) |");
        }
    }
}
#endif
