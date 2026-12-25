using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using ImageMagick;
using Trovolve.Desktop.Imaging;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;
using Trovolve.Infrastructure.Metadata;

namespace Trovolve.Tests.LastingCheck;

/// <summary>
/// The lasting check (docs/adr/0003): the decoder of the system the tests run on reads the public stand-in set, and is held
/// to Magick.NET's readings of it, so that no change quietly loses duplicates. That runs only where
/// <see cref="StandInSet.FolderVariable"/> names a folder to keep the set in (about 1 GB, downloaded once), as the
/// "decoders" job of ci.yml does. One test at a time, as each fills the memory with whole pictures.
/// </summary>
[NotInParallel(nameof(LastingCheckTests))]
public class LastingCheckTests
{
    /// <summary>The environment variable that makes a system unable to read HEIC fail the check, where it should be able to.</summary>
    public const string NeedsHeicVariable = "TROVOLVE_STAND_IN_NEEDS_HEIC";

    // A whole picture is large in memory, so few are read at once however many processors there are.
    private static readonly int AtOnce = Math.Min(4, Environment.ProcessorCount);

    // One client for the class, as each would hold its own connections.
    private static readonly HttpClient Client = new();

    [Test]
    public async Task The_Systems_Decoder_Finds_What_Magick_Finds_In_The_Stand_In_Set(CancellationToken ct)
    {
        var (set, folder) = await SetAsync(ct);
        var pictures = Yardstick.Kept();
        await Assert.That(set.Files).IsEquivalentTo(pictures.Select(p => p.File)).Because("the yardstick has to hold the set as published: make it again");

        // Linux has no decoder of its own: there Magick.NET is held to its own readings, which shows the yardstick still stands.
        var (name, decoder) = OperatingSystem.IsWindows() ? ("Windows' own decoder", new WindowsPictureDecoder(new MediaFoundationHevcDecoder(), new WicPictureDecoder()))
            : OperatingSystem.IsMacOS() ? ("ImageIO", (IPictureDecoder)new ImageIOPictureDecoder())
            : ("Magick.NET", await MagickAsync(set, ct));
        var (readings, unread) = await ReadAsync(set, pictures, decoder, ct);

        var on = $"{name} on {RuntimeInformation.OSDescription}, {RuntimeInformation.OSArchitecture}";
        var score = DecoderScore.Of(on, pictures, readings, unread,
            jpegInHardware: OperatingSystem.IsMacOS() && RuntimeInformation.OSArchitecture == Architecture.Arm64,
            heicInSoftware: OperatingSystem.IsMacOS() && IsVirtualMac(),
            systemConvertsTables: OperatingSystem.IsMacOS());
        await File.WriteAllTextAsync(Path.Combine(folder, "score.md"), score.Report, ct);
        Console.WriteLine(score.Report);

        if (Environment.GetEnvironmentVariable(NeedsHeicVariable) is not null)
            // Whatever the reason, as a decoder that is there and fails says nothing of an extension.
            await Assert.That(pictures.Where(p => p.Format == PictureFormat.Heic && unread.ContainsKey(p.File)).Select(p => $"{p.File}: {unread[p.File]}")).IsEmpty()
                .Because("this machine should read every HEIC, with HEVC Video Extensions, and one not read is held to nothing");
        await Assert.That(score.Broken).IsEmpty().Because(string.Join('\n', score.Broken));
    }

    [Test]
    public async Task Colours_Trovolve_Converts_Find_What_Magick_Finds_In_The_Stand_In_Set(CancellationToken ct)
    {
        // Decoded by Magick.NET, so that the conversion alone is held to it, on every system: only Windows converts colours
        // so. A HEIC needs no more than the same conversion, and is left out as the slowest to decode.
        var (set, _) = await SetAsync(ct);
        var pictures = ButHeic(Yardstick.Kept());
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
        var pictures = Yardstick.Kept();
        var (readings, unread) = await ReadAsync(set, pictures, new WindowsWay(new HeifReader(new MacHevcDecoder())), ct);
        var score = DecoderScore.Of("Trovolve's own HEIF reader on a Mac", pictures, readings, unread);
        Console.WriteLine(score.Report);
        await Assert.That(unread).IsEmpty();
        await Assert.That(score.Broken).IsEmpty().Because(string.Join('\n', score.Broken));
    }

    /// <summary>Reads HEIC with Trovolve's reader, and other pictures with Magick.NET and Trovolve's colours, as Windows' decoder does with WIC.</summary>
    private sealed class WindowsWay(HeifReader reader) : IPictureDecoder
    {
        private readonly MagickPictureDecoder _others = new(trovolvesColours: true);

        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["As Windows"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
            => format == PictureFormat.Heic
                ? Task.Run(() => reader.Read(picture, ct) ?? throw new UnreadableImageException("Left to the system."), ct)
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

        int Under(string folder) => files.Count(f => f.StartsWith(folder, StringComparison.Ordinal));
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
        Skip.When(string.IsNullOrEmpty(folder), $"The lasting check runs where {StandInSet.FolderVariable} names a folder to keep the stand-in set in (about 1 GB).");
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
