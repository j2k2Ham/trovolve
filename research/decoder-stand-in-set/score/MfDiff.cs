// Issue #69: each HEIC through Media Foundation's HEVC decoder (MfHevc) against libheif (Magick.NET) and WIC, as decoded
// (turned upright by the HEIF, no colour transform): the share of channel values exactly libheif's, the mean difference,
// affLuma on the signature, and the time each takes.
#if WINDOWS
using System.Diagnostics;
using ImageMagick;

namespace StandInProbe;

static class MfDiff
{
    public static async Task RunAsync(string[] files)
    {
        Console.WriteLine("| Picture | tiles, irot | MF vs libheif: exact, mean, affLuma | WIC vs libheif: exact, mean, affLuma | ms: MF, WIC, libheif |\n|---|---|---|---|---|");
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            try
            {
                var heif = HeifFile.Read(bytes);
                var watch = Stopwatch.StartNew();
                heif = HeifFile.Read(bytes);
                var readMs = watch.Elapsed.TotalMilliseconds;
                var planes = MfHevc.Decode(heif, out var decodeMs);
                watch.Restart();
                var (mf, w, h) = MfHevc.Rgb(planes, heif);
                var convertMs = watch.Elapsed.TotalMilliseconds;
                var mfMs = readMs + decodeMs + convertMs;
                watch.Restart();
                var (wic, ww, wh) = WicProbe.Stored(bytes);
                var wicMs = watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                using var image = new MagickImage(bytes, new MagickReadSettings { Format = MagickFormat.Heic });
                var mg = image.GetPixels().ToByteArray(PixelMapping.RGB)!;
                var mgMs = watch.Elapsed.TotalMilliseconds;
                string Against(byte[] a, int aw, int ah)
                {
                    if (aw != image.Width || ah != image.Height) return $"size {aw}×{ah} against {image.Width}×{image.Height}";
                    long same = 0; double d = 0;
                    for (var i = 0; i < a.Length; i++) { if (a[i] == mg[i]) same++; d += Math.Abs(a[i] - mg[i]); }
                    var aff = Steps.AffLuma(Steps.SignatureLuma(a, aw, ah), Steps.SignatureLuma(mg, aw, ah));
                    return $"{(double)same / a.Length:P1}, {d / a.Length:0.000}, {aff:0.000}";
                }
                Console.WriteLine($"| {Path.GetFileName(path)} | {heif.Tiles.Count} ({heif.Columns}×{heif.Rows}), {heif.Quarters}{(heif.Mirror is null ? "" : $" imir {heif.Mirror}")}{(heif.Cropped ? " clap" : "")} | {Against(mf, w, h)} | {Against(wic, ww, wh)} | {mfMs:0} (HEIF {readMs:0}, HEVC {decodeMs:0}, RGB and turning {convertMs:0}), {wicMs:0}, {mgMs:0} |");
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.WriteLine($"| {Path.GetFileName(path)} | {ex.GetType().Name}: {ex.Message} |");
            }
        }
        Console.WriteLine($"\nDecoder: {MfHevc.Decoder}");
    }
}
#endif
