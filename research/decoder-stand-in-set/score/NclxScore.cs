// Issue #70: the nclx twins of the stand-in set's HEIC (nclx/make_nclx.py, issue #65) scored through each decoder.
//   A. each twin against the original through the same decoder: does the decoder read the colour box, and how?
//   B. each twin against the original through Magick.NET, the yardstick of ADR 0003. libheif decodes every twin to the
//      original's very samples, so the ADR's rendering of a twin (nclx 12/x/6 as Display P3 with the sRGB curve) is
//      Magick.NET's reading of the original;
//   C. each twin against its capture's iPhone JPEG, both through the same decoder: Magick.NET's verdict on the original
//      and that JPEG, and within 0.40 (ADR 0003's bar).
// Usage: StandIn nclx <set> <measures folder>; the set holds originals/, iphone-jpeg/ and nclx/<p>-<t>-<m>/.
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace StandInProbe;

static class NclxScore
{
    static readonly string[] Variants = ["12-1-6", "12-13-6", "1-13-6"];
    const double Bar = 0.40;

    sealed record M(string File, int W, int H, ulong Hash, double[] Luma, double[] Gradient, double[] Mean, double Lap);

    public static void Run(string set, string measuresDir)
    {
        var decoders = System.IO.Directory.GetFiles(measuresDir, "*.jsonl").ToDictionary(f => Path.GetFileNameWithoutExtension(f), Load);
        var yard = decoders["magick"];
        var taken = new Dictionary<string, DateTime?>();
        DateTime? Taken(string rel) => taken.TryGetValue(rel, out var t) ? t : taken[rel] = ReadTaken(Path.Combine(set, rel));

        (MatchKind? Kind, double Aff) Judge(Dictionary<string, M> d, string a, string b, string? nameA = null)
        {
            var (pa, pb) = (d[a], d[b]);
            var aff = Normalised(pa.Luma, pb.Luma);
            if (BitOperations.PopCount(pa.Hash ^ pb.Hash) > PhotoMatcher.CandidateBits) return (null, aff);
            double ra = (double)pa.W / pa.H, rb = (double)pb.W / pb.H;
            if (Math.Abs(ra - rb) / Math.Max(ra, rb) > PhotoMatcher.AspectTolerance) return (null, aff);
            if (Normalised(pa.Gradient, pb.Gradient) > PhotoMatcher.SimilarDifference) return (null, aff);
            return (IsSame(nameA ?? Path.GetFileName(a), Path.GetFileName(b), Taken(a), Taken(b), aff) ? MatchKind.SamePicture : MatchKind.Similar, aff);
        }
        static string V(MatchKind? k) => k switch { MatchKind.SamePicture => "duplicate", MatchKind.Similar => "similar", _ => "not matched" };

        // The JPEG the iPhone made of each HEIC: IMG_3043.HEIC's and IMG_E3045.HEIC's are IMG_3043.JPEG and IMG_3045.JPEG;
        // an original that was edited has none of its own (its JPEG is the edit's).
        string? JpegOf(string name)
        {
            var n = Path.GetFileNameWithoutExtension(name).Replace("IMG_E", "IMG_");
            var edited = name.StartsWith("IMG_E", StringComparison.Ordinal);
            if (!edited && File.Exists(Path.Combine(set, "originals", $"IMG_E{n[4..]}.HEIC"))) return null;
            var jpeg = $"iphone-jpeg/{n}.JPEG";
            return File.Exists(Path.Combine(set, jpeg)) ? jpeg : null;
        }

        var names = System.IO.Directory.GetFiles(Path.Combine(set, "nclx", Variants[0])).Select(p => Path.GetFileName(p)!).Order(StringComparer.Ordinal).ToList();
        Console.WriteLine($"# The nclx twins scored (#70)\n\n{names.Count} HEIC, {names.Count * Variants.Length} twins; decoders: {string.Join(", ", decoders.Keys.Order())}. The yardstick is Magick.NET's reading of each original.\n");
        foreach (var (dn, d) in decoders.OrderBy(x => x.Key))
        {
            Console.WriteLine($"## {dn}\n");
            if (!names.All(n => d.ContainsKey($"nclx/{Variants[0]}/{n}"))) { Console.WriteLine("No twins measured.\n"); continue; }
            var originalsVsYard = names.Select(n => Normalised(d[$"originals/{n}"].Luma, yard[$"originals/{n}"].Luma)).ToList();
            Console.WriteLine($"- The originals against Magick.NET's: affLuma median {Median(originalsVsYard):0.000}, max {originalsVsYard.Max():0.000}.");
            foreach (var v in Variants)
            {
                var twins = names.Select(n => (n, t: $"nclx/{v}/{n}", o: $"originals/{n}")).ToList();
                // A. Against the original through the same decoder.
                var shift = twins.Select(x => Enumerable.Range(0, 3).Select(k => d[x.t].Mean[k] - d[x.o].Mean[k]).ToArray()).ToList();
                var light = shift.Select(s => s.Average()).Order().ToList();
                var affSelf = twins.Select(x => Normalised(d[x.t].Luma, d[x.o].Luma)).ToList();
                var sigSame = twins.Count(x => MaxAbs(d[x.t].Mean, d[x.o].Mean) < 0.05 && Normalised(d[x.t].Luma, d[x.o].Luma) < 0.005);
                Console.WriteLine($"\n### nclx {v.Replace('-', '/')}\n");
                Console.WriteLine($"- A. Against the original, same decoder: {sigSame} of {twins.Count} read as the original. Mean level twin − original: R {Median(shift.Select(s => s[0])):+0.00;-0.00}, G {Median(shift.Select(s => s[1])):+0.00;-0.00}, B {Median(shift.Select(s => s[2])):+0.00;-0.00} (median); mean of the three from {light[0]:+0.00;-0.00} to {light[^1]:+0.00;-0.00}. affLuma median {Median(affSelf):0.000}, max {affSelf.Max():0.000}.");
                // B. Against Magick.NET's reading of the original.
                var affYard = twins.Select(x => Normalised(d[x.t].Luma, yard[x.o].Luma)).ToList();
                var yardLight = twins.Select(x => Enumerable.Range(0, 3).Average(k => d[x.t].Mean[k] - yard[x.o].Mean[k])).Order().ToList();
                Console.WriteLine($"- B. Against Magick.NET's original: affLuma median {Median(affYard):0.000}, max {affYard.Max():0.000} (originals {Median(originalsVsYard):0.000} / {originalsVsYard.Max():0.000}); mean level from {yardLight[0]:+0.00;-0.00} to {yardLight[^1]:+0.00;-0.00}.");
                // C. Against the capture's iPhone JPEG.
                var withJpeg = twins.Select(x => (x.n, x.t, x.o, j: JpegOf(x.n))).Where(x => x.j is not null).ToList();
                int agree = 0, over = 0, origOver = 0; var affs = new List<double>(); var origAffs = new List<double>(); var differ = new List<string>();
                foreach (var (n, t, o, j) in withJpeg)
                {
                    var want = Judge(yard, o, j!).Kind;
                    var got = Judge(d, t, j!, n);
                    var orig = Judge(d, o, j!);
                    affs.Add(got.Aff); origAffs.Add(orig.Aff);
                    if (got.Kind == want) agree++; else differ.Add($"{n}: Magick.NET {V(want)}, twin {V(got.Kind)} ({got.Aff:0.000})");
                    if (got.Aff > Bar) over++;
                    if (orig.Aff > Bar) origOver++;
                }
                Console.WriteLine($"- C. Against the capture's iPhone JPEG ({withJpeg.Count}): Magick.NET's verdict on {agree}; over {Bar:0.00} {over} (the originals {origOver}); affLuma median {Median(affs):0.000}, max {affs.Max():0.000} (the originals {Median(origAffs):0.000} / {origAffs.Max():0.000}).");
                foreach (var line in differ) Console.WriteLine($"  - {line}");
                // Sharpness against Magick.NET's original.
                var lap = twins.Select(x => d[x.t].Lap / yard[x.o].Lap).Order().ToList();
                Console.WriteLine($"- Sharpness against Magick.NET's original: ratio {lap[0]:0.000} to {lap[^1]:0.000}.");
            }
            Console.WriteLine();
        }
    }

