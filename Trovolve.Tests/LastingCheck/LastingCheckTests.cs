using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using ImageMagick;
using Trovolve.Desktop.Imaging;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;
using Trovolve.Infrastructure.Metadata;

namespace Trovolve.Tests.LastingCheck;

/// <summary>
/// The lasting check (docs/adr/0003): the decoder of the system the tests run on reads the public stand-in set, and is held
/// to Magick.NET's readings of it, so that no change quietly loses duplicates. That runs only where
/// <see cref="StandInSet.FolderVariable"/> names a folder to keep the set in (about 2.4 GB, downloaded once), as the
/// "decoders" job of ci.yml does. One test at a time, as each fills the memory with whole pictures.
/// </summary>
[NotInParallel(nameof(LastingCheckTests))]
public class LastingCheckTests
{
    /// <summary>The environment variable that makes a system unable to read HEIC fail the check, where it should be able to.</summary>
    public const string NeedsHeicVariable = "TROVOLVE_STAND_IN_NEEDS_HEIC";

    /// <summary>The environment variable naming what a phone's app read of the set in a simulator or an emulator, a line of JSON a picture.</summary>
    public const string PhoneReadingsVariable = "TROVOLVE_STAND_IN_READINGS";

    // A whole picture is large in memory, so few are read at once however many processors there are.
    private static readonly int AtOnce = Math.Min(4, Environment.ProcessorCount);

    // One client for the class, as each would hold its own connections.
    private static readonly HttpClient Client = new();

    // The samples Trovolve leaves to Windows, under the fallback's name: transparent in places, or made of another picture.
    private static readonly string[] LeftToTheSystem = [Sample("C006"), Sample("C008"), Sample("C014")];

    // Where ImageIO takes another picture in the file than libheif, Windows and Trovolve do (issue 84): the whole one and
    // not the thumbnail the file names, the one under a turn or crop, another of four; and it shows transparency its own way.
    private static readonly HashSet<string> AnotherPictureInImageIO = [.. LeftToTheSystem, Sample("C005"), "other/samples/cts-heifwriter_input.heic"];

    private static string Sample(string name) => $"other/samples/mpeg-{name}.heic";

    [Test]
    public async Task The_Systems_Decoder_Finds_What_Magick_Finds_In_The_Stand_In_Set(CancellationToken ct)
    {
        var (set, folder) = await SetAsync(ct);
        var pictures = Held(set);
        await Assert.That(set.Files).IsEquivalentTo(pictures.Select(p => p.File)).Because("the yardstick has to hold the set as published: make it again");

        // Linux has no decoder of its own: there Magick.NET is held to its own readings, which shows the yardstick still stands.
        var secondTries = new CountingClock();
        var (name, decoder) = OperatingSystem.IsWindows() ? ("Windows' own decoder", ThisSystems(secondTries))
            : OperatingSystem.IsMacOS() ? ("ImageIO", ThisSystems())
            : ("Magick.NET", await MagickAsync(set, ct));
        var (readings, unread) = await ReadAsync(set, pictures, decoder, ct);

        var on = $"{name} on {RuntimeInformation.OSDescription}, {RuntimeInformation.OSArchitecture}";
        var score = DecoderScore.Of(on, pictures, readings, unread,
            jpegInHardware: OperatingSystem.IsMacOS() && RuntimeInformation.OSArchitecture == Architecture.Arm64,
            heicInSoftware: OperatingSystem.IsMacOS() && IsVirtualMac(),
            systemConvertsTables: OperatingSystem.IsMacOS(),
            hdrItsOwnWay: OperatingSystem.IsMacOS(),
            onlyRead: OperatingSystem.IsMacOS() ? AnotherPictureInImageIO : null);
        await File.WriteAllTextAsync(Path.Combine(folder, "score.md"), score.Report, ct);
        Console.WriteLine(score.Report);
        // Said, so that a Windows that comes to fail more often is not hidden by being asked again.
        if (OperatingSystem.IsWindows()) Console.WriteLine($"HEIC files Windows was asked for a second time, having failed on them: {secondTries.Set}.");

        if (Environment.GetEnvironmentVariable(NeedsHeicVariable) is not null)
            // Whatever the reason, as a decoder that is there and fails says nothing of an extension.
            await Assert.That(pictures.Where(p => p.Format == PictureFormat.Heic && unread.ContainsKey(p.File)).Select(p => $"{p.File}: {unread[p.File]}")).IsEmpty()
                .Because("this machine should read every HEIC, with HEVC Video Extensions, and one not read is held to nothing");
        await Assert.That(score.Broken).IsEmpty().Because(string.Join('\n', score.Broken));
        // Only where a file is what it was meant to be, so that none quietly goes back to Windows' own reading.
        if (OperatingSystem.IsWindows())
            await Assert.That(readings.Where(r => r.Value.ReadBy == decoder.Names[1]).Select(r => r.Key)).IsEquivalentTo(LeftToTheSystem.Where(f => !unread.ContainsKey(f)));
    }

