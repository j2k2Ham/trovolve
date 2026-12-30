using System.Globalization;
using System.Text;
using System.Text.Json;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Matching;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.LastingCheck;

/// <summary>Two files of the ground truth, and what they are known to be to each other.</summary>
/// <param name="A">One file, by its SHA-256.</param>
/// <param name="B">The other.</param>
/// <param name="IsOneCapture">Whether they are one capture saved twice, a duplicate; otherwise similar shots.</param>
/// <param name="Kind">How the pair came about ("heic-jpeg"), which names no photo.</param>
internal sealed record KnownPair(string A, string B, bool IsOneCapture, string Kind);

/// <summary>
/// The private ground truth (issue 46): pairs of real photos known to be duplicates or similar shots, and photos known to be
/// blurry or sharp. It is never in the repository; what is said of it is counts and measures, never a name or a place.
/// </summary>
/// <param name="Files">Where each file is, by its SHA-256.</param>
/// <param name="Pairs">The pairs, less those marked doubtful.</param>
/// <param name="Blurry">Whether each photo judged alone is blurry, by its SHA-256.</param>
internal sealed record GroundTruth(IReadOnlyDictionary<string, string> Files, IReadOnlyList<KnownPair> Pairs, IReadOnlyDictionary<string, bool> Blurry)
{
    /// <summary>The kind of an iPhone's HEIC and the JPEG it made from it.</summary>
    public const string IPhoneTwins = "heic-jpeg";

    /// <summary>
    /// Reads the file the truth is kept in ("files", "pairs" and "singles", as issue 46 made it). Issue 46 names each file within
    /// one of its "roots", by the root's name ("src"), so that the folders it was read from are said once.
    /// </summary>
    public static GroundTruth Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var roots = root.TryGetProperty("roots", out var named) ? named.EnumerateObject().ToDictionary(r => r.Name, r => r.Value.GetString()!) : [];
        return new(
            root.GetProperty("files").EnumerateObject().ToDictionary(f => f.Name, f => PathOf(f.Value)),
            [.. root.GetProperty("pairs").EnumerateArray().Where(p => !p.TryGetProperty("doubtful", out _))
                .Select(p => new KnownPair(Text(p, "a"), Text(p, "b"), Text(p, "truth") == "same", p.TryGetProperty("kind", out var kind) ? kind.ToString() : "of no kind"))],
            root.GetProperty("singles").EnumerateArray().ToDictionary(s => Text(s, "file"), s => Text(s, "truth") == "blurry"));

        static string Text(JsonElement of, string name) => of.GetProperty(name).GetString()!;

        string PathOf(JsonElement file) => file.TryGetProperty("src", out var src) ? Path.Combine(roots[src.GetString()!], Text(file, "path")) : Text(file, "path");
    }
}

/// <summary>How the program's own matcher does on the ground truth, in counts only.</summary>
internal sealed class GroundTruthScore
{
    /// <summary>How many duplicates may be missed: 360 of the 361 are found through Magick.NET (issue 171).</summary>
    public const int MayBeMissed = 1;

    /// <summary>How many similar shots may be called duplicates: two files saved again with every pixel unchanged (ADR 0002).</summary>
    public const int MayBeCalledDuplicates = 2;

    private const int RandomPairs = 20_000;

    private GroundTruthScore() { }

    /// <summary>How many duplicates there are among the pairs both files of which were read.</summary>
    public int Duplicates { get; private set; }

    /// <summary>How many of them were found.</summary>
    public int Found { get; private set; }

    /// <summary>How many pairs of similar shots there are.</summary>
    public int SimilarPairs { get; private set; }

    /// <summary>How many of them were called duplicates.</summary>
    public int CalledDuplicates { get; private set; }

    /// <summary>How many pairs were not compared, as a file of theirs is missing or could not be read.</summary>
    public int NotCompared { get; private set; }

    /// <summary>What to say of it all.</summary>
    public string Report { get; private set; } = "";

