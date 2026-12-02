#:package Magick.NET-Q8-AnyCPU@15.1.0
using ImageMagick;
// For each original HEIC, decode it and its nclx twins through libheif (Magick.NET), with no colour conversion,
// and count pixels that differ: the twins change only the colour box, so the samples must be the same.
var src = args[0]; var made = args[1];
foreach (var path in Directory.GetFiles(src, "IMG_*.HEIC").OrderBy(p => p))
{
    using var a = new MagickImage(path);
    var pa = a.GetPixels().ToByteArray(PixelMapping.RGB)!;
    var line = $"{Path.GetFileName(path)} {a.Width}x{a.Height}";
    foreach (var v in new[] { "12-1-6", "12-13-6", "1-13-6" })
    {
        using var b = new MagickImage(Path.Combine(made, v, Path.GetFileName(path)));
        var pb = b.GetPixels().ToByteArray(PixelMapping.RGB)!;
        var diff = 0; var max = 0;
        for (var i = 0; i < pa.Length; i++) { var d = Math.Abs(pa[i] - pb[i]); if (d > 0) diff++; max = Math.Max(max, d); }
        line += $" | {v}: {b.Width}x{b.Height} icc={(b.GetColorProfile() != null)} differ={diff} max={max}";
    }
    Console.WriteLine(line);
}
