// The stand-in set measured through each decoder and the decoders scored against corrected WIC (issue #61).
//
//   StandIn make <set>                          the made copies, into <set>/made (Magick.NET, as the ground truth's were made)
//   StandIn measure <decoder> <set> <out.jsonl> [command]
//       decoder: magick, wic, wicc (Windows), imageio (a Mac: Trovolve's own ImageIOPictureDecoder), or any other name
//       with a command that decodes one picture: {in} the file, {rel} its path in the set, {uti} its type, {out} where to
//       write it (width and height as little-endian int32, then RGB, row by row from the top, upright, in sRGB).
//   StandIn score <set> <measures folder>       every <decoder>.jsonl there, held to wicc.jsonl and magick.jsonl
//   StandIn nclx <set> <measures folder>        the nclx twins (in <set>/nclx, issue #70) against the originals and Magick.NET
//   StandIn other <set> <measures folder>       issue #82's copies in other profiles and formats (<set>/other), each against
//       its original, the iPhone's JPEG of it and Magick.NET's reading of the same file
//   STANDIN_SAME sets the limit same-capture pairs are held to (0.35 by #57; 0.40 by ADR 0003).
//
// Every picture is decoded whole and reduced by Trovolve's own Pixels to 512, as PictureAnalyzer does; the signature,
// perceptual hash and sharpness are Trovolve's. Matching is PhotoMatcher's with the measures of ADR 0002: affLuma for the
// same picture, gradNorm for similar shots, limits 0.5 (both capture times or one), 0.2 (neither) and 2.0.
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ImageMagick;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;
using Trovolve.Tests;
#if WINDOWS
using Trovolve.Desktop.Imaging;
#endif

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
switch (args[0])
{
    case "make": Make(args[1]); break;
    case "measure": await MeasureAsync(args[1], args[2], args[3], args.Length > 4 ? args[4] : null); break;
    case "score": Score(args[1], args[2]); break;
    case "nclx": StandInProbe.NclxScore.Run(args[1], args[2]); break;
    case "other": Other(args[1], args[2]); break;
#if WINDOWS
    case "pixdiff": await StandInProbe.PixDiff.RunAsync(args[1..]); break;
    case "intents": await StandInProbe.Intents.RunAsync(args[1..]); break;
    case "grid": await StandInProbe.Grid.RunAsync(args[1..]); break;
    case "heicdiff": await StandInProbe.HeicDiff.RunAsync(args[1..]); break;
    case "lumadiff": await StandInProbe.LumaDiff.RunAsync(args[1..]); break;
    case "rebuild": await StandInProbe.Rebuild.RunAsync(args[1..]); break;
    case "steps": await StandInProbe.Steps.RunAsync(args[1..]); break;
    case "phases": await StandInProbe.Phases.RunAsync(args[1..]); break;
    case "fitchroma": await StandInProbe.FitChroma.RunAsync(args[1..]); break;
    case "emulate": await StandInProbe.Emulate.RunAsync(args[1..]); break;
    case "tiles": await StandInProbe.Tiles.RunAsync(args[1..]); break;
    case "mfdiff": await StandInProbe.MfDiff.RunAsync(args[1..]); break;
    case "gt69": await StandInProbe.GroundTruth69.RunAsync(args[1], args[2], args[3]); break;
#endif
    default: throw new ArgumentException($"Unknown mode {args[0]}");
}

// The pictures of the set, by their path in it: videos and edit sidecars are not pictures.
static List<string> Pictures(string set) =>
    [.. new[] { "originals", "iphone-jpeg", "made", "nclx/12-1-6", "nclx/12-13-6", "nclx/1-13-6", "other/profiles", "other/formats", "other/sharing" }.Where(f => System.IO.Directory.Exists(Path.Combine(set, f)))
        .SelectMany(f => System.IO.Directory.GetFiles(Path.Combine(set, f)).Select(p => $"{f}/{Path.GetFileName(p)}"))
        .Where(p => Path.GetExtension(p).ToUpperInvariant() is ".HEIC" or ".JPG" or ".JPEG" or ".PNG" or ".TIF" or ".TIFF" or ".GIF" or ".BMP" or ".WEBP")
        .Order(StringComparer.Ordinal)];