    /// <summary>Scores the pictures as they were read.</summary>
    /// <param name="truth">What they are known to be.</param>
    /// <param name="photos">Each as a scan records it, by its SHA-256.</param>
    public static GroundTruthScore Of(GroundTruth truth, IReadOnlyDictionary<string, Photo> photos)
    {
        var score = new GroundTruthScore();
        var kinds = new SortedDictionary<string, int[]>(StringComparer.Ordinal);
        foreach (var pair in truth.Pairs)
        {
            if (!photos.TryGetValue(pair.A, out var a) || !photos.TryGetValue(pair.B, out var b))
            {
                score.NotCompared++;
                continue;
            }
            var verdict = PhotoMatcher.Compare(a, b)?.Kind;
            var name = $"{(pair.IsOneCapture ? "duplicates" : "similar shots")}, {pair.Kind}";
            if (!kinds.TryGetValue(name, out var counts)) kinds[name] = counts = new int[3];
            counts[verdict switch { MatchKind.SamePicture => 0, MatchKind.Similar => 1, _ => 2 }]++;
            if (pair.IsOneCapture) (score.Duplicates, score.Found) = (score.Duplicates + 1, score.Found + (verdict == MatchKind.SamePicture ? 1 : 0));
            else (score.SimilarPairs, score.CalledDuplicates) = (score.SimilarPairs + 1, score.CalledDuplicates + (verdict == MatchKind.SamePicture ? 1 : 0));
        }

        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Duplicates found: {score.Found} of {score.Duplicates}. Similar shots called duplicates: {score.CalledDuplicates} of {score.SimilarPairs}. Pairs not compared: {score.NotCompared}.");
        foreach (var (kind, n) in kinds) text.AppendLine(CultureInfo.InvariantCulture, $"  {kind}: {n.Sum()}, of them {n[0]} called duplicates, {n[1]} similar, {n[2]} unrelated");
        var judged = truth.Blurry.Where(b => photos.ContainsKey(b.Key)).Select(b => (IsBlurry: b.Value, Called: photos[b.Key].Sharpness < MediaKinds.BlurryBelow)).ToList();
        text.AppendLine(CultureInfo.InvariantCulture, $"Blurry: {judged.Count(j => j.IsBlurry && j.Called)} of {judged.Count(j => j.IsBlurry)} blurry photos called so, and {judged.Count(j => !j.IsBlurry && j.Called)} of {judged.Count(j => !j.IsBlurry)} sharp ones.");
        text.Append(AtRandom(truth, photos));
        score.Report = text.ToString();
        return score;
    }

    // Pairs drawn by the same seed each time, of photos not known to belong together and not taken within ten minutes.
    private static string AtRandom(GroundTruth truth, IReadOnlyDictionary<string, Photo> photos)
    {
        var known = truth.Pairs.SelectMany(p => new[] { (p.A, p.B), (p.B, p.A) }).ToHashSet();
        var all = photos.Keys.Order(StringComparer.Ordinal).ToList();
        var random = new Random(41);
        int tried = 0, duplicates = 0, similar = 0;
        // A small set may have no such pair at all, so the tries have an end.
        for (var tries = 0; tried < RandomPairs && tries < RandomPairs * 10 && all.Count > 1; tries++)
        {
            string a = all[random.Next(all.Count)], b = all[random.Next(all.Count)];
            if (a == b || known.Contains((a, b))) continue;
            if (photos[a].TakenOn is { } x && photos[b].TakenOn is { } y && (x - y).Duration() < TimeSpan.FromMinutes(10)) continue;
            tried++;
            var verdict = PhotoMatcher.Compare(photos[a], photos[b])?.Kind;
            if (verdict == MatchKind.SamePicture) duplicates++;
            else if (verdict is not null) similar++;
        }
        return string.Create(CultureInfo.InvariantCulture, $"Random pairs: {tried:N0}, of them {duplicates} called duplicates and {similar} similar.");
    }
}

/// <summary>How pairing a HEIC that waits with its JPEG by their details does on the ground truth, in counts only (issue 180).</summary>
/// <param name="FromIPhones">How many HEIC there are beside the JPEG an iPhone made of them, both files read.</param>
/// <param name="Paired">How many of them were paired.</param>
/// <param name="Others">How many more pairs were made that are one capture, by the truth or, where it says nothing, by the pixels.</param>
/// <param name="Wrong">How many pairs were made that are not one capture, by the truth or, where it says nothing, by the pixels.</param>
internal sealed record PairingScore(int FromIPhones, int Paired, int Others, int Wrong)
{
    /// <summary>Pairs every HEIC with every JPEG as Clean up would, were there no HEVC decoder.</summary>
    /// <param name="truth">What the files are known to be to each other.</param>
    /// <param name="read">Each file as a scan records it, decoded.</param>
    /// <param name="waiting">Each HEIC as a scan records it when it waits.</param>
    public static PairingScore Of(GroundTruth truth, IReadOnlyDictionary<string, Photo> read, IReadOnlyDictionary<string, Photo> waiting)
    {
        var known = new Dictionary<(string, string), KnownPair>();
        foreach (var pair in truth.Pairs) known[(pair.A, pair.B)] = known[(pair.B, pair.A)] = pair;
        var jpegs = read.Where(p => p.Value.Format == "JPEG").ToList();
        int fromIPhones = 0, paired = 0, others = 0, wrong = 0;
        foreach (var (heic, waits) in waiting)
            foreach (var (jpeg, photo) in jpegs)
            {
                var pair = known.GetValueOrDefault((heic, jpeg));
                var isFromAnIPhone = pair is { IsOneCapture: true, Kind: GroundTruth.IPhoneTwins };
                if (isFromAnIPhone) fromIPhones++;
                if (!PhotoMatcher.IsMadeFrom(waits, photo)) continue;
                if (isFromAnIPhone) paired++;
                else if (pair?.IsOneCapture ?? (read.TryGetValue(heic, out var decoded) && PhotoMatcher.Compare(decoded, photo)?.Kind == MatchKind.SamePicture)) others++;
                else wrong++;
            }
        return new(fromIPhones, paired, others, wrong);
    }
}
