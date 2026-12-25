using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.LastingCheck;

/// <summary>What the scan would keep of a picture as one decoder reads it: all that matching and blurry shots go by.</summary>
/// <param name="Width">Its width in pixels, the right way up.</param>
/// <param name="Height">Its height in pixels, the right way up.</param>
/// <param name="Hash">Its perceptual hash.</param>
/// <param name="Signature">Its grid of colours.</param>
/// <param name="Sharpness">How sharp it is.</param>
internal sealed record Reading(int Width, int Height, ulong Hash, byte[] Signature, double Sharpness)
{
    /// <summary>The name of the way it was read; none for the yardstick's, which were all read alike.</summary>
    [JsonIgnore]
    public string? ReadBy { get; init; }

    /// <summary>What the program's analyzer measured.</summary>
    public static Reading Of(ImageAnalysis analysis)
        => new(analysis.Width, analysis.Height, analysis.PerceptualHash, analysis.Signature!, analysis.Sharpness!.Value) { ReadBy = analysis.ReadBy };
}

/// <summary>
/// One decoder's readings of the stand-in set held to Magick.NET's, by the bars of docs/adr/0003: Magick.NET's verdict on
/// every pair but those the ADR lets differ, every picture as large as Magick.NET reads it, each capture saved twice within <see cref="SameCaptureLimit"/> unless
/// Magick.NET itself reads the copy further off, and sharpness within <see cref="SharpnessShare"/>. The verdicts are the
/// program's own (<see cref="PhotoMatcher"/>).
/// </summary>
internal sealed class DecoderScore
{
    /// <summary>How far apart, in grey levels, a decoder may read two files of one capture.</summary>
    public const double SameCaptureLimit = 0.40;

    /// <summary>The share of Magick.NET's sharpness a decoder's may differ by.</summary>
    public const double SharpnessShare = 0.10;

    // The share of a limit within which Magick.NET's own measure makes the verdict anyone's, and the pairs that may use it.
    private const double Margin = 0.02;
    private const int OnePairIn = 1_000;

    private readonly List<string> _broken = [], _allowed = [], _beyondThroughBoth = [];
    private readonly HashSet<PictureFormat> _skipped = [];

    private DecoderScore() { }

    /// <summary>Every bar the decoder does not meet, a line each; empty when it meets them all.</summary>
    public IReadOnlyList<string> Broken => _broken;

    /// <summary>The pairs whose verdict is not Magick.NET's and need not be, a line each, saying why.</summary>
    public IReadOnlyList<string> Allowed => _allowed;

    /// <summary>The formats not read at all for want of an extension this Windows does not have.</summary>
    public IReadOnlySet<PictureFormat> Skipped => _skipped;

    /// <summary>Everything found, to be read by a person: Markdown.</summary>
    public string Report { get; private set; } = "";

    /// <summary>Holds a decoder to Magick.NET.</summary>
    /// <param name="decoder">What to call it.</param>
    /// <param name="pictures">The set, with Magick.NET's readings.</param>
    /// <param name="readings">The decoder's readings, by file.</param>
    /// <param name="unread">Why each other file could not be read.</param>
    /// <param name="jpegInHardware">Whether it reads a JPEG in hardware, and so a little apart from formats read in software, as ImageIO does on Apple silicon.</param>
    /// <param name="heicInSoftware">Whether it reads a HEIC in software all the same, as ImageIO does on a virtual Mac. Never a real one, which reads both in hardware.</param>
    /// <param name="systemConvertsTables">Whether the system converts a colour profile built on tables its own way, as ImageIO does. Never Windows, where Trovolve converts them itself because WIC makes duplicates of such copies (issue 88).</param>
    /// <param name="readsHdr">Whether it reads HDR photos. Where Trovolve reads HEIF itself it does not yet, and has to say so of each: one read as an ordinary photo has other colours.</param>
    /// <param name="onlyRead">Files it need only read, as it takes another of the pictures in them than Magick.NET does.</param>
    public static DecoderScore Of(string decoder, IReadOnlyList<StandInPicture> pictures, IReadOnlyDictionary<string, Reading> readings,
        IReadOnlyDictionary<string, string> unread, bool jpegInHardware = false, bool heicInSoftware = false, bool systemConvertsTables = false,
        bool readsHdr = true, IReadOnlySet<string>? onlyRead = null)
    {
        var score = new DecoderScore();
        var skipped = score.HoldReadable(pictures, readings, unread, readsHdr);
        var read = pictures.Where(p => readings.ContainsKey(p.File)).ToList();
        // Magick.NET shows an HDR photo's numbers as an ordinary one's, so it is no yardstick for those.
        var held = read.Where(p => !StandInSet.IsHdr(p.File) && onlyRead?.Contains(p.File) != true).ToList();
        var compared = score.HoldPairs(decoder, held, readings, jpegInHardware, heicInSoftware, systemConvertsTables);
        score.HoldSizes(held, readings);
        score.HoldSharpness(held, readings);
        score.Report = score.Written(decoder, read, readings, skipped, compared);
        return score;
    }

