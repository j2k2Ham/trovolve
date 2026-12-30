using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Trovolve.Desktop.Imaging;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;
using Trovolve.Infrastructure.Metadata;

namespace Trovolve.Tests.LastingCheck;

/// <summary>
/// The program's own reading and matching on the private ground truth (issue 188), run by hand where
/// <see cref="FileVariable"/> names it, and what the scores make of a small truth of the tests' own. The photos are only read,
/// and only counts and measures are said.
/// </summary>
[NotInParallel(nameof(LastingCheckTests))]
public class GroundTruthTests
{
    /// <summary>The environment variable naming the file the ground truth is kept in, outside the repository.</summary>
    public const string FileVariable = "TROVOLVE_GROUND_TRUTH";

    // An iPhone's HEIC whose colours are further than this from its JPEG's, in levels of 255, is turned or drawn wrongly: right
    // ones were at most 0.2 apart on the stand-in photos. It says that something is broken, and is no limit of the matching.
    private const double LooksOtherwise = 5;

    // How many photos of a format are read one after the other, for the time one takes.
    private const int Timed = 20;

    private static readonly int AtOnce = Math.Min(4, Environment.ProcessorCount);

    /// <summary>One picture read as a scan reads it.</summary>
    private sealed record PictureRead(Photo Photo, byte[] Preview);