// Copies made the way other programs make them, for the duplicates a person meets that no iPhone made.
static void Make(string set)
{
    string[] sources = ["IMG_3043", "IMG_3044", "IMG_3049", "IMG_3052", "IMG_3056", "IMG_3058", "IMG_3059", "IMG_3091", "IMG_3094", "IMG_3109", "IMG_3137", "IMG_E3047"];
    var outDir = Path.Combine(set, "made");
    System.IO.Directory.CreateDirectory(outDir);
    foreach (var id in sources)
    {
        using var original = new MagickImage(Path.Combine(set, "originals", id + ".HEIC"));
        original.AutoOrient();
        original.ColorSpace = ColorSpace.sRGB;
        using (var a = original.Clone()) { a.Quality = 70; a.Format = MagickFormat.Jpeg; a.Write(Path.Combine(outDir, $"{id}.recompressed.jpg")); }
        using (var b = original.Clone()) { b.Resize(new Percentage(50)); b.Quality = 85; b.Format = MagickFormat.Jpeg; b.Write(Path.Combine(outDir, $"{id}.resized.jpg")); }
        using (var c = original.Clone())
        {
            // A messaging app turns the colour into sRGB before it drops the profile.
            c.TransformColorSpace(ColorProfiles.SRGB);
            c.Resize(new MagickGeometry(1600, 1600)); c.Strip(); c.Quality = 78; c.Format = MagickFormat.Jpeg;
            c.Write(Path.Combine(outDir, $"{id}.stripped.jpg"));
        }
        Console.WriteLine(id);
    }
}

static async Task MeasureAsync(string decoderName, string set, string outPath, string? command)
{
    IPictureDecoder? decoder = decoderName switch
    {
        _ when decoderName.StartsWith("magick", StringComparison.Ordinal) => new MagickPictureDecoder(),
#if WINDOWS
        "wic" or "wicc" => new WicPictureDecoder(),
        "wic16" or "wic8" or "wicraw" or "wicown" or "wicownc" or "wicownr" or "mfown" => new StandInProbe.WicProbe(decoderName),
#endif
        "imageio" when OperatingSystem.IsMacOS() => new ImageIOPictureDecoder(),
        _ => null,
    };
    if (decoder is null && command is null) throw new ArgumentException($"{decoderName} needs a command");
    var files = Pictures(set);
    var records = new string?[files.Count];
    var sw = Stopwatch.StartNew();
    await Parallel.ForEachAsync(Enumerable.Range(0, files.Count), new ParallelOptions { MaxDegreeOfParallelism = decoder is null ? 1 : 4 }, async (i, ct) =>
    {
        var rel = files[i];
        var bytes = await File.ReadAllBytesAsync(Path.Combine(set, rel), ct);
        var format = PictureSignature.Of(bytes.AsSpan(0, Math.Min(bytes.Length, PictureSignature.Needed)))!.Value;
        var rec = new Dictionary<string, object?> { ["file"] = rel, ["sha256"] = Convert.ToHexString(SHA256.HashData(bytes)), ["fmt"] = format.ToString() };
        try
        {
            if (format == PictureFormat.Heic) rec["colour"] = Heif.PrimaryColour(bytes);
            var t = Stopwatch.StartNew();
            var picture = decoder is not null ? await decoder.DecodeAsync(bytes, format, ct) : External(command!, Path.GetFullPath(Path.Combine(set, rel)), rel, format);
            if (decoderName == "wicc" && format == PictureFormat.Heic)
            {
                var colour = (string)rec["colour"]!;
                var wide = colour == "nclx 12/1/6";
                picture = Correct.Picture(picture, colour is "nclx 12/1/6" or "nclx 2/2/6", wide, p3: wide);
            }
            rec["ms"] = t.ElapsedMilliseconds;
#if WINDOWS
            if (StandInProbe.WicProbe.LastNote is { } note) rec["profile"] = note;
#endif
            foreach (var (k, v) in Measure(picture)) rec[k] = v;
        }
        catch (Exception ex) { rec["error"] = ex.GetType().Name + ": " + ex.Message; }
        records[i] = JsonSerializer.Serialize(rec);
        Console.WriteLine($"{decoderName} {rel}{(rec.ContainsKey("error") ? " ERROR " + rec["error"] : "")}");
    });
    await File.WriteAllLinesAsync(outPath, records!);
    Console.WriteLine($"{decoderName}: {files.Count} pictures in {sw.Elapsed.TotalSeconds:0} s, {records.Count(r => r!.Contains("\"error\""))} errors");
}