    [Test]
    public async Task Colours_Trovolve_Converts_Find_What_Magick_Finds_In_The_Stand_In_Set(CancellationToken ct)
    {
        // Decoded by Magick.NET, so that the conversion alone is held to it, on every system: only Windows converts colours
        // so. A HEIC needs no more than the same conversion, and is left out as the slowest to decode.
        var (set, _) = await SetAsync(ct);
        var pictures = ButHeic(Held(set));
        var (readings, unread) = await ReadAsync(set, pictures, new MagickPictureDecoder(trovolvesColours: true), ct);
        var score = DecoderScore.Of("Magick.NET with Trovolve's colours, but for HEIC", pictures, readings, unread);
        Console.WriteLine(score.Report);
        await Assert.That(unread).IsEmpty();
        await Assert.That(score.Broken).IsEmpty().Because(string.Join('\n', score.Broken));
    }

    [Test]
    public async Task Heic_Read_By_Trovolve_Finds_What_Magick_Finds_In_The_Stand_In_Set(CancellationToken ct)
    {
        // Windows' way of reading pictures, on a Mac: the HEVC in a HEIC decoded by the Mac, and all else done by Trovolve.
        // Every HEVC decoder has to give the same samples, so this holds the reader to the yardstick where no Windows PC is.
        Skip.Unless(OperatingSystem.IsMacOS(), "Only a Mac has the HEVC decoder this test uses. On Windows the program's own is held to the yardstick above.");
        if (!OperatingSystem.IsMacOS()) return;
        var (set, _) = await SetAsync(ct);
        var pictures = Held(set);
        var (readings, unread) = await ReadAsync(set, pictures, new WindowsWay(new HeifReader(new MacHevcDecoder())), ct);
        var score = DecoderScore.Of("Trovolve's own HEIF reader on a Mac", [.. pictures.Where(p => !LeftToTheSystem.Contains(p.File))], readings, unread);
        Console.WriteLine(score.Report);
        await Assert.That(unread.Where(u => u.Value == WindowsWay.Left).Select(u => u.Key)).IsEquivalentTo(LeftToTheSystem);
        await Assert.That(score.Broken).IsEmpty().Because(string.Join('\n', score.Broken));
    }