    private List<string> HoldReadable(IReadOnlyList<StandInPicture> pictures, IReadOnlyDictionary<string, Reading> readings, IReadOnlyDictionary<string, string> unread, bool readsHdr)
    {
        var lines = new List<string>();
        var meant = readsHdr ? [] : pictures.Where(p => StandInSet.IsHdr(p.File) && unread.GetValueOrDefault(p.File) == HeifReader.HdrIsNotRead).ToHashSet();
        if (meant.Count > 0) lines.Add($"{meant.Count} HDR pictures not read, as is meant for now");
        if (!readsHdr) _broken.AddRange(pictures.Where(p => StandInSet.IsHdr(p.File) && readings.ContainsKey(p.File)).Select(p => $"{p.File} is HDR, and was read as an ordinary picture"));
        foreach (var why in pictures.Where(p => unread.ContainsKey(p.File) && !meant.Contains(p)).GroupBy(p => (p.Format, Message: unread[p.File])))
        {
            // Windows' decoder says which extension to install; nothing else a decoder says begins so.
            if (why.Key.Message.StartsWith("Install ", StringComparison.Ordinal))
            {
                _skipped.Add(why.Key.Format);
                lines.Add($"{why.Count()} {Name(why.Key.Format)} {(why.Count() == 1 ? "picture" : "pictures")} skipped: {why.Key.Message}");
            }
            else _broken.AddRange(why.Select(p => $"{p.File} could not be read: {why.Key.Message}"));
        }
        return lines;
    }

    private int HoldPairs(string decoder, List<StandInPicture> read, IReadOnlyDictionary<string, Reading> readings,
        bool jpegInHardware, bool heicInSoftware, bool systemConvertsTables)
    {
        var files = read.Select(p => p.File).ToHashSet();
        var captures = read.Select(p => StandInSet.CaptureOf(p.File, files)).ToList();
        var magick = read.Select(p => Record(p, p.Magick)).ToList();
        var system = read.Select(p => Record(p, readings[p.File])).ToList();
        int compared = 0, atALimit = 0;
        for (var i = 0; i < read.Count; i++)
            for (var j = i + 1; j < read.Count; j++)
            {
                // The program compares only pictures read in one way.
                if (!system[i].ReadAlike(system[j])) continue;
                compared++;
                var pair = $"{read[i].File} and {read[j].File}";
                var oneCapture = captures[i] is not null && captures[i] == captures[j];
                if (oneCapture) HoldOneCapture(pair, magick[i], magick[j], system[i], system[j]);

                MatchKind? theirs = PhotoMatcher.Compare(magick[i], magick[j])?.Kind, ours = PhotoMatcher.Compare(system[i], system[j])?.Kind;
                if (theirs == ours) continue;
                var line = $"{pair}: Magick.NET {Verdict(theirs)} ({Measures(magick[i], magick[j])}), {decoder} {Verdict(ours)} ({Measures(system[i], system[j])})";
                if (IsAtTheLimit(magick[i], magick[j], theirs, ours))
                {
                    atALimit++;
                    _allowed.Add($"{line}, within {Margin * 100:0}% of a limit");
                }
                // The shift of the hardware's reading cancels between two JPEGs but not against a format read in software.
                else if (jpegInHardware && read[i].Format == PictureFormat.Jpeg != (read[j].Format == PictureFormat.Jpeg)
                    && IsReadInSoftware(read[i].Format == PictureFormat.Jpeg ? read[j].Format : read[i].Format, heicInSoftware)
                    && theirs == MatchKind.SamePicture && ours == MatchKind.Similar)
                    _allowed.Add($"{line}, one read in hardware and one in software");
                // Two copies of one capture are duplicates in truth, so finding them so can lose no photo.
                else if (systemConvertsTables && oneCapture && (StandInSet.IsInTableProfile(read[i].File) || StandInSet.IsInTableProfile(read[j].File))
                    && theirs == MatchKind.Similar && ours == MatchKind.SamePicture)
                    _allowed.Add($"{line}, copies of one capture, one in a profile built on tables");
                else _broken.Add(line);
            }
        if (atALimit * OnePairIn > compared) _broken.Add($"{atALimit} of {compared:N0} pairs differ within {Margin * 100:0}% of a limit, more than 1 in {OnePairIn:N0}");
        return compared;
    }

