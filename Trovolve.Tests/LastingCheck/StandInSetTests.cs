using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using Trovolve.Domain.Imaging;

namespace Trovolve.Tests.LastingCheck;

/// <summary>Fetching the stand-in set, and making its twins, with small archives made here: no network and no real set.</summary>
public class StandInSetTests
{
    /// <summary>Answers each download with what the test gives, and counts them.</summary>
    /// <param name="answer">The bytes for an address, or null for one that is not there.</param>
    private sealed class Publisher(Func<string, byte[]?> answer) : HttpMessageHandler
    {
        /// <summary>The addresses asked for.</summary>
        public List<string> Asked { get; } = [];

        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Asked.Add(request.RequestUri!.ToString());
            var bytes = answer(Asked[^1]);
            return Task.FromResult(bytes is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new HttpResponseMessage { Content = new ByteArrayContent(bytes) });
        }
    }

    private static byte[] Zip(params (string Name, byte[] Bytes)[] files)
    {
        var packed = new MemoryStream();
        using (var zip = new ZipArchive(packed, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, bytes) in files)
                using (var entry = zip.CreateEntry(name).Open()) entry.Write(bytes);
        return packed.ToArray();
    }

    private static StandInArchive Archive(string name, byte[] bytes) => new(name, Convert.ToHexStringLower(SHA256.HashData(bytes)));

    private static string NewFolder() => Path.Combine(Path.GetTempPath(), "trovolve-stand-in-" + Guid.NewGuid().ToString("N"));

    [Test]
    public async Task The_Set_Is_Downloaded_Once_And_Kept(CancellationToken ct)
    {
        var folder = NewFolder();
        var archive = Zip(("originals/IMG_1.JPG", [1, 2, 3]), ("originals/IMG_1.MOV", [4]), ("SHA256SUMS", [5]));
        var publisher = new Publisher(_ => archive);
        using var http = new HttpClient(publisher);
        try
        {
            for (var run = 0; run < 2; run++)
            {
                var set = new StandInSet(folder, http, [Archive("one.zip", archive)]);
                await set.FetchAsync(ct);
                await Assert.That(set.Files).IsEquivalentTo(["originals/IMG_1.JPG"]);
                await Assert.That(await set.ReadAsync("originals/IMG_1.JPG", ct)).IsEquivalentTo(new byte[] { 1, 2, 3 }, CollectionOrdering.Matching);
            }
            await Assert.That(publisher.Asked).IsEquivalentTo([StandInSet.Address + "one.zip"]);
        }
        finally { TestFiles.Remove(new DirectoryInfo(folder)); }
    }

    [Test]
    public async Task A_Download_That_Is_Not_There_Says_Which_And_Why(CancellationToken ct)
    {
        var folder = NewFolder();
        using var http = new HttpClient(new Publisher(_ => null));
        try
        {
            var failed = await Assert.ThrowsExactlyAsync<IOException>(() => new StandInSet(folder, http, [Archive("one.zip", [])]).FetchAsync(ct));
            await Assert.That(failed!.Message).Contains("one.zip could not be downloaded").And.Contains("404");
        }
        finally { TestFiles.Remove(new DirectoryInfo(folder)); }
    }

    [Test]
    public async Task A_Download_That_Never_Answers_Says_Which(CancellationToken ct)
    {
        var folder = NewFolder();
        using var http = new HttpClient(new Publisher(_ => throw new TaskCanceledException("The request timed out.")));
        try
        {
            var failed = await Assert.ThrowsExactlyAsync<IOException>(() => new StandInSet(folder, http, [Archive("one.zip", [])]).FetchAsync(ct));
            await Assert.That(failed!.Message).Contains("one.zip could not be downloaded");
        }
        finally { TestFiles.Remove(new DirectoryInfo(folder)); }
    }

    [Test]
    public async Task A_Download_With_Another_Checksum_Is_Refused_And_Not_Kept(CancellationToken ct)
    {
        var folder = NewFolder();
        using var http = new HttpClient(new Publisher(_ => [1, 2, 3]));
        try
        {
            var refused = await Assert.ThrowsExactlyAsync<IOException>(() => new StandInSet(folder, http, [Archive("one.zip", [9])]).FetchAsync(ct));
            await Assert.That(refused!.Message).Contains("one.zip").And.Contains("is not the stand-in set's");
            await Assert.That(Directory.GetFiles(folder)).IsEmpty();
        }
        finally { TestFiles.Remove(new DirectoryInfo(folder)); }
    }

    [Test]
    public async Task A_Kept_Archive_That_Was_Changed_Is_Refused_And_Left_Where_It_Is(CancellationToken ct)
    {
        var folder = NewFolder();
        Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(Path.Combine(folder, "one.zip"), [1, 2, 3], ct);
        var publisher = new Publisher(_ => [9]);
        using var http = new HttpClient(publisher);
        try
        {
            var refused = await Assert.ThrowsExactlyAsync<IOException>(() => new StandInSet(folder, http, [Archive("one.zip", [9])]).FetchAsync(ct));
            await Assert.That(refused!.Message).Contains("Delete it");
            await Assert.That(publisher.Asked).IsEmpty();
            await Assert.That(File.Exists(Path.Combine(folder, "one.zip"))).IsTrue();
        }
        finally { TestFiles.Remove(new DirectoryInfo(folder)); }
    }

    [Test]
    public async Task A_Picture_Somebody_Else_Gives_Away_Is_Fetched_From_Them(CancellationToken ct)
    {
        var folder = NewFolder();
        var theirs = Zip(("holiday.heic", [7, 8]), ("another.heic", [9]));
        var publisher = new Publisher(_ => theirs);
        using var http = new HttpClient(publisher);
        try
        {
            for (var run = 0; run < 2; run++)
            {
                var set = new StandInSet(folder, http, [Archive("holiday.zip", theirs) with { Theirs = new("https://example.org/files/holiday.zip", "other/samples/holiday.heic") }]);
                await set.FetchAsync(ct);
                await Assert.That(set.Files).IsEquivalentTo(["other/samples/holiday.heic"]);
                await Assert.That(set.Gone).IsEmpty();
                await Assert.That(await set.ReadAsync("other/samples/holiday.heic", ct)).IsEquivalentTo(new byte[] { 7, 8 }, CollectionOrdering.Matching);
            }
            await Assert.That(publisher.Asked).IsEquivalentTo(["https://example.org/files/holiday.zip"]);
        }
        finally { TestFiles.Remove(new DirectoryInfo(folder)); }
    }

    [Test]
    // Taken down, or another file in its place.
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_Picture_Somebody_Else_Gave_Away_And_No_Longer_Does_Is_Noted_And_Left_Out(bool taken, CancellationToken ct)
    {
        var folder = NewFolder();
        var ours = Zip(("originals/IMG_1.JPG", [1]));
        using var http = new HttpClient(new Publisher(address => address.EndsWith("one.zip", StringComparison.Ordinal) ? ours : taken ? null : [1, 2, 3]));
        try
        {
            var set = new StandInSet(folder, http, [new StandInArchive("holiday.zip", "00") { Theirs = new("https://example.org/files/holiday.zip", "other/samples/holiday.heic") }, Archive("one.zip", ours)]);
            await set.FetchAsync(ct);
            await Assert.That(set.Files).IsEquivalentTo(["originals/IMG_1.JPG"]);
            await Assert.That(set.Gone.Keys).IsEquivalentTo(["other/samples/holiday.heic"]);
            await Assert.That(set.Gone["other/samples/holiday.heic"]).Contains("https://example.org/files/holiday.zip");
        }
        finally { TestFiles.Remove(new DirectoryInfo(folder)); }
    }

    [Test]
    public async Task A_Picture_In_Two_Archives_Is_One_Picture(CancellationToken ct)
    {
        var folder = NewFolder();
        byte[] one = Zip(("originals/IMG_1.JPG", [1])), two = Zip(("originals/IMG_1.JPG", [1]), ("other/cameras/IMG_1.g420s.heic", [2]));
        using var http = new HttpClient(new Publisher(address => address.EndsWith("one.zip", StringComparison.Ordinal) ? one : two));
        try
        {
            var set = new StandInSet(folder, http, [Archive("one.zip", one), Archive("two.zip", two)]);
            await set.FetchAsync(ct);
            await Assert.That(set.Files).IsEquivalentTo(["originals/IMG_1.JPG", "other/cameras/IMG_1.g420s.heic"]);
        }
        finally { TestFiles.Remove(new DirectoryInfo(folder)); }
    }

    private static readonly byte[] Profile = [.. "a colour profile, longer than the nclx box that takes its place"u8];
    private static readonly byte[] Coded = [.. "the coded picture"u8];

    // A HEIC with nothing in it but what its colour is found by: the primary item, its profile, and where its bytes are.
    private static byte[] Heic()
    {
        static byte[] Box(string type, params byte[][] holds)
        {
            var box = new byte[8 + holds.Sum(h => h.Length)];
            BinaryPrimitives.WriteInt32BigEndian(box, box.Length);
            System.Text.Encoding.ASCII.GetBytes(type, box.AsSpan(4));
            holds.SelectMany(h => h).ToArray().CopyTo(box, 8);
            return box;
        }
        byte[] Meta(int place) => Box("meta", [0, 0, 0, 0],
            Box("pitm", [0, 0, 0, 0, 0, 7]),
            Box("iinf", new byte[6]),
            Box("iprp",
                // Another picture's profile comes first, and is not the primary's.
                Box("ipco", Box("colr", [.. "prof"u8], [.. "another's"u8]), Box("colr", [.. "prof"u8], Profile)),
                Box("ipma", [0, 0, 0, 0, 0, 0, 0, 2, 0, 3, 1, 1, 0, 7, 1, 0x82])),
            // After the box that shrinks, as an iPhone writes it. Four-byte offsets and lengths, no base; one item, the
            // seventh, in one piece.
            Box("iloc", [0, 0, 0, 0, 0x44, 0, 0, 1, 0, 7, 0, 0, 0, 1, 0, 0, (byte)(place >> 8), (byte)place, 0, 0, 0, (byte)Coded.Length]));
        var start = Box("ftyp", [.. "heic"u8], [0, 0, 0, 0]);
        return [.. start, .. Meta(start.Length + Meta(0).Length + 8), .. Box("mdat", Coded)];
    }

    [Test]
    public async Task A_Twin_Names_Its_Colours_In_Place_Of_The_Profile_And_Keeps_Its_Coded_Picture(CancellationToken ct)
    {
        var original = Heic();
        await Assert.That(HeifFile.Read(original).Colour.Profile!).IsEquivalentTo(Profile, CollectionOrdering.Matching);
        await Assert.That(HeifFile.Read(original).Colour.Primaries).IsEqualTo(2);

        var folder = NewFolder();
        var archive = Zip(("originals/IMG_1.HEIC", original));
        using var http = new HttpClient(new Publisher(_ => archive));
        try
        {
            var set = new StandInSet(folder, http, [Archive("one.zip", archive)]);
            await set.FetchAsync(ct);
            await Assert.That(set.Files).IsEquivalentTo(["originals/IMG_1.HEIC", "nclx/12-1-6/IMG_1.HEIC", "nclx/12-13-6/IMG_1.HEIC", "nclx/1-13-6/IMG_1.HEIC"]);
            foreach (var (twin, primaries) in new[] { ("12-1-6", HeifColour.DisplayP3), ("1-13-6", 1) })
            {
                var made = await set.ReadAsync($"nclx/{twin}/IMG_1.HEIC", ct);
                await Assert.That(HeifFile.Read(made).Colour.Primaries).IsEqualTo(primaries);
                await Assert.That(HeifFile.Read(made).Colour.Profile).IsNull();
                // Where the file says the coded picture is, it is.
                var iloc = made.AsSpan().IndexOf("iloc"u8) + 4;
                var place = BinaryPrimitives.ReadInt32BigEndian(made.AsSpan(iloc + 14));
                await Assert.That(made[place..(place + Coded.Length)]).IsEquivalentTo(Coded, CollectionOrdering.Matching);
            }
        }
        finally { TestFiles.Remove(new DirectoryInfo(folder)); }
    }

    [Test]
    [Arguments("originals/IMG_3045.HEIC", "3045")]
    [Arguments("originals/IMG_E3045.HEIC", "E3045")]
    // The iPhone's JPEG of an edited photo is of the edit.
    [Arguments("iphone-jpeg/IMG_3045.JPEG", "E3045")]
    [Arguments("iphone-jpeg/IMG_3043.JPEG", "3043")]
    [Arguments("made/IMG_E3047.stripped.jpg", "E3047")]
    [Arguments("other/profiles/IMG_3044.adobe-8.tif", "3044")]
    [Arguments("nclx/12-1-6/IMG_E3045.HEIC", "E3045")]
    [Arguments("other/cameras/IMG_3043.g422s-t.heic", "3043")]
    [Arguments("other/samples/mpeg-C002.heic", "mpeg-C002")]
    // An HDR photo does not look as its ordinary one does, but its PQ and its HLG are of the same light.
    [Arguments("other/hdr/IMG_3045.pq.heic", "3045 HDR")]
    [Arguments("other/hdr/IMG_3045.hlg.heic", "3045 HDR")]
    [Arguments("other/cameras/IMG_3043.g422pq-t.heic", "3043 PQ")]
    [Arguments("other/cameras/IMG_3043.g420hlg-t.heic", "3043 HLG")]
    // The control's colours are other colours.
    [Arguments("nclx/1-13-6/IMG_3043.HEIC", null)]
    public async Task Each_File_Knows_The_Capture_It_Was_Saved_From(string file, string? capture)
        => await Assert.That(StandInSet.CaptureOf(file, new HashSet<string> { "originals/IMG_E3045.HEIC" })).IsEqualTo(capture);

    [Test]
    [Arguments("other/profiles/IMG_3049.lut.jpg", true)]
    [Arguments("other/profiles/IMG_3049.lut-perceptual.jpg", true)]
    [Arguments("other/sharing/IMG_3049.poppy-ios.jpg", true)]
    [Arguments("other/profiles/IMG_3049.prophoto.jpg", false)]
    [Arguments("originals/IMG_3049.HEIC", false)]
    public async Task The_Copies_In_A_Profile_Built_On_Tables_Are_Known(string file, bool tables)
        => await Assert.That(StandInSet.IsInTableProfile(file)).IsEqualTo(tables);

    [Test]
    [Arguments("other/hdr/IMG_3043.pq.heic", true)]
    [Arguments("other/hdr/IMG_3043.hlg.heic", true)]
    [Arguments("other/cameras/IMG_3043.g422pq-t.heic", true)]
    [Arguments("other/cameras/IMG_3043.g420hlg-t.heic", true)]
    [Arguments("other/cameras/IMG_3043.g422s-t.heic", false)]
    [Arguments("other/samples/samsung_hdr.heic", false)]
    public async Task The_Hdr_Files_Are_Known(string file, bool hdr) => await Assert.That(StandInSet.IsHdr(file)).IsEqualTo(hdr);

    [Test]
    public async Task What_A_Phones_App_Read_Is_Taken_In_With_Why_The_Rest_Was_Not()
    {
        var (readings, unread) = PhoneReadings.Of(
        [
            """{"File":"originals/IMG_1.HEIC","Unread":null,"Width":4,"Height":3,"Hash":18446744073709551615,"Signature":"AQID","Sharpness":1.5,"ReadBy":"ImageIO, chip family DA33D83D"}""",
            """{"File":"originals/IMG_2.HEIC","Unread":"The picture could not be decoded.","Width":0,"Height":0,"Hash":0,"Signature":null,"Sharpness":null,"ReadBy":null}""",
            """{"File":"originals/IMG_3.HEIC","Unread":null,"Width":4,"Height":3,"Hash":1,"Signature":null,"Sharpness":2,"ReadBy":"Another way"}""",
        ]);
        var read = readings["originals/IMG_1.HEIC"];
        await Assert.That((readings.Count, read.Width, read.Height, read.Hash, read.Sharpness, read.ReadBy)).IsEqualTo((1, 4, 3, ulong.MaxValue, 1.5, "ImageIO, chip family DA33D83D"));
        await Assert.That(read.Signature).IsEquivalentTo(new byte[] { 1, 2, 3 });
        await Assert.That(unread["originals/IMG_2.HEIC"]).IsEqualTo("The picture could not be decoded.");
        await Assert.That(unread["originals/IMG_3.HEIC"]).IsEqualTo("Read by Another way, and so matched only as an identical file.");
    }
}