    [Test, Explicit]
    public async Task Lay_The_Set_Out_As_Files_For_A_Phones_App_To_Read(CancellationToken ct)
    {
        var (set, folder) = await SetAsync(ct);
        foreach (var picture in Held(set))
        {
            var bytes = await set.ReadAsync(picture.File, ct);
            if (Checksum(bytes) != picture.Sha256) throw new InvalidDataException($"{picture.File} is not the file the yardstick was read from.");
            var path = Path.Combine(folder, "pictures", picture.File);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, bytes, ct);
        }
    }

    [Test]
    public Task The_IPhone_App_Finds_What_Magick_Finds_In_The_Stand_In_Set(CancellationToken ct)
        // ImageIO in a simulator reads JPEG and HEIC alike in software, unlike on a real iPhone, so nothing is let through for hardware.
        => HoldTheIPhoneAppAsync(PhoneReadingsVariable, "The iPhone app in a simulator", jpegInHardware: false, "score-iphone.md", ct);

    /// <summary>The environment variable naming what the app read of the set on a real iPhone or iPad, which reads JPEG and HEIC in hardware as no simulator does.</summary>
    public const string RealIPhoneReadingsVariable = "TROVOLVE_STAND_IN_IPHONE_READINGS";

    [Test]
    public Task A_Real_IPhone_Finds_What_Magick_Finds_In_The_Stand_In_Set(CancellationToken ct)
        => HoldTheIPhoneAppAsync(RealIPhoneReadingsVariable, "The iPhone app on a real iPhone", jpegInHardware: true, "score-real-iphone.md", ct);

    private static async Task HoldTheIPhoneAppAsync(string variable, string what, bool jpegInHardware, string report, CancellationToken ct)
    {
        var from = Environment.GetEnvironmentVariable(variable);
        Skip.When(string.IsNullOrEmpty(from), $"What the iPhone app read is held to the yardstick where {variable} names it.");
        var (set, folder) = await SetAsync(ct);
        var pictures = Held(set);
        var (readings, unread) = PhoneReadings.Of(await File.ReadAllLinesAsync(from!, ct));
        // One the app never came to would be held to nothing.
        await Assert.That(readings.Keys.Concat(unread.Keys)).IsEquivalentTo(pictures.Select(p => p.File));
        await Assert.That(readings.Values.Select(r => r.ReadBy).Distinct().Single()!).StartsWith("ImageIO, chip family ");

        var score = DecoderScore.Of(what, pictures, readings, unread, jpegInHardware: jpegInHardware, systemConvertsTables: true, hdrItsOwnWay: true, onlyRead: AnotherPictureInImageIO);
        await File.WriteAllTextAsync(Path.Combine(folder, report), score.Report, ct);
        Console.WriteLine(score.Report);
        await Assert.That(score.Broken).IsEmpty().Because(string.Join('\n', score.Broken));
    }

    // How far apart a HEIC and its twin, which names the same colours without a profile, may read. One whose colours are left as they are reads up to 4.
    private const double TwinLimit = 0.05;

    // What no emulator has a decoder for, as it has no maker's that takes ten bits, nor any phone one for colours finer than its own. HDR is ten bits here.
    private static bool IsBeyondAnEmulator(string file)
        => StandInSet.IsHdr(file) || file.Contains("_10bit.", StringComparison.Ordinal)
            || (file.StartsWith("other/cameras/", StringComparison.Ordinal) && !file.Contains("420s8", StringComparison.Ordinal));

    // Coded in one piece, or in tiles, wider than Android's own HEVC decoder says it takes from Android 14: 4,096 pixels. With
    // no maker's to take them it is tried all the same, and Android 11's reads them.
    private static bool IsWide(string file) => file.Contains(".w420s8.", StringComparison.Ordinal) || file.Contains(".i420s8-big.", StringComparison.Ordinal);

    [Test]
    public async Task The_Android_App_Finds_What_Magick_Finds_In_The_Stand_In_Set(CancellationToken ct)
    {
        var from = Environment.GetEnvironmentVariable(PhoneReadingsVariable);
        Skip.When(string.IsNullOrEmpty(from), $"What the Android app read is held to the yardstick where {PhoneReadingsVariable} names it (android.yml).");
        var (set, folder) = await SetAsync(ct);
        var lines = await File.ReadAllLinesAsync(from!, ct);
        var (readings, unread) = PhoneReadings.Of(lines);

        // Everything is held to the bars but TIFF, which Android does not read, what an emulator cannot, and what is left to Android's own reading.
        var pictures = Held(set);
        var held = pictures.Where(p => p.Format != PictureFormat.Tiff && !IsBeyondAnEmulator(p.File) && !LeftToTheSystem.Contains(p.File) && !(IsWide(p.File) && unread.ContainsKey(p.File))).ToList();
        await Assert.That(held.Select(p => p.File).Where(f => !readings.ContainsKey(f) && !unread.ContainsKey(f))).IsEmpty();
        var score = DecoderScore.Of("The Android app in an emulator", held, readings, unread);
        await File.WriteAllTextAsync(Path.Combine(folder, "score-android.md"), score.Report, ct);
        Console.WriteLine(score.Report);
        Console.WriteLine($"Files wider than Android's own HEVC decoder takes: {pictures.Count(p => IsWide(p.File) && readings.ContainsKey(p.File))} read, {pictures.Count(p => IsWide(p.File) && unread.ContainsKey(p.File))} not.");

        await Assert.That(score.Broken).IsEmpty().Because(string.Join('\n', score.Broken));
        // Should an Android come to read any of these, it is to be scored before it is trusted (issues 90 and 162).
        await Assert.That(pictures.Where(p => (p.Format == PictureFormat.Tiff || IsBeyondAnEmulator(p.File)) && readings.ContainsKey(p.File)).Select(p => p.File)).IsEmpty();

        // An HDR photo with no codec to take it is said to be one, and never tried by Android, which makes its own of one (issue 185).
        await Assert.That(unread.Where(u => StandInSet.IsHdr(u.Key) && u.Value != HeifReader.HdrIsNotRead).Select(u => $"{u.Key}: {u.Value}")).IsEmpty();
        // What nothing read waits, for its own reason, and is not taken for a damaged file: all 12 TIFF, HDR photos, and those only cameras save.
        var notRead = PhoneReadings.NotRead(lines);
        await Assert.That(pictures.Count(p => p.Format == PictureFormat.Tiff && notRead.GetValueOrDefault(p.File) == WaitingReason.Tiff)).IsEqualTo(12);
        await Assert.That(pictures.Where(p => notRead.ContainsKey(p.File)).Select(p => (p.File, Why: notRead[p.File], Should: p.Format == PictureFormat.Tiff ? WaitingReason.Tiff : StandInSet.IsHdr(p.File) ? WaitingReason.Hdr : WaitingReason.Camera))
            .Where(p => p.Why != p.Should).Select(p => $"{p.File}: {p.Why?.ToString() ?? "unreadable"} ({unread[p.File]}), not {p.Should}")).IsEmpty();
        Console.WriteLine($"Waiting: {string.Join(", ", notRead.Values.GroupBy(w => w).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}"))}.");

        // One name for a HEIC and the JPEG made from it. What Android reads of HEIC itself is never compared by its pixels, as it
        // draws the three samples left to it alike, a turned one and a cropped one among them.
        await Assert.That(readings.Values.Select(r => r.ReadBy!).Distinct()).IsEquivalentTo(["Android, Trovolve's HEIC and colours, large JPEGs halved"]);
        await Assert.That(LeftToTheSystem.Where(readings.ContainsKey)).IsEmpty();

        // Colours a HEIC only names as Display P3's are converted once: it reads as its original, which has a profile.
        var twins = pictures.Select(p => p.File).Where(f => f.StartsWith(StandInSet.Twins + "12-", StringComparison.Ordinal))
            .Select(f => (File: f, Original: StandInSet.Originals + f[(f.LastIndexOf('/') + 1)..])).ToList();
        await Assert.That(twins).IsNotEmpty();
        await Assert.That(twins.Select(t => (t.File, Apart: PhotoMatcher.LumaDifference(readings[t.File].Signature, readings[t.Original].Signature)))
            .Where(t => t.Apart > TwinLimit).Select(t => $"{t.File}: {t.Apart:0.000} from its original")).IsEmpty();
    }

    /// <summary>The environment variable naming the files a real phone was given, one a line, as it is given fewer than the whole set.</summary>
    public const string PhoneGivenVariable = "TROVOLVE_STAND_IN_GIVEN";

    /// <summary>The environment variable saying whether the real phone's maker gives it a decoder for ten bits: "yes" or "no".</summary>
    public const string PhoneTenBitsVariable = "TROVOLVE_STAND_IN_TEN_BITS";

    // Colours finer than one for every four pixels, which no phone measured has a decoder for.
    private static bool IsFinerInColour(string file) => file.StartsWith("other/cameras/", StringComparison.Ordinal) && !file.Contains("420", StringComparison.Ordinal);

    [Test]
    public async Task A_Real_Android_Phone_Finds_What_Magick_Finds_In_What_It_Was_Given(CancellationToken ct)
    {
        var given = Environment.GetEnvironmentVariable(PhoneGivenVariable);
        Skip.When(string.IsNullOrEmpty(given), $"What a real phone read is held to the yardstick where {PhoneGivenVariable} names what it was given.");
        var tenBits = Environment.GetEnvironmentVariable(PhoneTenBitsVariable) switch
        {
            "yes" => true,
            "no" => false,
            var other => throw new InvalidOperationException($"{PhoneTenBitsVariable} has to say yes or no, not \"{other}\"."),
        };
        var from = Environment.GetEnvironmentVariable(PhoneReadingsVariable) ?? throw new InvalidOperationException($"{PhoneReadingsVariable} has to name what the phone read.");
        var files = (await File.ReadAllLinesAsync(given!, ct)).Where(l => l.Length > 0).ToHashSet();
        var lines = await File.ReadAllLinesAsync(from, ct);
        var (readings, unread) = PhoneReadings.Of(lines);
        var notRead = PhoneReadings.NotRead(lines);
        var pictures = Yardstick.Kept().Where(p => files.Contains(p.File)).ToList();

        // As in an emulator, but that a maker's decoder is to read ten bits and what is wider than Android's own takes.
        bool Beyond(string file) => tenBits ? IsFinerInColour(file) : IsBeyondAnEmulator(file);
        var held = pictures.Where(p => p.Format != PictureFormat.Tiff && !Beyond(p.File) && !LeftToTheSystem.Contains(p.File) && !(!tenBits && IsWide(p.File) && unread.ContainsKey(p.File))).ToList();
        var score = DecoderScore.Of("The Android app on a real phone", held, readings, unread);
        await File.WriteAllTextAsync(from + ".score.md", score.Report, ct);
        Console.WriteLine(score.Report);
        Console.WriteLine($"Given {files.Count}, held {held.Count}, read {readings.Count}, HDR read {readings.Keys.Count(StandInSet.IsHdr)}, ten bits read {readings.Keys.Count(IsBeyondAnEmulator)}, wide read {readings.Keys.Count(IsWide)}.");
        Console.WriteLine($"Waiting: {string.Join(", ", notRead.Values.GroupBy(w => w).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key?.ToString() ?? "unreadable"}"))}.");
        foreach (var (file, why) in unread.OrderBy(u => u.Key, StringComparer.Ordinal)) Console.WriteLine($"  not read: {file}: {why}");

        using (Assert.Multiple())
        {
            // One the app never came to would be held to nothing.
            await Assert.That(readings.Keys.Concat(unread.Keys)).IsEquivalentTo(files);
            await Assert.That(pictures.Count).IsEqualTo(files.Count);
            await Assert.That(score.Broken).IsEmpty().Because(string.Join('\n', score.Broken));
            await Assert.That(pictures.Where(p => (p.Format == PictureFormat.Tiff || Beyond(p.File)) && readings.ContainsKey(p.File)).Select(p => p.File)).IsEmpty();
            // No HDR photo is ever left to Android, and what nothing read waits, for its own reason.
            await Assert.That(unread.Where(u => StandInSet.IsHdr(u.Key) && !notRead.ContainsKey(u.Key)).Select(u => $"{u.Key}: {u.Value}")).IsEmpty();
            await Assert.That(pictures.Where(p => notRead.ContainsKey(p.File)).Select(p => (p.File, Why: notRead[p.File], Should: p.Format == PictureFormat.Tiff ? WaitingReason.Tiff : StandInSet.IsHdr(p.File) ? WaitingReason.Hdr : WaitingReason.Camera))
                .Where(p => p.Why != p.Should).Select(p => $"{p.File}: {p.Why?.ToString() ?? "unreadable"} ({unread[p.File]}), not {p.Should}")).IsEmpty();
            await Assert.That(readings.Values.Select(r => r.ReadBy!).Distinct()).IsEquivalentTo(["Android, Trovolve's HEIC and colours, large JPEGs halved"]);
        }
    }

    /// <summary>Reads HEIC with Trovolve's reader, and other pictures with Magick.NET and Trovolve's colours, as Windows' decoder does with WIC.</summary>
    private sealed class WindowsWay(HeifReader reader) : IPictureDecoder
    {
        /// <summary>What is said of a file the reader leaves to the system.</summary>
        public const string Left = "Left to the system.";

        private readonly MagickPictureDecoder _others = new(trovolvesColours: true);

        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["As Windows"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
            => format == PictureFormat.Heic
                ? Task.Run(() => reader.Read(picture, ct) ?? throw new UnreadableImageException(Left), ct)
                : _others.DecodeAsync(picture, format, ct);
    }

    [Test, Explicit]
    public async Task Make_The_Yardstick_Again(CancellationToken ct)
    {
        var (set, _) = await SetAsync(ct);
        var magick = new PictureAnalyzer(await MagickAsync(set, ct));
        var pictures = new ConcurrentDictionary<string, StandInPicture>();
        await Parallel.ForEachAsync(set.Files, new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = ct }, async (file, stop) =>
        {
            var bytes = await set.ReadAsync(file, stop);
            var details = new Photo { SourcePath = file, FileName = file };
            await new BasicExifMetadataExtractor().ExtractAsync(details, new MemoryStream(bytes), stop);
            pictures[file] = new StandInPicture(file, Checksum(bytes), PictureSignature.Of(bytes.AsSpan(0, PictureSignature.Needed))!.Value, details.TakenOn,
                Reading.Of(await magick.AnalyzeAsync(new MemoryStream(bytes), stop)));
        });
        await using var to = File.Create(BesideThisFile(Yardstick.FileName));
        Yardstick.Write(to, set.Files.Select(f => pictures[f]));
    }

    [Test]
    public async Task The_Yardstick_Holds_The_Whole_Set()
    {
        var files = Yardstick.Kept().Select(p => p.File).ToList();
        await Assert.That((Under("originals/"), Under("iphone-jpeg/"), Under("made/"), Under("nclx/"), Under("other/profiles/") + Under("other/formats/"), Under("other/sharing/")))
            .IsEqualTo((84, 59, 36, 204, 58, 12));
        await Assert.That((Under("other/cameras/"), files.Count(StandInSet.IsHdr), Under("other/samples/"), Under("other/hdr/"))).IsEqualTo((54, 12 + 114, 14, 114));

        int Under(string folder) => files.Count(f => f.StartsWith(folder, StringComparison.Ordinal));
    }

    [Test]
    public async Task By_The_Yardstick_Hdr_Copies_Of_One_Light_Are_Duplicates_And_Each_Is_Found_Beside_Its_Ordinary_Photo()
    {
        var kept = Yardstick.Kept().ToDictionary(p => p.File, p => DecoderScore.Record(p, p.Magick));
        var captures = kept.Keys.Where(f => f.EndsWith(".pq.heic", StringComparison.Ordinal)).Select(f => f["other/hdr/".Length..^".pq.heic".Length]).ToList();
        await Assert.That(captures.Count).IsEqualTo(57);
        foreach (var capture in captures)
        {
            Photo pq = kept[$"other/hdr/{capture}.pq.heic"], hlg = kept[$"other/hdr/{capture}.hlg.heic"];
            await Assert.That(PhotoMatcher.Compare(pq, hlg)?.Kind).IsEqualTo(MatchKind.SamePicture).Because(capture);
            // Never lost sight of, as issue 92 measured it: similar shots, but for the very few near enough to be duplicates.
            foreach (var hdr in new[] { pq, hlg })
                await Assert.That(PhotoMatcher.Compare(hdr, kept[$"{StandInSet.Originals}{capture}.HEIC"])).IsNotNull().Because(hdr.FileName);
        }
        await Assert.That(captures.Count(c => PhotoMatcher.Compare(kept[$"other/hdr/{c}.pq.heic"], kept[$"{StandInSet.Originals}{c}.HEIC"])!.Kind == MatchKind.Similar)).IsGreaterThanOrEqualTo(56);
    }

    [Test]
    public async Task The_Yardstick_Reads_A_Twin_Naming_Display_P3_As_Its_Original_And_The_Control_As_Its_Numbers()
    {
        var kept = Yardstick.Kept().ToDictionary(p => p.File, p => p.Magick);
        foreach (var file in kept.Keys.Where(f => f.StartsWith(StandInSet.Twins + "12-", StringComparison.Ordinal)))
            await Assert.That(kept[file].Signature.AsSpan().SequenceEqual(Original(file).Signature)).IsTrue().Because(file);
        // But for a black-and-white edit, whose greys are the same whichever primaries they are named by.
        var alike = kept.Keys.Where(f => f.StartsWith(StandInSet.Twins + "1-", StringComparison.Ordinal) && kept[f].Signature.AsSpan().SequenceEqual(Original(f).Signature));
        await Assert.That(alike).IsEquivalentTo(["nclx/1-13-6/IMG_E3057.HEIC"]);

        Reading Original(string twin) => kept[StandInSet.Originals + twin[(twin.LastIndexOf('/') + 1)..]];
    }

    /// <summary>The system's clock, counting the waits it is asked for.</summary>
    private sealed class CountingClock : TimeProvider
    {
        private int _set;

        /// <summary>How many there were.</summary>
        public int Set => _set;

        /// <inheritdoc />
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Interlocked.Increment(ref _set);
            return base.CreateTimer(callback, state, dueTime, period);
        }
    }

    /// <summary>The decoder the program has on this system, as it is put together there; Linux has none.</summary>
    /// <param name="clock">What Windows' waits before a second try by; the system's own when null.</param>
    internal static IPictureDecoder ThisSystems(TimeProvider? clock = null)
        => OperatingSystem.IsWindows() ? new WindowsPictureDecoder(new MediaFoundationHevcDecoder(), new WicPictureDecoder(), clock ?? TimeProvider.System)
            : OperatingSystem.IsMacOS() ? new ImageIOPictureDecoder()
            : throw new PlatformNotSupportedException("Linux has no picture decoder of its own.");

    // Magick.NET's readings of what there is of the set: all of it, but for a picture whoever gave it away has taken down.
    private static List<StandInPicture> Held(StandInSet set)
    {
        foreach (var (file, why) in set.Gone) Console.WriteLine($"{file} is left out: {why}");
        return [.. Yardstick.Kept().Where(p => !set.Gone.ContainsKey(p.File))];
    }

    private static List<StandInPicture> ButHeic(IEnumerable<StandInPicture> pictures) => [.. pictures.Where(p => p.Format != PictureFormat.Heic)];

    // What a decoder reads of each picture, and why it does not read the rest.
    private static async Task<(ConcurrentDictionary<string, Reading> Readings, ConcurrentDictionary<string, string> Unread)> ReadAsync(
        StandInSet set, IReadOnlyList<StandInPicture> pictures, IPictureDecoder decoder, CancellationToken ct)
    {
        var analyzer = new PictureAnalyzer(decoder);
        var readings = new ConcurrentDictionary<string, Reading>();
        var unread = new ConcurrentDictionary<string, string>();
        await Parallel.ForEachAsync(pictures, new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = ct }, async (picture, stop) =>
        {
            var bytes = await set.ReadAsync(picture.File, stop);
            if (Checksum(bytes) != picture.Sha256) throw new InvalidDataException($"{picture.File} is not the file the yardstick was read from.");
            try
            {
                var analysis = await analyzer.AnalyzeAsync(new MemoryStream(bytes), stop);
                if (analysis.Signature is null) unread[picture.File] = $"Read by {analysis.ReadBy}, and so matched only as an identical file.";
                else readings[picture.File] = Reading.Of(analysis);
            }
            catch (UnreadableImageException ex) { unread[picture.File] = ex.Message; }
        });
        return (readings, unread);
    }

    // The set, fetched and checked, and the folder it is kept in; the test is skipped where no folder is named.
    private static async Task<(StandInSet Set, string Folder)> SetAsync(CancellationToken ct)
    {
        var folder = Environment.GetEnvironmentVariable(StandInSet.FolderVariable);
        Skip.When(string.IsNullOrEmpty(folder), $"The lasting check runs where {StandInSet.FolderVariable} names a folder to keep the stand-in set in (about 2.4 GB).");
        var set = new StandInSet(folder!, Client, StandInSet.Published);
        await set.FetchAsync(ct);
        return (set, folder!);
    }

    // The yardstick's decoder: libheif hands back no profile for a HEIC that only names its colours, so Magick.NET is given
    // the Display P3 profile the stand-in originals carry, and Trovolve's own conversion never checks itself.
    private static async Task<MagickPictureDecoder> MagickAsync(StandInSet set, CancellationToken ct)
        => new(new ColorProfile(HeifFile.Read(await set.ReadAsync("originals/IMG_3043.HEIC", ct)).Colour.Profile!));

    // Whether macOS says it runs in a virtual machine, as GitHub's does. One that will not say is held to a real Mac's bars.
    private static bool IsVirtualMac()
    {
        nint size = sizeof(int);
        return sysctlbyname("kern.hv_vmm_present", out var present, ref size, IntPtr.Zero, 0) == 0 && present == 1;
    }

    [DllImport("libc", ExactSpelling = true)]
    private static extern int sysctlbyname([MarshalAs(UnmanagedType.LPStr)] string name, out int value, ref nint size, IntPtr newValue, nint newSize);

    private static string Checksum(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static string BesideThisFile(string name, [CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, name);
}