// One picture decoded by a program of the platform's own: an iPhone simulator's or an Android emulator's.
static DecodedPicture External(string command, string path, string rel, PictureFormat format)
{
    var outFile = Path.Combine(Path.GetTempPath(), $"standin-{Guid.NewGuid():N}.rgb");
    try
    {
        var uti = format switch
        {
            PictureFormat.Jpeg => "public.jpeg", PictureFormat.Png => "public.png", PictureFormat.Gif => "com.compuserve.gif",
            PictureFormat.Bmp => "com.microsoft.bmp", PictureFormat.Tiff => "public.tiff", PictureFormat.WebP => "org.webmproject.webp",
            _ => "public.heic",
        };
        var line = command.Replace("{in}", path).Replace("{rel}", rel).Replace("{uti}", uti).Replace("{out}", outFile);
        using var p = Process.Start(new ProcessStartInfo("/bin/bash", ["-c", line]) { RedirectStandardError = true })!;
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new InvalidOperationException($"exit {p.ExitCode}: {err.Trim()}");
        var bytes = File.ReadAllBytes(outFile);
        int w = BitConverter.ToInt32(bytes, 0), h = BitConverter.ToInt32(bytes, 4);
        if (bytes.Length != 8 + w * h * 3) throw new InvalidDataException($"{bytes.Length} bytes for {w} x {h}: {err.Trim()}");
        return new DecodedPicture(w, h, bytes[8..]);
    }
    finally { File.Delete(outFile); }
}

// What Trovolve keeps of a picture: its size, the 32 x 32 signature, the perceptual hash and the sharpness at 512.
static Dictionary<string, object> Measure(DecodedPicture whole)
{
    var work = Reduce(whole, ImageFingerprint.WorkEdge);
    var signature = Pixels.Resize(work.Rgb, work.Width, work.Height, ImageFingerprint.SignatureEdge, ImageFingerprint.SignatureEdge);
    return new()
    {
        ["w"] = whole.Width, ["h"] = whole.Height,
        ["sig"] = Convert.ToHexString(signature), ["hash"] = ImageFingerprint.PerceptualHash(signature).ToString("x16"),
        ["lap"] = ImageFingerprint.Sharpness(work.Rgb, work.Width, work.Height),
    };
}

static DecodedPicture Reduce(DecodedPicture p, int maxEdge)
{
    if (Math.Max(p.Width, p.Height) <= maxEdge) return p;
    var (across, down) = DecodedPicture.Fit(p.Width, p.Height, maxEdge);
    return new DecodedPicture(across, down, Pixels.Resize(p.Rgb, p.Width, p.Height, across, down));
}

