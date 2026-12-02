// Issue #67: which alignment of the chroma's 2 x 2 blocks rebuilds each HEIC closest to libheif, beside the rotation its
// HEIF says (irot quarters, imir) and the sizes.
#if WINDOWS
using ImageMagick;

namespace StandInProbe;

static class Phases
{
    public static async Task RunAsync(string[] files)
    {
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var (wic, w, h) = WicProbe.Stored(bytes);
            using var image = new MagickImage(bytes, new MagickReadSettings { Format = MagickFormat.Heic });
            var mg = image.GetPixels().ToByteArray(PixelMapping.RGB)!;
            var turn = Heif.PrimaryTurn(bytes);
            var results = new List<string>();
            foreach (var (px, py) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
            {
                var r = Rebuild.Picture(wic, w, h, (px, py));
                double d = 0; for (var i = 0; i < r.Length; i++) d += Math.Abs(r[i] - mg[i]);
                results.Add($"({px},{py}) {d / r.Length:0.000}");
            }
            Console.WriteLine($"{Path.GetFileName(path)} {w}x{h} irot {turn.Quarters} imir {turn.Mirrored}: {string.Join("  ", results)}");
        }
    }
}
#endif