    private void HoldOneCapture(string pair, Photo magickA, Photo magickB, Photo a, Photo b)
    {
        double ours = PhotoMatcher.LumaDifference(a.Signature, b.Signature), theirs = PhotoMatcher.LumaDifference(magickA.Signature, magickB.Signature);
        if (ours <= SameCaptureLimit) return;
        var line = $"{pair}, one capture: {Text(ours)}, over {Text(SameCaptureLimit)} (Magick.NET {Text(theirs)})";
        // Some copies lost more than that as they were made (a table-based profile, a GIF's palette), whoever reads them.
        (theirs > SameCaptureLimit ? _beyondThroughBoth : _broken).Add(line);
    }

    // A crop a few pixels out would pass every other bar.
    private void HoldSizes(List<StandInPicture> read, IReadOnlyDictionary<string, Reading> readings)
        => _broken.AddRange(read.Select(p => (p.File, p.Magick, Ours: readings[p.File])).Where(p => (p.Ours.Width, p.Ours.Height) != (p.Magick.Width, p.Magick.Height))
            .Select(p => $"{p.File}: {p.Ours.Width} × {p.Ours.Height} pixels, not Magick.NET's {p.Magick.Width} × {p.Magick.Height}"));

    private void HoldSharpness(List<StandInPicture> read, IReadOnlyDictionary<string, Reading> readings)
        => _broken.AddRange(read.Select(p => (p.File, Share: readings[p.File].Sharpness / p.Magick.Sharpness))
            .Where(p => !(Math.Abs(p.Share - 1) <= SharpnessShare))
            .Select(p => $"{p.File}: sharpness {Text(p.Share)} of Magick.NET's, not within {SharpnessShare * 100:0}%"));

    // Formats ImageIO reads in software where it reads a JPEG in hardware. HEIC is among them on a virtual Mac only: a real
    // one reads it in hardware too, and is held to every pair of a HEIC and a JPEG.
    private static bool IsReadInSoftware(PictureFormat format, bool heicInSoftware)
        => format is PictureFormat.Png or PictureFormat.Bmp or PictureFormat.Tiff or PictureFormat.Gif or PictureFormat.WebP
            || (heicInSoftware && format == PictureFormat.Heic);

    // Whether Magick.NET's own measure lies so near the limit the two verdicts part at that the next decoder may fall on
    // its other side: the edges' where either finds the pair unrelated, otherwise the luma's.
    private static bool IsAtTheLimit(Photo a, Photo b, MatchKind? theirs, MatchKind? ours)
        => theirs is null || ours is null
            ? IsNear(PhotoMatcher.GradientDifference(a.Signature, b.Signature), PhotoMatcher.SimilarDifference)
            : IsNear(PhotoMatcher.LumaDifference(a.Signature, b.Signature), LumaLimit(a.TakenOn, b.TakenOn));