static void Score(string set, string measuresDir)
{
    var decoders = System.IO.Directory.GetFiles(measuresDir, "*.jsonl").ToDictionary(f => Path.GetFileNameWithoutExtension(f), Load);
    var files = Pictures(set);
    var taken = files.ToDictionary(f => f, f => Taken(Path.Combine(set, f)));
    var truth = Truth(files);
    Console.WriteLine($"# The stand-in set scored\n\n{files.Count} pictures; decoders: {string.Join(", ", decoders.Keys.Order())}.\n");
    foreach (var (name, recs) in decoders.OrderBy(d => d.Key))
    {
        var errors = recs.Values.Where(r => r.Error is not null).ToList();
        Console.WriteLine($"- {name}: {recs.Count} measured, {errors.Count} could not be decoded{(errors.Count > 0 ? ": " + string.Join("; ", errors.Select(e => $"{e.File} ({e.Error})")) : "")}");
    }

    (MatchKind? Kind, double Aff, double Grad)? Judge(Dictionary<string, Rec> d, string a, string b) => JudgePair(taken, d, a, b);

    var refName = Environment.GetEnvironmentVariable("STANDIN_REF") ?? "wicc";
    var refLabel = refName == "wicc" ? "corrected WIC" : refName;
    var sameLimit = double.Parse(Environment.GetEnvironmentVariable("STANDIN_SAME") ?? "0.35", CultureInfo.InvariantCulture);
    var reference = decoders[refName];
    Console.WriteLine($"Reference: {refName}.");
    var pairs = new List<(string A, string B)>();
    for (var i = 0; i < files.Count; i++) for (var j = i + 1; j < files.Count; j++) pairs.Add((files[i], files[j]));
    var refVerdicts = pairs.ToDictionary(p => p, p => Judge(reference, p.A, p.B));

    foreach (var (name, d) in decoders.OrderBy(x => x.Key))
    {
        Console.WriteLine($"\n## {name}\n");
        // 1. The same verdict as corrected WIC on every pair.
        var differ = new List<string>();
        int compared = 0;
        foreach (var p in pairs)
        {
            var r = refVerdicts[p]; var v = Judge(d, p.A, p.B);
            if (r is null || v is null) continue;
            compared++;
            if (r.Value.Kind != v.Value.Kind)
                differ.Add($"{p.A} / {p.B}: {refLabel} {V(r.Value.Kind)} ({r.Value.Aff:0.00}, {r.Value.Grad:0.00}), {name} {V(v.Value.Kind)} ({v.Value.Aff:0.00}, {v.Value.Grad:0.00})");
        }
        Console.WriteLine($"1. Verdicts unlike {refLabel}'s: {differ.Count} of {compared} pairs.");
        foreach (var line in differ) Console.WriteLine($"   - {line}");

        // 2. Every same-capture pair within the limit by affLuma.
        var same = truth.Where(t => t.Truth == "same").Select(t => (t, j: Judge(d, t.A, t.B))).Where(x => x.j is not null).ToList();
        var over = same.Where(x => x.j!.Value.Aff > sameLimit).ToList();
        Console.WriteLine($"2. Same-capture pairs over {sameLimit:0.00}: {over.Count} of {same.Count}; affLuma median {Median(same.Select(x => x.j!.Value.Aff)):0.000}, max {same.Select(x => x.j!.Value.Aff).DefaultIfEmpty().Max():0.000}.");
        foreach (var (t, j) in over) Console.WriteLine($"   - {t.A} / {t.B} ({t.Kind}): {j!.Value.Aff:0.000}");

        // How each kind of known pair is judged.
        foreach (var g in truth.GroupBy(t => $"{t.Truth} | {t.Kind}").OrderBy(g => g.Key))
        {
            var js = g.Select(t => Judge(d, t.A, t.B)).Where(j => j is not null).ToList();
            Console.WriteLine($"   {g.Key}: {js.Count} -> {js.Count(j => j!.Value.Kind == MatchKind.SamePicture)} duplicate / {js.Count(j => j!.Value.Kind == MatchKind.Similar)} similar / {js.Count(j => j!.Value.Kind is null)} not matched");
        }

        // 3. The same file against the reference: the nclx HEIC no further off than the other HEIC and the JPEGs.
        if (name != refName)
        {
            foreach (var g in files.Where(f => d.ContainsKey(f) && reference.ContainsKey(f) && d[f].Error is null && reference[f].Error is null)
                         .GroupBy(f => reference[f].Colour is { } c ? $"HEIC {c}" : reference[f].Fmt).OrderBy(g => g.Key))
            {
                var aff = g.Select(f => Normalised(d[f].Luma, reference[f].Luma)).ToList();
                var grad = g.Select(f => Normalised(d[f].Gradient, reference[f].Gradient)).ToList();
                Console.WriteLine($"3. Same file against {refLabel}, {g.Key} ({aff.Count}): affLuma median {Median(aff):0.000}, max {aff.Max():0.000}; gradNorm median {Median(grad):0.000}, max {grad.Max():0.000}");
            }
        }

        // 4. Sharpness within 10% of Magick.NET's on every file.
        if (decoders.TryGetValue("magick", out var magick) && name != "magick")
        {
            var ratios = files.Where(f => d.ContainsKey(f) && magick.ContainsKey(f) && d[f].Error is null && magick[f].Error is null && magick[f].Lap > 0)
                .Select(f => (f, r: d[f].Lap / magick[f].Lap)).OrderBy(x => x.r).ToList();
            var outside = ratios.Where(x => x.r < 0.9 || x.r > 1.1).ToList();
            Console.WriteLine($"4. Sharpness against Magick.NET: {outside.Count} of {ratios.Count} outside 10%; ratio min {ratios[0].r:0.000}, median {ratios[ratios.Count / 2].r:0.000}, max {ratios[^1].r:0.000}.");
            foreach (var (f, r) in outside) Console.WriteLine($"   - {f}: {r:0.000}");
        }
    }

    // The bar: blurry below 170 (ADR 0002), each decoder's count, so a decoder that moves a picture across the line shows.
    Console.WriteLine("\n## Blurry below 170\n");
    foreach (var (name, d) in decoders.OrderBy(x => x.Key))
        Console.WriteLine($"- {name}: {string.Join(", ", files.Where(f => d.TryGetValue(f, out var r) && r.Error is null && r.Lap < 170).Select(Path.GetFileName))}");

    // How far apart each two decoders read the same file, and the files they read furthest apart.
    Console.WriteLine("\n## The same file through two decoders (affLuma: median / 90th percentile / max)\n");
    var names = decoders.Keys.Order().ToList();
    for (var i = 0; i < names.Count; i++)
        for (var j = i + 1; j < names.Count; j++)
        {
            var (a, b) = (decoders[names[i]], decoders[names[j]]);
            var d = files.Where(f => a.TryGetValue(f, out var x) && b.TryGetValue(f, out var y) && x.Error is null && y.Error is null)
                .Select(f => (f, v: Normalised(a[f].Luma, b[f].Luma))).OrderBy(x => x.v).ToList();
            if (d.Count == 0) continue;
            Console.WriteLine($"- {names[i]} / {names[j]}: {d[d.Count / 2].v:0.000} / {d[(int)(d.Count * 0.9)].v:0.000} / {d[^1].v:0.000} ({Path.GetFileName(d[^1].f)})");
        }
}

