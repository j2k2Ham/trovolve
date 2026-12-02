// Issue #69: the ground truth's HEIC measured again through Media Foundation's HEVC decoder, made into RGB as libheif does,
// then into sRGB by Trovolve: an ICC profile by its matrix, nclx 12/1/6 as Display P3 with the sRGB curve (issue #54), nclx
// 2/2/6 and no colour box as they are. Every other record is kept as the input has it (issue #63's run, WIC's colour
// converted by Trovolve). The measures are the ground-truth tool's own (tools/steady), so its scorer reads them.
// Usage: StandIn gt69 <measures in> <measures out> <a picture with Apple's Display P3 profile>
#if WINDOWS
using System.Text.Json;
using System.Text.Json.Nodes;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;

namespace StandInProbe;

static class GroundTruth69
{
    public static async Task RunAsync(string input, string output, string p3Picture)
    {
        var p3 = WicProbe.IccOf(await File.ReadAllBytesAsync(p3Picture)) ?? throw new InvalidOperationException("no Display P3 profile there");
        var lines = File.ReadAllLines(input).Where(l => l.Length > 0).ToList();
        var outLines = new string[lines.Count];
        int done = 0, heic = 0, kept = 0, failed = 0;
        await Parallel.ForEachAsync(Enumerable.Range(0, lines.Count), new ParallelOptions { MaxDegreeOfParallelism = 4 }, async (i, ct) =>
        {
            var rec = JsonNode.Parse(lines[i])!.AsObject();
            var file = rec["file"]!.GetValue<string>();
            if (rec["fmt"]?.GetValue<string>() == "Heic" && File.Exists(file))
            {
                try
                {
                    var bytes = await File.ReadAllBytesAsync(file, ct);
                    var colour = rec["colour"]?.GetValue<string>();
                    var t = System.Diagnostics.Stopwatch.StartNew();
                    var heif = HeifFile.Read(bytes);
                    var (rgb, w, h) = MfHevc.Rgb(MfHevc.Decode(heif, out _), heif);
                    var profile = colour == "nclx 12/1/6" ? p3 : colour is "nclx 2/2/6" or "none" ? null : WicProbe.IccOf(bytes);
                    if (profile is not null) rgb = WicProbe.ToSrgb(rgb, w, h, profile) ?? rgb;
                    rec["wicc"] = JsonSerializer.SerializeToNode(Measure(new DecodedPicture(w, h, rgb), t));
                    rec["route"] = "media foundation";
                    Interlocked.Increment(ref heic);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    rec["mfError"] = ex.Message;
                    Interlocked.Increment(ref failed);
                }
            }
            else Interlocked.Increment(ref kept);
            outLines[i] = rec.ToJsonString();
            if (Interlocked.Increment(ref done) % 100 == 0) Console.WriteLine(done);
        });
        await File.WriteAllLinesAsync(output, outLines);
        Console.WriteLine($"done: {heic} HEIC through Media Foundation, {failed} failed (kept as before), {kept} other records kept");
    }

    static object Measure(DecodedPicture whole, System.Diagnostics.Stopwatch t)
    {
        var work = Reduce(whole, ImageFingerprint.WorkEdge);
        var signature = Pixels.Resize(work.Rgb, work.Width, work.Height, ImageFingerprint.SignatureEdge, ImageFingerprint.SignatureEdge);
        var half = Reduce(work, ImageFingerprint.WorkEdge / 2);
        var luma = Luma(work);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var (ten, tenn) = Tenengrad(luma, work.Width, work.Height);
        var tenMs = sw.Elapsed.TotalMilliseconds;
        return new
        {
            w = whole.Width, h = whole.Height,
            sig = Convert.ToHexString(signature), hash = ImageFingerprint.PerceptualHash(signature).ToString("x16"),
            lap = ImageFingerprint.Sharpness(work.Rgb, work.Width, work.Height),
            lap256 = ImageFingerprint.Sharpness(half.Rgb, half.Width, half.Height),
            ten, tenn, tenMs = Math.Round(tenMs, 2), ms = t.ElapsedMilliseconds,
        };
    }

    static DecodedPicture Reduce(DecodedPicture p, int maxEdge)
    {
        if (Math.Max(p.Width, p.Height) <= maxEdge) return p;
        var (across, down) = DecodedPicture.Fit(p.Width, p.Height, maxEdge);
        return new DecodedPicture(across, down, Pixels.Resize(p.Rgb, p.Width, p.Height, across, down));
    }

    static double[] Luma(DecodedPicture p)
    {
        var luma = new double[p.Width * p.Height];
        for (var i = 0; i < luma.Length; i++) luma[i] = 0.299 * p.Rgb[i * 3] + 0.587 * p.Rgb[i * 3 + 1] + 0.114 * p.Rgb[i * 3 + 2];
        return luma;
    }

    // Tenengrad in the sharpest of the same 4x4 tiles today's measure uses; and divided by the tile's own luma variance.
    static (double Ten, double TenNorm) Tenengrad(double[] l, int width, int height)
    {
        const int tiles = ImageFingerprint.SharpnessTiles;
        if (width < tiles * 3 || height < tiles * 3) return (0, 0);
        double best = 0, bestNorm = 0;
        for (var ty = 0; ty < tiles; ty++)
            for (var tx = 0; tx < tiles; tx++)
            {
                int x0 = Math.Max(1, tx * width / tiles), x1 = Math.Min(width - 1, (tx + 1) * width / tiles);
                int y0 = Math.Max(1, ty * height / tiles), y1 = Math.Min(height - 1, (ty + 1) * height / tiles);
                double grad = 0, sum = 0, squares = 0;
                for (var y = y0; y < y1; y++)
                    for (var x = x0; x < x1; x++)
                    {
                        var a = y * width + x;
                        var gx = l[a - width + 1] + 2 * l[a + 1] + l[a + width + 1] - l[a - width - 1] - 2 * l[a - 1] - l[a + width - 1];
                        var gy = l[a + width - 1] + 2 * l[a + width] + l[a + width + 1] - l[a - width - 1] - 2 * l[a - width] - l[a - width + 1];
                        grad += gx * gx + gy * gy;
                        sum += l[a]; squares += l[a] * l[a];
                    }
                var n = (double)(x1 - x0) * (y1 - y0);
                var ten = grad / n;
                var variance = squares / n - (sum / n) * (sum / n);
                best = Math.Max(best, ten);
                if (variance >= 4) bestNorm = Math.Max(bestNorm, ten / variance);
            }
        return (best, bestNorm);
    }
}
#endif
