using System.IO.Compression;
using System.Security.Cryptography;

namespace Trovolve.Tests.LastingCheck;

/// <summary>One file of the pre-release the stand-in set is published on.</summary>
/// <param name="Name">Its name there.</param>
/// <param name="Sha256">The checksum it must have, in lower-case hex.</param>
internal sealed record StandInArchive(string Name, string Sha256);

/// <summary>
/// The stand-in set: about 60 photos Jamie took on purpose, of nothing private, with the iPhone's JPEGs of them and copies
/// made in other ways (issues 60, 82 and 93), public so that anyone's machine can hold a decoder to them. Downloaded once
/// into a folder and read from the archives there; the nclx twins of its HEIC (issue 65) are made as they are read.
/// </summary>
/// <param name="folder">Where the archives are kept between runs.</param>
/// <param name="http">What downloads them.</param>
/// <param name="archives">What to download: <see cref="Published"/> but in tests.</param>
internal sealed class StandInSet(string folder, HttpClient http, IReadOnlyList<StandInArchive> archives)
{
    /// <summary>The environment variable naming the folder the set is kept in; the lasting check runs only where it is set.</summary>
    public const string FolderVariable = "TROVOLVE_STAND_IN";

    /// <summary>The pre-release the archives are on.</summary>
    public const string Address = "https://github.com/j2k2Ham/trovolve/releases/download/decoder-stand-in-set/";

    /// <summary>The folder of the set the nclx twins are in, one folder within it for each colour box.</summary>
    public const string Twins = "nclx/";

    /// <summary>The archives of the set, as published.</summary>
    public static readonly IReadOnlyList<StandInArchive> Published =
    [
        new("decoder-stand-in-set.zip", "c1eba38cc6d6bfa0566d07d248442b62a269c5e2347caf22263a539fb47c8545"),
        new("made-copies.zip", "e082dedae262a855b9e139906420ce9b1c239875d04571423ce7a6be457ee089"),
        new("other-copies.zip", "e4aeb021bad48e14b19d7ffa3cadafe46d6582b7209d2ba8ab20ec3fefb77183"),
        new("sharing-copies.zip", "c65af1c22443326c8b6a004687fae8daabc584eb5787133b524d78a8625f9d38"),
    ];

    /// <summary>The folder of the set the photos are in as the iPhone holds them.</summary>
    public const string Originals = "originals/";

    // Long enough for the largest archive on a slow line, and short enough that one that stalls says so.
    private static readonly TimeSpan DownloadLimit = TimeSpan.FromMinutes(20);

    private const string IPhoneJpegs = "iphone-jpeg/";

    // Display P3 as an edit saved on iOS 17 names it, Display P3 with its own curve, and the control: the same numbers as sRGB.
    private const string Control = "1-13-6";
    private static readonly string[] ColourBoxes = ["12-1-6", "12-13-6", Control];

    private static readonly HashSet<string> PictureExtensions = new([".heic", ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".webp"], StringComparer.OrdinalIgnoreCase);

    // Which archive holds each picture.
    private readonly SortedDictionary<string, string> _archiveOf = new(StringComparer.Ordinal);

    /// <summary>Every picture of the set by its path in it, the twins among them; empty until <see cref="FetchAsync"/>.</summary>
    public IReadOnlyList<string> Files
        => [.. _archiveOf.Keys, .. ColourBoxes.SelectMany(box => _archiveOf.Keys.Where(IsOriginalHeic).Select(f => $"{Twins}{box}/{f[Originals.Length..]}"))];