// PhotoMatcher's verdict on a pair through one decoder's measures: nominated by the hash, the same shape, then the measures.
static (MatchKind? Kind, double Aff, double Grad)? JudgePair(Dictionary<string, DateTime?> taken, Dictionary<string, Rec> d, string a, string b)
{
    if (!d.TryGetValue(a, out var pa) || !d.TryGetValue(b, out var pb) || pa.Error is not null || pb.Error is not null) return null;
    var aff = Normalised(pa.Luma, pb.Luma);
    var grad = Normalised(pa.Gradient, pb.Gradient);
    if (BitOperations.PopCount(pa.Hash ^ pb.Hash) > PhotoMatcher.CandidateBits) return (null, aff, grad);
    double ra = (double)pa.W / pa.H, rb = (double)pb.W / pb.H;
    if (Math.Abs(ra - rb) / Math.Max(ra, rb) > PhotoMatcher.AspectTolerance) return (null, aff, grad);
    if (grad > PhotoMatcher.SimilarDifference) return (null, aff, grad);
    return (IsSame(Path.GetFileName(a), Path.GetFileName(b), taken[a], taken[b], aff) ? MatchKind.SamePicture : MatchKind.Similar, aff, grad);
}

static string V(MatchKind? k) => k switch { MatchKind.SamePicture => "duplicate", MatchKind.Similar => "similar", _ => "not matched" };

// Whether a verdict that differs lies within 2% of a limit through either reading (ADR 0003, as amended by #79): the
// duplicate limit that applies to the pair, or the similar one.
static bool AtLimit(Dictionary<string, DateTime?> taken, string a, string b, (MatchKind? Kind, double Aff, double Grad) x, (MatchKind? Kind, double Aff, double Grad) y)
{
    var same = taken[a] is null && taken[b] is null ? PhotoMatcher.UnconfirmedSameDifference : PhotoMatcher.SameDifference;
    bool Near(double v, double limit) => Math.Abs(v - limit) <= 0.02 * limit;
    return Near(x.Aff, same) || Near(y.Aff, same) || Near(x.Grad, PhotoMatcher.SimilarDifference) || Near(y.Grad, PhotoMatcher.SimilarDifference);
}