    private static bool IsNear(double measure, double limit) => Math.Abs(measure - limit) <= Margin * limit;

    // The limit PhotoMatcher holds the two to: the closer one where their times say nothing for certain.
    private static double LumaLimit(DateTime? a, DateTime? b)
        => (a is null && b is null) || (a is { Millisecond: 0 } && b is { Millisecond: 0 }) ? PhotoMatcher.UnconfirmedSameDifference : PhotoMatcher.SameDifference;

    // The picture as a scan would record it, for the program's own matcher.
    private static Photo Record(StandInPicture picture, Reading reading) => new()
    {
        SourcePath = picture.File,
        FileName = picture.File[(picture.File.LastIndexOf('/') + 1)..],
        Width = reading.Width,
        Height = reading.Height,
        PerceptualHash = reading.Hash.ToString("X16", CultureInfo.InvariantCulture),
        Signature = reading.Signature,
        ReadBy = reading.ReadBy,
        TakenOn = picture.TakenOn,
    };

    private string Written(string decoder, List<StandInPicture> read, IReadOnlyDictionary<string, Reading> readings, List<string> skipped, int compared)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"# {decoder} held to Magick.NET\n\n{read.Count} pictures of the stand-in set read, {compared:N0} pairs compared.\n");
        foreach (var line in skipped) text.Append(CultureInfo.InvariantCulture, $"\n**{line}**\n");
        Section(_broken.Count == 0 ? "Breaks no bar" : $"Breaks a bar {_broken.Count} times", _broken);
        Section($"{_allowed.Count} verdicts differ and may", _allowed);
        Section($"{_beyondThroughBoth.Count} copies further from their capture than {Text(SameCaptureLimit)} through Magick.NET too", _beyondThroughBoth);
        text.Append("\n## How far each file reads from Magick.NET's reading of it\n\nReported only: pictures read by two decoders are never compared.\n\n");
        text.Append("| Kind | Files | Grey levels apart, median | Most | Sharpness, least and most of Magick.NET's |\n|---|---|---|---|---|\n");
        foreach (var kind in read.GroupBy(Kind).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var apart = kind.Select(p => PhotoMatcher.LumaDifference(readings[p.File].Signature, p.Magick.Signature)).Order().ToList();
            var sharp = kind.Select(p => readings[p.File].Sharpness / p.Magick.Sharpness).ToList();
            text.Append(CultureInfo.InvariantCulture, $"| {kind.Key} | {apart.Count} | {Text(apart[apart.Count / 2])} | {Text(apart[^1])} | {Text(sharp.Min())}–{Text(sharp.Max())} |\n");
        }
        return text.ToString();

        void Section(string title, List<string> lines)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n## {title}\n");
            foreach (var line in lines) text.Append(CultureInfo.InvariantCulture, $"\n- {line}");
            if (lines.Count > 0) text.Append('\n');
        }
    }

    // A twin's folder names its colour box, and a camera's file the way it was coded: "HEIC, nclx 12-1-6", "HEIC, camera g422s".
    private static string Kind(StandInPicture picture) => Name(picture.Format) + picture.File.Split('/') switch
    {
        ["nclx", var box, _] => $", nclx {box}",
        ["other", "cameras", var file] => $", camera {file.Split('.')[1]}",
        ["other", "samples", var file] => $", sample {file}",
        _ => "",
    };

    private static string Name(PictureFormat format) => format == PictureFormat.WebP ? "WebP" : format.ToString().ToUpperInvariant();

    private static string Verdict(MatchKind? kind) => kind switch { MatchKind.SamePicture => "duplicate", MatchKind.Similar => "similar", _ => "unrelated" };

    private static string Measures(Photo a, Photo b)
        => $"{Text(PhotoMatcher.LumaDifference(a.Signature, b.Signature))}, edges {Text(PhotoMatcher.GradientDifference(a.Signature, b.Signature))}";

    private static string Text(double measure) => measure.ToString("0.00#", CultureInfo.InvariantCulture);
}