    /// <summary>
    /// The capture a file was saved from, as it looked: the same for every file that shows it so ("3043", or "E3045" for its
    /// edited version, which looks otherwise); null for a control twin, whose colours are not the capture's.
    /// </summary>
    /// <param name="file">The file's path in the set.</param>
    /// <param name="files">The set's files, which say whether a photo was edited.</param>
    public static string? CaptureOf(string file, IReadOnlySet<string> files)
    {
        if (file.StartsWith($"{Twins}{Control}/", StringComparison.Ordinal)) return null;
        var capture = file[(file.LastIndexOf('/') + 1)..].Split('.')[0].Replace("IMG_", "", StringComparison.Ordinal);
        return file.StartsWith(IPhoneJpegs, StringComparison.Ordinal) && files.Contains($"{Originals}IMG_E{capture}.HEIC") ? $"E{capture}" : capture;
    }

    /// <summary>
    /// Whether a file is a copy in a colour profile built on tables: those made in one (issue 82), and those an iPhone wrote
    /// in Apple's sharing profiles (issue 93).
    /// </summary>
    public static bool IsInTableProfile(string file)
        => file.StartsWith("other/sharing/", StringComparison.Ordinal) || (file.StartsWith("other/profiles/", StringComparison.Ordinal) && file.Contains(".lut", StringComparison.Ordinal));

    /// <summary>Downloads what is not in the folder yet, and checks every archive, those kept from before too.</summary>
    /// <exception cref="IOException">An archive could not be downloaded, or is not the one published; the message says which, and what to do.</exception>
    public async Task FetchAsync(CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        foreach (var archive in archives)
        {
            var path = Path.Combine(folder, archive.Name);
            if (!File.Exists(path)) await DownloadAsync(archive, path, ct);
            else if (await ChecksumAsync(path, ct) is var kept && kept != archive.Sha256)
                throw new IOException($"{path} is not the stand-in set's: its SHA-256 is {kept}, not {archive.Sha256}. Delete it, and the check downloads it again.");
            using var zip = ZipFile.OpenRead(path);
            foreach (var entry in zip.Entries.Where(e => PictureExtensions.Contains(Path.GetExtension(e.FullName)))) _archiveOf[entry.FullName] = path;
        }
    }

    /// <summary>A picture's bytes: from its archive, or for a twin its original with the colour box its folder names.</summary>
    public async Task<byte[]> ReadAsync(string file, CancellationToken ct)
    {
        if (file.StartsWith(Twins, StringComparison.Ordinal))
        {
            var parts = file.Split('/');
            var box = parts[1].Split('-').Select(int.Parse).ToArray();
            return HeicColour.WithNclx(await ReadAsync(Originals + parts[2], ct), box[0], box[1], box[2]);
        }
        // An archive opened afresh each time, as one is not to be read by several at once.
        using var zip = ZipFile.OpenRead(_archiveOf[file]);
        await using var picture = zip.GetEntry(file)!.Open();
        var bytes = new MemoryStream();
        await picture.CopyToAsync(bytes, ct);
        return bytes.ToArray();
    }

    private static bool IsOriginalHeic(string file) => file.StartsWith(Originals, StringComparison.Ordinal) && file.EndsWith(".HEIC", StringComparison.Ordinal);

    private async Task DownloadAsync(StandInArchive archive, string path, CancellationToken ct)
    {
        // Under another name until it is whole and checked, so that one cut short is never taken for the archive.
        var arriving = path + ".part";
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(DownloadLimit);
        try
        {
            using var answer = await http.GetAsync(Address + archive.Name, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            answer.EnsureSuccessStatusCode();
            await using var to = File.Create(arriving);
            await answer.Content.CopyToAsync(to, limit.Token);
        }
        // Given up for want of an answer, unless whoever asked has stopped the test.
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new IOException($"The stand-in set's {archive.Name} could not be downloaded from {Address}: {ex.Message}", ex);
        }
        if (await ChecksumAsync(arriving, ct) is var arrived && arrived != archive.Sha256)
        {
            File.Delete(arriving);
            throw new IOException($"The {archive.Name} downloaded from {Address} is not the stand-in set's: its SHA-256 is {arrived}, not {archive.Sha256}.");
        }
        File.Move(arriving, path);
    }

    private static async Task<string> ChecksumAsync(string path, CancellationToken ct)
    {
        await using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(file, ct));
    }
}