// Issue #82: each copy in another profile or format, through each decoder, against its original (the HEIC, or the
// burst's JPEG), the iPhone's JPEG of the same capture, and the same file through Magick.NET; then every pair holding a
// copy held to Magick.NET's verdict, the bar of ADR 0003.
static void Other(string set, string measuresDir)
{
    var decoders = System.IO.Directory.GetFiles(measuresDir, "*.jsonl").ToDictionary(f => Path.GetFileNameWithoutExtension(f), Load);
    var magick = decoders["magick"];
    var files = Pictures(set);
    var taken = files.ToDictionary(f => f, f => Taken(Path.Combine(set, f)));
    var copies = files.Where(f => f.StartsWith("other/", StringComparison.Ordinal)).ToList();
    static string Id(string f) => Path.GetFileName(f).Split('.')[0];
    static string Kind(string f) { var n = Path.GetFileName(f); return n[(n.IndexOf('.') + 1)..]; }
    string Original(string f) => new[] { ".HEIC", ".JPG", ".PNG" }.Select(e => $"originals/{Id(f)}{e}").FirstOrDefault(files.Contains) ?? $"originals/{Id(f)}.JPG";
    string? Jpeg(string f) => files.Contains($"iphone-jpeg/{Id(f)}.JPEG") ? $"iphone-jpeg/{Id(f)}.JPEG" : null;
    var sameLimit = double.Parse(Environment.GetEnvironmentVariable("STANDIN_SAME") ?? "0.40", CultureInfo.InvariantCulture);
    Console.WriteLine($"# Issue #82: other profiles and formats\n\n{copies.Count} copies; decoders: {string.Join(", ", decoders.Keys.Order())}. " +
                      $"Same-capture pairs held to {sameLimit:0.00}; verdicts to Magick.NET's.\n");

    foreach (var (name, d) in decoders.OrderBy(x => x.Key))
    {
        Console.WriteLine($"\n## {name}\n");
        Console.WriteLine("| Copy | Decoded | Note | Same file vs Magick.NET (affLuma) | Sharpness / Magick.NET | vs original: affLuma, verdict (Magick.NET's) | vs iPhone JPEG: affLuma, verdict (Magick.NET's) |");
        Console.WriteLine("|---|---|---|---|---|---|---|");
        foreach (var f in copies)
        {
            if (!d.TryGetValue(f, out var r)) { Console.WriteLine($"| {f[6..]} | not measured | | | | | |"); continue; }
            if (r.Error is not null) { Console.WriteLine($"| {f[6..]} | **no**: {r.Error.Replace("|", "/")} | | | | | |"); continue; }
            var m = magick.TryGetValue(f, out var mr) && mr.Error is null ? mr : null;
            string Pair(string? other)
            {
                if (other is null) return "";
                var v = JudgePair(taken, d, f, other); var w = JudgePair(taken, magick, f, other);
                if (v is null) return $"({other} not decoded)";
                var flag = w is not null && w.Value.Kind != v.Value.Kind ? " **differs**" : "";
                return $"{v.Value.Aff:0.000}, {V(v.Value.Kind)}{(w is null ? "" : $" ({V(w.Value.Kind)}, {w.Value.Aff:0.000})")}{flag}";
            }
            Console.WriteLine($"| {f[6..]} | {r.W}x{r.H} | {r.Note?.Replace("|", "/")} | {(m is null ? "" : $"{Normalised(r.Luma, m.Luma):0.000}")} | " +
                              $"{(m is null || m.Lap <= 0 ? "" : $"{r.Lap / m.Lap:0.000}")} | {Pair(Original(f))} | {Pair(Jpeg(f))} |");
        }

        // By kind of copy: the same file against Magick.NET, sharpness, and the same-capture pairs a copy is in.
        Console.WriteLine("\n| Kind | Decoded | Same file vs Magick.NET, median / max | Sharpness ratio, min–max | Same-capture pairs over the limit | affLuma to the original, max |");
        Console.WriteLine("|---|---|---|---|---|---|");
        foreach (var g in copies.GroupBy(Kind).OrderBy(g => g.Key))
        {
            var ok = g.Where(f => d.TryGetValue(f, out var r) && r.Error is null).ToList();
            var vsM = ok.Where(f => magick.TryGetValue(f, out var m) && m.Error is null).Select(f => Normalised(d[f].Luma, magick[f].Luma)).Order().ToList();
            var lap = ok.Where(f => magick.TryGetValue(f, out var m) && m.Error is null && m.Lap > 0).Select(f => d[f].Lap / magick[f].Lap).Order().ToList();
            var pairs = ok.SelectMany(f => new[] { Original(f), Jpeg(f) }.OfType<string>().Select(o => JudgePair(taken, d, f, o))).OfType<(MatchKind? Kind, double Aff, double Grad)>().ToList();
            var toOriginal = ok.Select(f => JudgePair(taken, d, f, Original(f))).OfType<(MatchKind? Kind, double Aff, double Grad)>().Select(x => x.Aff).ToList();
            Console.WriteLine($"| {g.Key} | {ok.Count} of {g.Count()} | {(vsM.Count == 0 ? "" : $"{vsM[vsM.Count / 2]:0.000} / {vsM[^1]:0.000}")} | " +
                              $"{(lap.Count == 0 ? "" : $"{lap[0]:0.000}–{lap[^1]:0.000}")} | {pairs.Count(p => p.Aff > sameLimit)} of {pairs.Count} | {(toOriginal.Count == 0 ? "" : $"{toOriginal.Max():0.000}")} |");
        }

        // Every pair that holds a copy, against Magick.NET's verdict.
        if (name == "magick") continue;

        // Same-capture pairs holding a copy that this decoder puts over the limit where Magick.NET does not, and the
        // reverse: Magick.NET itself puts some copies over it (a table-based profile, Adobe RGB marked by EXIF, a GIF).
        var sameCopies = Truth(files).Where(t => t.Truth == "same" && (t.A.StartsWith("other/", StringComparison.Ordinal) || t.B.StartsWith("other/", StringComparison.Ordinal)))
            .Select(t => (t, v: JudgePair(taken, d, t.A, t.B), w: JudgePair(taken, magick, t.A, t.B))).Where(x => x.v is not null && x.w is not null).ToList();
        var worse = sameCopies.Where(x => x.v!.Value.Aff > sameLimit && x.w!.Value.Aff <= sameLimit).ToList();
        var better = sameCopies.Where(x => x.v!.Value.Aff <= sameLimit && x.w!.Value.Aff > sameLimit).ToList();
        Console.WriteLine($"\nSame-capture pairs holding a copy: {sameCopies.Count}; over {sameLimit:0.00} here but not through Magick.NET {worse.Count}, the reverse {better.Count}; " +
                          $"over through both {sameCopies.Count(x => x.v!.Value.Aff > sameLimit && x.w!.Value.Aff > sameLimit)}.");
        foreach (var (t, v, w) in worse) Console.WriteLine($"- over here: {t.A} / {t.B}: {v!.Value.Aff:0.000} (Magick.NET {w!.Value.Aff:0.000})");
        foreach (var (t, v, w) in better) Console.WriteLine($"- within here: {t.A} / {t.B}: {v!.Value.Aff:0.000} (Magick.NET {w!.Value.Aff:0.000})");
        var lapOut = copies.Where(f => d.TryGetValue(f, out var r) && r.Error is null && magick.TryGetValue(f, out var m) && m.Error is null && m.Lap > 0)
            .Select(f => (f, r: d[f].Lap / magick[f].Lap)).Where(x => x.r < 0.9 || x.r > 1.1).ToList();
        Console.WriteLine($"Copies whose sharpness is not within 10% of Magick.NET's: {lapOut.Count}{string.Concat(lapOut.Select(x => $"; {x.f} {x.r:0.000}"))}.");
        int compared = 0; var differ = new List<string>(); var atLimit = 0;
        foreach (var c in copies)
            foreach (var o in files)
            {
                if (o == c || (o.StartsWith("other/", StringComparison.Ordinal) && string.CompareOrdinal(o, c) < 0)) continue;
                var v = JudgePair(taken, d, c, o); var w = JudgePair(taken, magick, c, o);
                if (v is null || w is null) continue;
                compared++;
                if (v.Value.Kind == w.Value.Kind) continue;
                var near = AtLimit(taken, c, o, v.Value, w.Value);
                if (near) atLimit++;
                differ.Add($"{c} / {o}: Magick.NET {V(w.Value.Kind)} ({w.Value.Aff:0.000}, {w.Value.Grad:0.000}), {name} {V(v.Value.Kind)} ({v.Value.Aff:0.000}, {v.Value.Grad:0.000}){(near ? ", within 2% of a limit" : "")}");
            }
        Console.WriteLine($"\nPairs holding a copy, verdict unlike Magick.NET's: {differ.Count} of {compared} ({atLimit} within 2% of a limit).");
        foreach (var line in differ) Console.WriteLine($"- {line}");
    }
}

