using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Trovolve.Application.Scanning;
using Trovolve.Domain.Services;

namespace Trovolve.Tests.Endpoints;

/// <summary>A HEIC a computer cannot read and the JPEG made from it, from the scan to Undo, through the program's own addresses.</summary>
public sealed class HeicAndItsJpegTests : IDisposable
{
    private static readonly byte[] Unedited = AppleRecord.Of(("0", AppleRecord.Whole(1)), ("5", AppleRecord.Whole(1))),
        Edited = AppleRecord.Of(("0", AppleRecord.Whole(1)), ("5", AppleRecord.Whole(0)));

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("trovolve-heic-");
    private readonly WaitingAnalyzer _analyzer = new();
    private readonly TestApi _api;

    public HeicAndItsJpegTests() => _api = new TestApi(s => s.AddSingleton<IImageAnalyzer>(_analyzer));

    public void Dispose() => TestFiles.Remove(_root);

    private string Write(string name, byte[] content)
    {
        var path = Path.Combine(_root.FullName, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        return path;
    }

    private async Task ScanAsync(CancellationToken ct)
    {
        await new ScanApi(_api).StartAsync(Http.Post("scan/start", JsonSerializer.Serialize(new { primaryLocation = _root.FullName, recursive = true })).FromClient(), ct);
        await _api.Services.GetRequiredService<ScanRunner>().Running;
    }

    private async Task<List<string>> GroupsAsync(CancellationToken ct)
        => [.. (await new ScanApi(_api).GetDuplicateGroupsAsync(Http.Get("scan/groups").FromClient(), ct)).Json().GetProperty("items").EnumerateArray()
            .SelectMany(g => g.GetProperty("members").EnumerateArray().Select(m => $"{Name(g.GetProperty("keeper"))} < {Name(m.GetProperty("photo"))}: {m.GetProperty("match").GetString()}"))];

    private static string? Name(JsonElement photo) => photo.GetProperty("fileName").GetString();

    [Test]
    public async Task The_Jpeg_Is_Deleted_With_All_Duplicates_The_Heic_Stays_And_Undo_Brings_The_Jpeg_Back(CancellationToken ct)
    {
        var heic = MediaSamples.Capture("7A1C-0001", Unedited);
        _analyzer.Heic.Add(heic);
        var original = Write("IMG_0001.HEIC", heic);
        var jpeg = Write(Path.Combine("Backup", "IMG_0001.JPG"), MediaSamples.Capture("7A1C-0001", Unedited, quality: 60));
        // The next frame of the burst, and the JPEG of an edit of the photo, which iOS names as the photo.
        var frame = Write(Path.Combine("Backup", "IMG_0002.JPG"), MediaSamples.Capture("7A1C-0002", Unedited, quality: 61));
        var edit = Write(Path.Combine("Edits", "IMG_0001.JPG"), MediaSamples.Capture("7A1C-0001", Edited, quality: 62));
        await ScanAsync(ct);
        await Assert.That(await GroupsAsync(ct)).Contains("IMG_0001.HEIC < IMG_0001.JPG: byDetails");

        var removed = (await new PhotosApi(_api).RemoveDuplicatesAsync(Http.Post("photos/bulk/remove-duplicates").FromClient(), ct)).Json();
        await Assert.That((File.Exists(original), File.Exists(jpeg))).IsEqualTo((true, false));
        await Assert.That(removed.GetProperty("stays").EnumerateArray().Select(p => p.GetString())).Contains(original);

        var batch = removed.GetProperty("batchId").GetString()!;
        await new OrganizeApi(_api).UndoAsync(Http.Post($"organize/undo/{batch}").FromClient(), batch, ct);
        await Assert.That(new[] { original, jpeg, frame, edit }.All(File.Exists)).IsTrue();
        await Assert.That(await GroupsAsync(ct)).Contains("IMG_0001.HEIC < IMG_0001.JPG: byDetails");
    }

    [Test]
    public async Task Neither_The_Next_Frame_Nor_The_Jpeg_Of_An_Edit_Goes_With_The_Heic(CancellationToken ct)
    {
        var heic = MediaSamples.Capture("7A1C-0001", Unedited);
        _analyzer.Heic.Add(heic);
        Write("IMG_0001.HEIC", heic);
        Write("IMG_0002.JPG", MediaSamples.Capture("7A1C-0002", Unedited, quality: 61));
        await ScanAsync(ct);
        await Assert.That(await GroupsAsync(ct)).IsEmpty();
        Write(Path.Combine("Edits", "IMG_0001.JPG"), MediaSamples.Capture("7A1C-0001", Edited, quality: 62));
        await ScanAsync(ct);
        // The two JPEGs look alike here; what matters is that neither is said to be made from the HEIC.
        await Assert.That((await GroupsAsync(ct)).Where(g => g.Contains("HEIC"))).IsEmpty();
    }

    [Test]
    public async Task A_Heic_That_May_Be_Damaged_Is_Never_Kept_In_Place_Of_Its_Jpeg(CancellationToken ct)
    {
        _analyzer.LooksThrough = false;
        var heic = MediaSamples.Capture("7A1C-0001", Unedited);
        _analyzer.Heic.Add(heic);
        Write("IMG_0001.HEIC", heic);
        Write("IMG_0001.JPG", MediaSamples.Capture("7A1C-0001", Unedited, quality: 80));
        await ScanAsync(ct);
        await Assert.That(await GroupsAsync(ct)).IsEmpty();
        // It is still known by its bytes.
        Write(Path.Combine("Backup", "IMG_0001.HEIC"), heic);
        await ScanAsync(ct);
        await Assert.That((await GroupsAsync(ct)).Single()).EndsWith(": identical");
    }

    [Test]
    public async Task An_Hdr_Photo_That_Waits_Is_Not_Matched_With_Its_Ordinary_Copy(CancellationToken ct)
    {
        _analyzer.IsHdr = true;
        var heic = MediaSamples.Capture("7A1C-0001", Unedited);
        _analyzer.Heic.Add(heic);
        Write("IMG_0001.HEIC", heic);
        Write("IMG_0001.JPG", MediaSamples.Capture("7A1C-0001", Unedited, quality: 80));
        await ScanAsync(ct);
        await Assert.That(await GroupsAsync(ct)).IsEmpty();
    }

    [Test]
    public async Task Once_It_Can_Be_Read_The_Next_Scan_Lets_The_Pixels_Decide(CancellationToken ct)
    {
        var heic = MediaSamples.Capture("7A1C-0001", Unedited);
        _analyzer.Heic.Add(heic);
        Write("IMG_0001.HEIC", heic);
        Write("IMG_0001.JPG", MediaSamples.Capture("7A1C-0001", Unedited, quality: 80));
        await ScanAsync(ct);
        await Assert.That(await GroupsAsync(ct)).IsEquivalentTo(["IMG_0001.HEIC < IMG_0001.JPG: byDetails"]);
        _analyzer.Heic.Clear();
        await ScanAsync(ct);
        await Assert.That((await GroupsAsync(ct)).Single()).EndsWith(": samePicture");
    }
}