    static double MaxAbs(double[] a, double[] b) => Enumerable.Range(0, a.Length).Max(i => Math.Abs(a[i] - b[i]));

    static Dictionary<string, M> Load(string path)
    {
        var all = new Dictionary<string, M>();
        foreach (var line in File.ReadLines(path).Where(l => l.Length > 0))
        {
            var e = JsonDocument.Parse(line).RootElement;
            if (e.TryGetProperty("error", out _)) continue;
            var sig = Convert.FromHexString(e.GetProperty("sig").GetString()!);
            var px = sig.Length / 3;
            var luma = Enumerable.Range(0, px).Select(i => 0.299 * sig[i * 3] + 0.587 * sig[i * 3 + 1] + 0.114 * sig[i * 3 + 2]).ToArray();
            var mean = Enumerable.Range(0, 3).Select(k => Enumerable.Range(0, px).Average(i => (double)sig[i * 3 + k])).ToArray();
            const int n = ImageFingerprint.SignatureEdge;
            var g = new List<double>(2 * n * (n - 1));
            for (var y = 0; y < n; y++) for (var x = 0; x < n - 1; x++) g.Add(luma[y * n + x + 1] - luma[y * n + x]);
            for (var y = 0; y < n - 1; y++) for (var x = 0; x < n; x++) g.Add(luma[(y + 1) * n + x] - luma[y * n + x]);
            var file = e.GetProperty("file").GetString()!;
            all[file] = new M(file, e.GetProperty("w").GetInt32(), e.GetProperty("h").GetInt32(),
                ulong.Parse(e.GetProperty("hash").GetString()!, NumberStyles.HexNumber), luma, [.. g], mean, e.GetProperty("lap").GetDouble());
        }
        return all;
    }