static double Median(IEnumerable<double> xs) { var l = xs.Order().ToList(); return l.Count == 0 ? double.NaN : l[l.Count / 2]; }

static Dictionary<string, Rec> Load(string path) =>
    File.ReadLines(path).Where(l => l.Length > 0).Select(l => JsonDocument.Parse(l).RootElement).Select(e => new Rec(e)).ToDictionary(r => r.File);

// The capture time with its fraction, as Trovolve reads it.
static DateTime? Taken(string path)
{
    try
    {
        var sub = MetadataExtractor.ImageMetadataReader.ReadMetadata(path).OfType<ExifSubIfdDirectory>().FirstOrDefault();
        if (sub is null || !sub.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out var t)) return null;
        var fraction = sub.GetDescription(ExifDirectoryBase.TagSubsecondTimeOriginal)?.Trim();
        if (fraction is { Length: > 0 } && fraction.All(char.IsAsciiDigit))
            t = t.AddTicks(long.Parse(fraction.Length > 7 ? fraction[..7] : fraction.PadRight(7, '0'), CultureInfo.InvariantCulture));
        return t;
    }
    catch (MetadataExtractor.ImageProcessingException) { return null; }
}

// PhotoMatcher's rule for the same picture, by the duplicate measure: an edited render is never the same as one not edited;
// with both capture times they must agree; with one, the same limit; with neither, the tighter one.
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

// Each picture's values with its own mean and contrast taken out, the difference given back in grey levels at the pair's
// mean contrast (affLuma on luma, gradNorm on its gradients).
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

