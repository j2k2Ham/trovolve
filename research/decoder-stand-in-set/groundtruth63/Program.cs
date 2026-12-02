// Issue #63: the ground truth's measures again, with corrected WIC's colour step swapped for Trovolve's own conversion of a
// matrix ICC profile to sRGB (WIC's HEIC bias added first). nclx HEIC and pictures with no profile keep corrected WIC's record.
// Usage: Gt63 <measures-steady.jsonl> <out.jsonl>
using System.Text.Json;
using System.Text.Json.Nodes;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;

var lines = File.ReadAllLines(args[0]).Where(l => l.Length > 0).ToList();
var output = new string[lines.Count];
var probe = new StandInProbe.WicProbe("wicownc");
int done = 0, own = 0, kept = 0, absent = 0;
await Parallel.ForEachAsync(Enumerable.Range(0, lines.Count), new ParallelOptions { MaxDegreeOfParallelism = 6 }, async (i, ct) =>
{
    var rec = JsonNode.Parse(lines[i])!.AsObject();
    var colour = rec["colour"]?.GetValue<string>();
    // A picture on a disk not connected keeps corrected WIC's record, and is counted.
    if (!File.Exists(rec["file"]!.GetValue<string>())) { Interlocked.Increment(ref absent); }
    else if (rec["error"] is null && colour is not ("nclx 12/1/6" or "nclx 2/2/6"))
    {
        var bytes = await File.ReadAllBytesAsync(rec["file"]!.GetValue<string>(), ct);
        var format = PictureSignature.Of(bytes.AsSpan(0, Math.Min(bytes.Length, PictureSignature.Needed)))!.Value;
        var t = System.Diagnostics.Stopwatch.StartNew();
        var picture = await probe.DecodeAsync(bytes, format, ct);
        if (StandInProbe.WicProbe.LastNote is { } note)
        {
            rec["wicc"] = JsonSerializer.SerializeToNode(Measure(picture, t));
            rec["profile"] = note;
            Interlocked.Increment(ref own);
        }
        else Interlocked.Increment(ref kept);
    }
    else Interlocked.Increment(ref kept);
    output[i] = rec.ToJsonString();
    if (Interlocked.Increment(ref done) % 200 == 0) Console.WriteLine(done);
});
await File.WriteAllLinesAsync(args[1], output);
Console.WriteLine($"done: {own} converted by Trovolve, {kept} kept as corrected WIC, {absent} not found (kept)");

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
