// Issue #67: WIC's chroma upsampling, fitted. libheif repeats each chroma sample over its 2 x 2 block, so its RGB gives the
// samples; WIC's RGB (each channel's midpoint) gives its upsampled chroma. For each of the four places in a block, WIC's
// value is fitted by least squares as a weighted sum of the 3 x 3 samples around it, with a constant.
#if WINDOWS
using ImageMagick;

namespace StandInProbe;

static class FitChroma
{
    public static async Task RunAsync(string[] files)
    {
        var ata = new double[4, 10, 10]; var atb = new double[4, 10]; var count = new long[4];
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var (wic, w, h) = WicProbe.Stored(bytes);
            using var image = new MagickImage(bytes, new MagickReadSettings { Format = MagickFormat.Heic });
            var mg = image.GetPixels().ToByteArray(PixelMapping.RGB)!;
            int cw = w / 2, ch = h / 2;
            var s = new double[cw * ch];
            for (var y = 0; y < ch; y++) for (var x = 0; x < cw; x++) { var i = (2 * y * w + 2 * x) * 3; s[y * cw + x] = HeicDiff.YCbCr(mg[i], mg[i + 1], mg[i + 2]).Cb; }
            for (var y = 2; y < h - 2; y += 3)
                for (var x = 2; x < w - 2; x += 3)
                {
                    int sx = x / 2, sy = y / 2, q = (y % 2) * 2 + (x % 2);
                    if (sx < 1 || sy < 1 || sx >= cw - 1 || sy >= ch - 1) continue;
                    var i = (y * w + x) * 3;
                    var target = HeicDiff.YCbCr(wic[i] + 0.5, wic[i + 1] + 0.5, wic[i + 2] + 0.5).Cb;
                    var v = new double[10];
                    for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++) v[(dy + 1) * 3 + dx + 1] = s[(sy + dy) * cw + sx + dx] - 128;
                    v[9] = 1;
                    for (var a = 0; a < 10; a++) { atb[q, a] += v[a] * (target - 128); for (var b = 0; b < 10; b++) ata[q, a, b] += v[a] * v[b]; }
                    count[q]++;
                }
        }
        string[] places = ["top left", "top right", "bottom left", "bottom right"];
        for (var q = 0; q < 4; q++)
        {
            var m = new double[10, 11];
            for (var a = 0; a < 10; a++) { for (var b = 0; b < 10; b++) m[a, b] = ata[q, a, b]; m[a, 10] = atb[q, a]; }
            for (var c = 0; c < 10; c++)
            {
                var p = c; for (var r = c + 1; r < 10; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[p, c])) p = r;
                for (var k = 0; k < 11; k++) (m[c, k], m[p, k]) = (m[p, k], m[c, k]);
                for (var r = 0; r < 10; r++) if (r != c) { var f = m[r, c] / m[c, c]; for (var k = 0; k < 11; k++) m[r, k] -= f * m[c, k]; }
            }
            var wts = Enumerable.Range(0, 10).Select(a => m[a, 10] / m[a, a]).ToArray();
            Console.WriteLine($"{places[q]} ({count[q]:N0}): rows above / same / below, columns left / same / right; constant {wts[9]:+0.00;-0.00}");
            for (var r = 0; r < 3; r++) Console.WriteLine($"   {wts[r * 3]:0.000}  {wts[r * 3 + 1]:0.000}  {wts[r * 3 + 2]:0.000}");
        }
    }
}
#endif