    [Test]
    public async Task This_Systems_Decoder_Finds_The_Duplicates_Of_The_Ground_Truth(CancellationToken ct)
    {
        var file = Environment.GetEnvironmentVariable(FileVariable);
        Skip.When(string.IsNullOrEmpty(file), $"The ground truth is private: it is scored by hand, where {FileVariable} names it.");
        Skip.When(OperatingSystem.IsLinux(), "Linux has no decoder of its own to score.");
        var truth = GroundTruth.Read(await File.ReadAllTextAsync(file!, ct));
        var decoder = LastingCheckTests.ThisSystems();
        var analyzer = new PictureAnalyzer(decoder);

        var read = new ConcurrentDictionary<string, PictureRead>();
        var waiting = new ConcurrentDictionary<string, Photo>();
        int gone = 0, changed = 0, unreadable = 0;
        await Parallel.ForEachAsync(truth.Files, new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = ct }, async (known, stop) =>
        {
            byte[] bytes;
            // Counted and no more, as the error itself names the photo.
            try { bytes = await File.ReadAllBytesAsync(known.Value, stop); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Interlocked.Increment(ref gone); return; }
            // Another picture than the one judged, should it have been edited since.
            if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(known.Key, StringComparison.OrdinalIgnoreCase)) { Interlocked.Increment(ref changed); return; }
            try { read[known.Key] = await RecordAsync(known.Value, bytes, analyzer, stop); }
            catch (UnreadableImageException) { Interlocked.Increment(ref unreadable); }
            if (await WaitingAsync(known.Value, bytes, stop) is { } waits) waiting[known.Key] = waits;
        });

        var photos = read.ToDictionary(r => r.Key, r => r.Value.Photo);
        var score = GroundTruthScore.Of(truth, photos);
        var pairing = PairingScore.Of(truth, photos, waiting);
        Say($"{decoder.Names[0]}: {read.Count} of {truth.Files.Count} files read; {gone} are not there or cannot be opened, {changed} have changed since, {unreadable} could not be read.");
        foreach (var by in photos.Values.GroupBy(p => (p.Format, p.ReadBy)).OrderBy(g => g.Key.Format, StringComparer.Ordinal)) Say($"  {by.Key.Format} read by \"{by.Key.ReadBy}\": {by.Count()}");
        Console.WriteLine(score.Report);
        Say($"With no HEVC decoder, {waiting.Count} HEIC wait: {pairing.Paired} of {pairing.FromIPhones} paired by their details with the JPEG their iPhone made, {pairing.Others} more pairs that are one capture, {pairing.Wrong} wrong.");
        var wrongly = await CountDrawnWronglyAsync(truth, read, ct);
        await SayHowLongAsync(truth, photos, analyzer, ct);

        // Or a disk not connected, or a missing extension, would leave less to find and pass.
        await Assert.That(score.Duplicates).IsGreaterThan(0);
        await Assert.That(score.NotCompared).IsEqualTo(0).Because("every pair has to be compared for the counts to mean what they did before");
        await Assert.That(waiting.Count).IsEqualTo(photos.Values.Count(p => p.Format == "HEIC")).Because("every HEIC waits where there is no HEVC decoder");
        await Assert.That(wrongly).IsEqualTo(0);
        await Assert.That(score.Duplicates - score.Found).IsLessThanOrEqualTo(GroundTruthScore.MayBeMissed);
        await Assert.That(score.CalledDuplicates).IsLessThanOrEqualTo(GroundTruthScore.MayBeCalledDuplicates);
        await Assert.That(pairing.Wrong).IsEqualTo(0);
    }

    // Each iPhone's HEIC beside its own JPEG: how many are not the same way up or in the same colours, or whose previews are not.
    // One upside down has the same shape, and is told by its colours, which are then not where the JPEG's are.
    private static async Task<int> CountDrawnWronglyAsync(GroundTruth truth, IReadOnlyDictionary<string, PictureRead> read, CancellationToken ct)
    {
        int onItsSide = 0, wrongly = 0;
        var whole = new List<double>();
        var previews = new List<double>();
        foreach (var pair in truth.Pairs.Where(p => p.IsOneCapture && p.Kind == GroundTruth.IPhoneTwins))
        {
            if (!read.TryGetValue(pair.A, out var a) || !read.TryGetValue(pair.B, out var b)) continue;
            var isOnItsSide = (a.Photo.Width > a.Photo.Height) != (b.Photo.Width > b.Photo.Height);
            if (isOnItsSide) onItsSide++;
            // None for one drawn by a fallback whose colours are never compared: it is counted, and its preview still is.
            if (a.Photo.Signature is { } x && b.Photo.Signature is { } y) whole.Add(Apart(x, y));
            previews.Add(Apart(await GridAsync(a.Preview, ct), await GridAsync(b.Preview, ct)));
            if (isOnItsSide || previews[^1] > LooksOtherwise) wrongly++;
        }
        Say($"iPhone HEIC beside their JPEG: {previews.Count}; {onItsSide} on their side; {wrongly} drawn wrongly; colours apart, of 255: {MedianAndMost(whole)}; their previews: {MedianAndMost(previews)}.");
        return wrongly;
    }

    private static async Task<byte[]> GridAsync(byte[] preview, CancellationToken ct)
    {
        var picture = await new MagickPictureDecoder().DecodeAsync(preview, PictureFormat.Jpeg, ct);
        return Pixels.Resize(picture.Rgb, picture.Width, picture.Height, ImageFingerprint.SignatureEdge, ImageFingerprint.SignatureEdge);
    }

    private static double Apart(byte[] a, byte[] b) => a.Zip(b, (x, y) => (double)Math.Abs(x - y)).Average();

    private static async Task SayHowLongAsync(GroundTruth truth, Dictionary<string, Photo> photos, PictureAnalyzer analyzer, CancellationToken ct)
    {
        foreach (var format in new[] { "HEIC", "JPEG" })
        {
            var times = new List<double>();
            foreach (var (sha, _) in photos.Where(p => p.Value.Format == format).OrderBy(p => p.Key, StringComparer.Ordinal).Take(Timed))
            {
                var bytes = await File.ReadAllBytesAsync(truth.Files[sha], ct);
                var began = Stopwatch.GetTimestamp();
                await analyzer.AnalyzeAsync(new MemoryStream(bytes), ct);
                times.Add(Stopwatch.GetElapsedTime(began).TotalMilliseconds);
            }
            Say($"{format}, one at a time, decoded and measured, in ms: {MedianAndMost(times)} ({times.Count} photos).");
        }
    }

    private static string MedianAndMost(List<double> values)
    {
        if (values.Count == 0) return "none";
        values.Sort();
        return string.Create(CultureInfo.InvariantCulture, $"{values[values.Count / 2]:0.00} at the median, {values[^1]:0.00} at most");
    }

    private static void Say(FormattableString line) => Console.WriteLine(line.ToString(CultureInfo.InvariantCulture));

    private static async Task<PictureRead> RecordAsync(string path, byte[] bytes, PictureAnalyzer analyzer, CancellationToken ct)
    {
        var analysis = await analyzer.AnalyzeAsync(new MemoryStream(bytes), ct);
        var photo = new Photo
        {
            SourcePath = path, FileName = Path.GetFileName(path), Width = analysis.Width, Height = analysis.Height, Format = analysis.Format, IsHdr = analysis.IsHdr,
            PerceptualHash = analysis.PerceptualHash.ToString("X16", CultureInfo.InvariantCulture), Signature = analysis.Signature, Sharpness = analysis.Sharpness, ReadBy = analysis.ReadBy,
        };
        await new BasicExifMetadataExtractor().ExtractAsync(photo, new MemoryStream(bytes), ct);
        return new(photo, analysis.ThumbnailJpeg);
    }

    // The file as a scan records it on a PC with no HEVC decoder; null for one that does not wait there.
    private static async Task<Photo?> WaitingAsync(string path, byte[] bytes, CancellationToken ct)
    {
        if (PictureSignature.Of(bytes.AsSpan(0, Math.Min(bytes.Length, PictureSignature.Needed))) != PictureFormat.Heic) return null;
        var none = StandInHevc.Of(0, 0, 0);
        none.Missing = SystemPart.HevcVideoExtensions;
        try { await new WindowsPictureDecoder(none, new ReadsNothing(), TimeProvider.System).DecodeAsync(bytes, PictureFormat.Heic, ct); }
        catch (WaitingPictureException ex)
        {
            var photo = new Photo { SourcePath = path, FileName = Path.GetFileName(path), Format = "HEIC", Waiting = ex.Reason, IsHdr = ex.IsHdr };
            await new BasicExifMetadataExtractor().ExtractAsync(photo, new MemoryStream(bytes), ct);
            // As a scan has it: one that may be damaged is never paired.
            if (!ex.IsLookedThrough) photo.Details = null;
            return photo;
        }
        // Damaged: unreadable whether or not there is a decoder.
        catch (UnreadableImageException) { return null; }
        throw new InvalidOperationException("A HEIC was read with no HEVC decoder.");
    }

    /// <summary>Windows' own reader without the extension: it reads no HEIC.</summary>
    private sealed class ReadsNothing : IPictureDecoder
    {
        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["Nothing"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct) => throw new UnreadableImageException("There is no HEVC decoder.");
    }

    private const string Truth = """
        {
          "files": { "h": { "path": "1.HEIC" }, "j": { "path": "1.JPG" }, "k": { "path": "2.JPG" }, "gone": { "path": "3.JPG" } },
          "pairs": [
            { "a": "h", "b": "j", "truth": "same", "kind": "heic-jpeg" },
            { "a": "h", "b": "k", "truth": "similar", "kind": "burst" },
            { "a": "j", "b": "gone", "truth": "same", "kind": "made" },
            { "a": "j", "b": "k", "truth": "same", "kind": "kept", "doubtful": true }
          ],
          "singles": [ { "file": "j", "truth": "blurry" }, { "file": "k", "truth": "sharp" } ]
        }
        """;

    private static readonly DateTime Noon = new(2026, 7, 1, 12, 0, 0, 120);

    private static readonly CaptureDetails OfOne = new("ONE", null, null, "as taken", 1, 4032, 3024, "27.0");

    // A picture of slopes, which is no blank one, taken so many milliseconds after noon.
    private static Photo Picture(string name, int after, CaptureDetails? details = null, double sharpness = 1000)
    {
        var grid = new byte[ImageFingerprint.SignatureEdge * ImageFingerprint.SignatureEdge * 3];
        for (var i = 0; i < grid.Length; i++) grid[i] = (byte)(i / 3 % ImageFingerprint.SignatureEdge * 8);
        return new Photo
        {
            SourcePath = name, FileName = name, Width = 4032, Height = 3024, Format = name.EndsWith("HEIC", StringComparison.Ordinal) ? "HEIC" : "JPEG", PerceptualHash = new string('0', 16),
            Signature = grid, ReadBy = "one", TakenOn = Noon.AddMilliseconds(after), Sharpness = sharpness, Details = details,
        };
    }

    [Test]
    public async Task Pairs_Are_Counted_By_What_They_Are_Known_To_Be()
    {
        var truth = GroundTruth.Read(Truth);
        await Assert.That(truth.Pairs.Count).IsEqualTo(3).Because("the doubtful one is left out");

        var score = GroundTruthScore.Of(truth, new Dictionary<string, Photo> { ["h"] = Picture("1.HEIC", 0), ["j"] = Picture("1.JPG", 0, sharpness: 10), ["k"] = Picture("2.JPG", 500) });
        await Assert.That((score.Found, score.Duplicates, score.CalledDuplicates, score.SimilarPairs, score.NotCompared)).IsEqualTo((1, 1, 0, 1, 1));
        await Assert.That(score.Report).Contains("Blurry: 1 of 1 blurry photos called so, and 0 of 1 sharp ones.");

        // One capture taken for two, and two for one.
        score = GroundTruthScore.Of(truth, new Dictionary<string, Photo> { ["h"] = Picture("1.HEIC", 0), ["j"] = Picture("1.JPG", 500), ["k"] = Picture("2.JPG", 0) });
        await Assert.That((score.Found, score.CalledDuplicates)).IsEqualTo((0, 1));
    }

    [Test]
    public async Task A_File_Named_Within_A_Root_Is_Found_In_That_Root()
    {
        var truth = GroundTruth.Read("""
            {
              "roots": { "phone": "pictures", "disk": "backup" },
              "files": { "a": { "src": "phone", "path": "1.HEIC" }, "b": { "src": "disk", "path": "2.JPG" }, "c": { "path": "3.JPG" } },
              "pairs": [],
              "singles": []
            }
            """);
        await Assert.That(truth.Files.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Value))
            .IsEquivalentTo([Path.Combine("pictures", "1.HEIC"), Path.Combine("backup", "2.JPG"), "3.JPG"]);
    }

    [Test]
    public async Task A_Pair_Made_By_Details_Is_Wrong_Unless_The_Truth_Or_The_Pixels_Say_It_Is_One_Capture()
    {
        var waits = Picture("1.HEIC", 0, OfOne);
        waits.Waiting = WaitingReason.Hevc;
        var waiting = new Dictionary<string, Photo> { ["h"] = waits };
        var read = new Dictionary<string, Photo> { ["h"] = Picture("1.HEIC", 0, OfOne), ["j"] = Picture("1.JPG", 0, OfOne), ["k"] = Picture("2.JPG", 0) };
        await Assert.That(PairingScore.Of(GroundTruth.Read(Truth), read, waiting)).IsEqualTo(new PairingScore(1, 1, 0, 0));

        // Known to be a similar shot, whatever its details say.
        read["k"] = Picture("2.JPG", 0, OfOne);
        await Assert.That(PairingScore.Of(GroundTruth.Read(Truth), read, waiting)).IsEqualTo(new PairingScore(1, 1, 0, 1));

        // Two the truth says nothing of: one the pixels agree is a copy, and one they do not.
        read["k"] = Picture("2.JPG", 0);
        read["copy"] = Picture("4.JPG", 0, OfOne);
        read["other"] = Picture("5.JPG", 500, OfOne);
        await Assert.That(PairingScore.Of(GroundTruth.Read(Truth), read, waiting)).IsEqualTo(new PairingScore(1, 1, 1, 1));
    }
}