    static double Median(IEnumerable<double> xs) { var l = xs.Order().ToList(); return l.Count == 0 ? double.NaN : l[l.Count / 2]; }

    // As the stand-in tool's Score: affLuma and gradNorm, the capture time, and PhotoMatcher's rule for the same picture.
    static double Normalised(double[] x, double[] y)
    {
        var (mx, sx) = Stats(x); var (my, sy) = Stats(y);
        if (sx < 1e-6 || sy < 1e-6) return Math.Abs(mx - my);
        double total = 0;
        for (var i = 0; i < x.Length; i++) total += Math.Abs((x[i] - mx) / sx - (y[i] - my) / sy);
        return total / x.Length * (sx + sy) / 2;
    }

    static (double Mean, double Sd) Stats(double[] v)
    {
        var mean = v.Average();
        return (mean, Math.Sqrt(v.Sum(t => (t - mean) * (t - mean)) / v.Length));
    }

    static DateTime? ReadTaken(string path)
    {
        try
        {
            var sub = ImageMetadataReader.ReadMetadata(path).OfType<ExifSubIfdDirectory>().FirstOrDefault();
            if (sub is null || !sub.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var t)) return null;
            var fraction = sub.GetDescription(ExifDirectoryBase.TagSubsecondTimeOriginal)?.Trim();
            if (fraction is { Length: > 0 } && fraction.All(char.IsAsciiDigit))
                t = t.AddTicks(long.Parse(fraction.Length > 7 ? fraction[..7] : fraction.PadRight(7, '0'), CultureInfo.InvariantCulture));
            return t;
        }
        catch (ImageProcessingException) { return null; }
    }

    static bool IsSame(string a, string b, DateTime? ta, DateTime? tb, double difference)
    {
        if (PhotoNaming.IsEditedRender(a) != PhotoNaming.IsEditedRender(b)) return false;
        if (ta is { } x && tb is { } y)
        {
            var tolerance = x.Millisecond != 0 && y.Millisecond != 0 ? TimeSpan.FromMilliseconds(10) : TimeSpan.FromSeconds(1);
            return (x - y).Duration() <= tolerance && difference <= PhotoMatcher.SameDifference;
        }
        if (ta.HasValue != tb.HasValue) return difference <= PhotoMatcher.SameDifference;
        return difference <= PhotoMatcher.UnconfirmedSameDifference;
    }
}
