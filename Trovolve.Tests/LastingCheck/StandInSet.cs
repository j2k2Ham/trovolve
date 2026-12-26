using System.IO.Compression;
using System.Security.Cryptography;

namespace Trovolve.Tests.LastingCheck;

/// <summary>One archive of the stand-in set: on the pre-release the set is published on, unless it is somebody else's.</summary>
/// <param name="Name">Its name there, and in the folder it is kept in.</param>
/// <param name="Sha256">The checksum it must have, in lower-case hex.</param>
internal sealed record StandInArchive(string Name, string Sha256)
{
    /// <summary>Where it is when it is somebody else's, who may take it down: then its picture is left out. Null for Trovolve's own.</summary>
    public TheirPicture? Theirs { get; init; }
}

/// <summary>A picture somebody else gives away, which Trovolve may use and not publish again.</summary>
/// <param name="Address">Where its archive is.</param>
/// <param name="File">The path it has in the set, whose last part is its name in that archive.</param>
internal sealed record TheirPicture(string Address, string File);

/// <summary>
/// The stand-in set: about 60 photos Jamie took on purpose, of nothing private, with the iPhone's JPEGs of them and copies
/// made in other ways (issues 60, 82 and 93), some as cameras save them (issue 84) or in HDR (issue 92), with public samples of cameras' and
/// other phones' HEIF, so that anyone's machine can hold a decoder to them. Downloaded once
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
        new("cameras84.zip", "a2551512c27e7d2d2caee972bc4da2200f96412f143e64efd21a31a3b35d14e4"),
        // Android's and MPEG's, with their licences.
        new("camera-samples.zip", "c500efba6445de767b085584b7ca8a0b999e36b2fdc66b56d005ccf4dc06f994"),
        // The iPhone photos as the HDR pictures Apple shows, once in PQ and once in HLG (issue 92).
        new("hdr92.zip", "38aeb2beae1b841acc0f458f8667984d6c75e7d414c9fde86d9ae90fb85f3229"),
        // A Samsung S25 Ultra's, which its owner gave to libvips (issue 5132 there) without a licence to publish it again.
        new("samsung_hdr.zip", "e10c1a00aa74db644d6d60ef89d4906b293e75563e7d1e636ac87f6eb51a7f46")
        {
            Theirs = new("https://github.com/user-attachments/files/30158446/samsung_hdr.zip", "other/samples/samsung_hdr.heic"),
        },
    ];

    /// <summary>The folder of the set the photos are in as the iPhone holds them.</summary>
    public const string Originals = "originals/";

    // Long enough for the largest archive on a slow line, and short enough that one that stalls says so.
    private static readonly TimeSpan DownloadLimit = TimeSpan.FromMinutes(20);

    private const string IPhoneJpegs = "iphone-jpeg/", HdrCopies = "other/hdr/";

    // Display P3 as an edit saved on iOS 17 names it, Display P3 with its own curve, and the control: the same numbers as sRGB.
    private const string Control = "1-13-6";
    private static readonly string[] ColourBoxes = ["12-1-6", "12-13-6", Control];

    private static readonly HashSet<string> PictureExtensions = new([".heic", ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".webp"], StringComparer.OrdinalIgnoreCase);

    // Which archive holds each picture, and under what name.
    private readonly SortedDictionary<string, (string Archive, string Entry)> _archiveOf = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _gone = [];

    /// <summary>The pictures left out, as whoever gave them away no longer does, and what came of asking.</summary>
    public IReadOnlyDictionary<string, string> Gone => _gone;

    /// <summary>Every picture of the set by its path in it, the twins among them; empty until <see cref="FetchAsync"/>.</summary>
    public IReadOnlyList<string> Files
        => [.. _archiveOf.Keys, .. ColourBoxes.SelectMany(box => _archiveOf.Keys.Where(IsOriginalHeic).Select(f => $"{Twins}{box}/{f[Originals.Length..]}"))];

    /// <summary>
    /// The capture a file was saved from, as it looked: the same for every file that shows it so ("3043", or "E3045" for its
    /// edited version, which looks otherwise); null for a control twin, whose colours are not the capture's. An HDR copy looks
    /// otherwise than its ordinary photo ("3043 HDR"), and so do those cameras' files made from the ordinary photo alone, whose PQ
    /// and HLG do not mean the same light.
    /// </summary>
    /// <param name="file">The file's path in the set.</param>
    /// <param name="files">The set's files, which say whether a photo was edited.</param>
    public static string? CaptureOf(string file, IReadOnlySet<string> files)
    {
        if (file.StartsWith($"{Twins}{Control}/", StringComparison.Ordinal)) return null;
        var capture = file[(file.LastIndexOf('/') + 1)..].Split('.')[0].Replace("IMG_", "", StringComparison.Ordinal);
        if (IsHdr(file)) return capture + (file.StartsWith(HdrCopies, StringComparison.Ordinal) ? " HDR" : file.Contains("pq-t.", StringComparison.Ordinal) ? " PQ" : " HLG");
        return file.StartsWith(IPhoneJpegs, StringComparison.Ordinal) && files.Contains($"{Originals}IMG_E{capture}.HEIC") ? $"E{capture}" : capture;
    }

    /// <summary>
    /// Whether a file is a copy in a colour profile built on tables: those made in one (issue 82), and those an iPhone wrote
    /// in Apple's sharing profiles (issue 93).
    /// </summary>
    public static bool IsInTableProfile(string file)
        => file.StartsWith("other/sharing/", StringComparison.Ordinal) || (file.StartsWith("other/profiles/", StringComparison.Ordinal) && file.Contains(".lut", StringComparison.Ordinal));

    /// <summary>Whether a file is an HDR photo (PQ or HLG): the iPhone's made so and those made as cameras save them, none of the samples.</summary>
    public static bool IsHdr(string file) => file.StartsWith(HdrCopies, StringComparison.Ordinal) || file.Contains("pq-t.", StringComparison.Ordinal) || file.Contains("hlg-t.", StringComparison.Ordinal);

    /// <summary>Downloads what is not in the folder yet, and checks every archive, those kept from before too.</summary>
    /// <exception cref="IOException">An archive could not be downloaded, or is not the one published; the message says which, and what to do.</exception>
    public async Task FetchAsync(CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        foreach (var archive in archives)
        {
            var path = Path.Combine(folder, archive.Name);
            if (!File.Exists(path))
            {
                try { await DownloadAsync(archive, path, ct); }
                catch (IOException ex) when (archive.Theirs is not null)
                {
                    _gone[archive.Theirs.File] = ex.Message;
                    continue;
                }
            }
            else if (await ChecksumAsync(path, ct) is var kept && kept != archive.Sha256)
                throw new IOException($"{path} is not the stand-in set's: its SHA-256 is {kept}, not {archive.Sha256}. Delete it, and the check downloads it again.");
            using var zip = ZipFile.OpenRead(path);
            if (archive.Theirs is { File: var file }) _archiveOf[file] = (path, file[(file.LastIndexOf('/') + 1)..]);
            // The camera files came with their originals, which the set has already.
            else foreach (var entry in zip.Entries.Where(e => PictureExtensions.Contains(Path.GetExtension(e.FullName)))) _archiveOf.TryAdd(entry.FullName, (path, entry.FullName));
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
        var (archive, name) = _archiveOf[file];
        using var zip = ZipFile.OpenRead(archive);
        await using var picture = zip.GetEntry(name)!.Open();
        var bytes = new MemoryStream();
        await picture.CopyToAsync(bytes, ct);
        return bytes.ToArray();
    }

    private static bool IsOriginalHeic(string file) => file.StartsWith(Originals, StringComparison.Ordinal) && file.EndsWith(".HEIC", StringComparison.Ordinal);

    private async Task DownloadAsync(StandInArchive archive, string path, CancellationToken ct)
    {
        // Under another name until it is whole and checked, so that one cut short is never taken for the archive.
        var arriving = path + ".part";
        var address = archive.Theirs?.Address ?? Address + archive.Name;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(DownloadLimit);
        try
        {
            using var answer = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            answer.EnsureSuccessStatusCode();
            await using var to = File.Create(arriving);
            await answer.Content.CopyToAsync(to, limit.Token);
        }
        // Given up for want of an answer, unless whoever asked has stopped the test.
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            throw new IOException($"The stand-in set's {archive.Name} could not be downloaded from {address}: {ex.Message}", ex);
        }
        if (await ChecksumAsync(arriving, ct) is var arrived && arrived != archive.Sha256)
        {
            File.Delete(arriving);
            throw new IOException($"The {archive.Name} downloaded from {address} is not the stand-in set's: its SHA-256 is {arrived}, not {archive.Sha256}.");
        }
        File.Move(arriving, path);
    }

    private static async Task<string> ChecksumAsync(string path, CancellationToken ct)
    {
        await using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(file, ct));
    }
}