// The pairs the set was shot to hold (research/decoder-stand-in-set/README.md).
static List<(string A, string B, string Truth, string Kind)> Truth(List<string> files)
{
    var have = files.ToHashSet();
    var list = new List<(string, string, string, string)>();
    string H(int n) => $"originals/IMG_{n}.HEIC";
    // One capture, saved more than once: the HEIC (its edit for an edited one), the iPhone's JPEG of it, and the made copies.
    var groups = new Dictionary<string, List<string>>();
    foreach (var f in files.Where(f => f.StartsWith("iphone-jpeg/")))
    {
        var n = Regex.Match(f, @"IMG_(\d+)").Groups[1].Value;
        var source = have.Contains($"originals/IMG_E{n}.HEIC") ? $"originals/IMG_E{n}.HEIC" : $"originals/IMG_{n}.HEIC";
        (groups.TryGetValue(source, out var g) ? g : groups[source] = [source]).Add(f);
    }
    foreach (var f in files.Where(f => f.StartsWith("made/")))
    {
        var source = $"originals/{Path.GetFileName(f).Split('.')[0]}.HEIC";
        (groups.TryGetValue(source, out var g) ? g : groups[source] = [source]).Add(f);
    }
    // Issue #82: each copy in another profile or format with its original (the HEIC, or the burst's JPEG 3080).
    foreach (var f in files.Where(f => f.StartsWith("other/")))
    {
        var id = Path.GetFileName(f).Split('.')[0];
        var source = have.Contains($"originals/{id}.HEIC") ? $"originals/{id}.HEIC" : $"originals/{id}.JPG";
        (groups.TryGetValue(source, out var g) ? g : groups[source] = [source]).Add(f);
    }
    foreach (var g in groups.Values)
        for (var i = 0; i < g.Count; i++) for (var j = i + 1; j < g.Count; j++)
            list.Add((g[i], g[j], "same", g[i].StartsWith("other/") || g[j].StartsWith("other/") ? "other profile or format" : g[j].StartsWith("made/") ? "made copy" : g[i].Contains("IMG_E") ? "edited HEIC and its JPEG" : "HEIC and its JPEG"));
    foreach (var n in new[] { 3045, 3046, 3047, 3050, 3051, 3053, 3054, 3055, 3057 }) list.Add((H(n), $"originals/IMG_E{n}.HEIC", "similar", "edited version"));
    foreach (var n in new[] { 3060, 3062, 3064, 3066, 3068, 3070, 3072, 3074 }) list.Add((H(n), H(n + 1), "similar", "a moment apart"));
    for (var n = 3077; n < 3090; n++) list.Add(($"originals/IMG_{n}.JPG", $"originals/IMG_{n + 1}.JPG", "similar", "burst neighbours"));
    foreach (var f in files.Where(f => f.StartsWith("other/") && Path.GetFileName(f).StartsWith("IMG_3080.")))
        foreach (var n in new[] { 3079, 3081 }) list.Add((f, $"originals/IMG_{n}.JPG", "similar", "a copy and its burst neighbour"));
    foreach (var (a, b) in new[] { (3137, 3138), (3139, 3140), (3141, 3142), (3143, 3144), (3145, 3146), (3145, 3147), (3127, 3130), (3126, 3132), (3125, 3134), (3124, 3111) })
        list.Add((H(a), H(b), "similar", "blurred and sharp"));
    return [.. list.Where(t => have.Contains(t.Item1) && have.Contains(t.Item2))];
}

sealed class Rec
{
    public string File, Fmt; public string? Colour, Error, Note; public int W, H; public ulong Hash; public double Lap;
    public double[] Luma = [], Gradient = [];

    public Rec(JsonElement e)
    {
        File = e.GetProperty("file").GetString()!;
        Fmt = e.GetProperty("fmt").GetString()!;
        Colour = e.TryGetProperty("colour", out var c) ? c.GetString() : null;
        Note = e.TryGetProperty("profile", out var note) ? note.GetString() : null;
        if (e.TryGetProperty("error", out var err)) { Error = err.GetString(); return; }
        W = e.GetProperty("w").GetInt32(); H = e.GetProperty("h").GetInt32();
        Hash = ulong.Parse(e.GetProperty("hash").GetString()!, NumberStyles.HexNumber);
        Lap = e.GetProperty("lap").GetDouble();
        var sig = Convert.FromHexString(e.GetProperty("sig").GetString()!);
        Luma = [.. Enumerable.Range(0, sig.Length / 3).Select(i => 0.299 * sig[i * 3] + 0.587 * sig[i * 3 + 1] + 0.114 * sig[i * 3 + 2])];
        const int n = ImageFingerprint.SignatureEdge;
        var g = new List<double>(2 * n * (n - 1));
        for (var y = 0; y < n; y++) for (var x = 0; x < n - 1; x++) g.Add(Luma[y * n + x + 1] - Luma[y * n + x]);
        for (var y = 0; y < n - 1; y++) for (var x = 0; x < n; x++) g.Add(Luma[(y + 1) * n + x] - Luma[y * n + x]);
        Gradient = [.. g];
    }
}
