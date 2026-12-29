using Trovolve.Desktop.Imaging;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Tests.Infrastructure;

/// <summary>
/// Which way each picture is read on Windows, and the name its record is given, with Windows' two decoders stood in for:
/// so that a HEIC is only ever compared with a JPEG when both were read the same way.
/// </summary>
public class WindowsPictureDecoderTests
{
    /// <summary>Stands in for Windows Imaging Component: a picture of one pixel, under the name it is told.</summary>
    /// <param name="readBy">The name of the way it says it read the picture; null for its main one.</param>
    /// <param name="refuses">Whether it can read nothing, as where Windows lacks an extension.</param>
    private sealed class StandInWic(string? readBy = null, bool refuses = false) : IPictureDecoder
    {
        /// <summary>The formats it was asked for.</summary>
        public List<PictureFormat> Asked { get; } = [];

        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["WIC", "WIC's colours"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
        {
            Asked.Add(format);
            if (refuses) throw new UnreadableImageException("Windows' own words.");
            return Task.FromResult(new DecodedPicture(1, 1, [7, 7, 7]) { ReadBy = readBy, MatchesByPixels = readBy is null });
        }
    }

    [Test]
    public async Task A_Heic_And_A_Jpeg_Are_Read_Under_One_Name(CancellationToken ct)
    {
        var wic = new StandInWic();
        var decoder = new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), wic, new HurriedClock(1000));
        var heic = await decoder.DecodeAsync(new TestHeif().Write(), PictureFormat.Heic, ct);
        await Assert.That((heic.Width, heic.Rgb[0], heic.ReadBy, heic.MatchesByPixels)).IsEqualTo((6, (byte)9, (string?)null, true));
        await Assert.That(wic.Asked).IsEmpty();

        var jpeg = await decoder.DecodeAsync([1], PictureFormat.Jpeg, ct);
        await Assert.That((jpeg.Rgb[0], jpeg.ReadBy)).IsEqualTo(((byte)7, (string?)null));
        await Assert.That(wic.Asked).IsEquivalentTo([PictureFormat.Jpeg]);
        // Not a name a library may already hold, from when Windows read HEIC itself.
        await Assert.That(decoder.Names).IsEquivalentTo(["Windows, Trovolve's HEIC and colours", "Windows, its own HEIF", "WIC's colours"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Heic_The_Reader_Leaves_Goes_To_Windows_Under_A_Name_Of_Its_Own(CancellationToken ct)
    {
        var file = new TestHeif { Kind = "iden" }.Write();
        var read = await new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), new StandInWic(), new HurriedClock(1000)).DecodeAsync(file, PictureFormat.Heic, ct);
        await Assert.That((read.Rgb[0], read.ReadBy, read.MatchesByPixels)).IsEqualTo(((byte)7, "Windows, its own HEIF", true));
        // Unless Windows had to convert its colours too, which is never to be compared.
        read = await new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), new StandInWic("WIC's colours"), new HurriedClock(1000)).DecodeAsync(file, PictureFormat.Heic, ct);
        await Assert.That((read.ReadBy, read.MatchesByPixels)).IsEqualTo(("WIC's colours", false));
    }

    [Test]
    public async Task An_Hdr_Photo_Is_Never_Left_To_Windows_Which_Would_Make_Its_Own_Of_It(CancellationToken ct)
    {
        var wic = new StandInWic();
        var decoder = new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), wic, new HurriedClock(1000));
        foreach (var kind in new[] { "grid", "hvc1" })
            await Assert.That((await decoder.DecodeAsync(Hdr(kind), PictureFormat.Heic, ct)).ReadBy).IsNull();
        var refused = await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => decoder.DecodeAsync(Hdr("iden"), PictureFormat.Heic, ct));
        await Assert.That(refused!.Message).IsEqualTo(HeifReader.HdrIsNotRead);
        await Assert.That(wic.Asked).IsEmpty();

        static byte[] Hdr(string kind) => new TestHeif { Kind = kind, Boxes = [TestHeif.Nclx(9, 16, 9)] }.Write();
    }

    [Test]
    public async Task A_Photo_Is_Measured_As_Hdr_By_Its_Light_And_Not_Its_Bits(CancellationToken ct)
    {
        var analyzer = new PictureAnalyzer(new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), new StandInWic(), new HurriedClock(1000)));
        await Assert.That((await analyzer.AnalyzeAsync(new MemoryStream(new TestHeif { Boxes = [TestHeif.Nclx(9, 18, 9)] }.Write()), ct)).IsHdr).IsTrue();
        await Assert.That((await analyzer.AnalyzeAsync(new MemoryStream(new TestHeif { Coding = (1, 10, 10), Boxes = [TestHeif.Nclx(9, 1, 9)] }.Write()), ct)).IsHdr).IsFalse();
    }

    [Test]
    public async Task A_Heic_Only_Windows_Reads_Is_Measured_Whatever_Trovolve_Makes_Of_Its_File(CancellationToken ct)
    {
        // Pictures that follow one another, with no photo among them that Trovolve finds.
        byte[] film = [.. TestHeif.Box("ftyp", "heic"u8.ToArray()), .. TestHeif.Box("moov", [1])];
        var analyzer = new PictureAnalyzer(new WindowsPictureDecoder(StandInHevc.Of(9, 128, 128), new StandInWic("Windows, its own HEIF"), new HurriedClock(1000)));
        var read = await analyzer.AnalyzeAsync(new MemoryStream(film), ct);
        await Assert.That((read.ReadBy, read.IsHdr)).IsEqualTo(("Windows, its own HEIF", false));
    }

    [Test]
    public async Task A_Heic_That_Is_Damaged_Or_That_Windows_Cannot_Decode_Is_Unreadable_And_Not_Tried_Another_Way(CancellationToken ct)
    {
        var wic = new StandInWic();
        var missing = new StandInHevc((_, _) => throw new UnreadableImageException("Install HEVC Video Extensions."));
        var decoder = new WindowsPictureDecoder(missing, wic, new HurriedClock(1000));
        var refused = await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => decoder.DecodeAsync(new TestHeif().Write(), PictureFormat.Heic, ct));
        await Assert.That(refused!.Message).IsEqualTo("Install HEVC Video Extensions.");
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => decoder.DecodeAsync(new TestHeif().Write()[..60], PictureFormat.Heic, ct));
        await Assert.That(wic.Asked).IsEmpty();
    }

    /// <summary>Windows Imaging Component, saying a picture could not be read as its reader does, so many times before it reads any.</summary>
    /// <param name="times">How many times.</param>
    /// <param name="how">What it says.</param>
    private sealed class FailingWic(int times, Func<Exception> how) : IPictureDecoder
    {
        /// <summary>How many times it was asked.</summary>
        public int Asked { get; private set; }

        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["WIC", "WIC's colours"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
            => ++Asked <= times ? Task.FromException<DecodedPicture>(how()) : Task.FromResult(new DecodedPicture(1, 1, [7, 7, 7]));
    }

    [Test]
    public async Task A_Heic_Windows_Own_Reader_Fails_On_Is_Tried_Once_More(CancellationToken ct)
    {
        // As GitHub's Windows 11 did now and then on the first HEIC it was given: "The data area passed to a system call is too small."
        var file = new TestHeif { Kind = "iden" }.Write();
        static Exception Fails() => new FailedDecoderException("Windows' own words.");
        var once = new FailingWic(1, Fails);
        var read = await Decoder(once).DecodeAsync(file, PictureFormat.Heic, ct);
        await Assert.That((read.ReadBy, once.Asked)).IsEqualTo(("Windows, its own HEIF", 2));

        var twice = new FailingWic(2, Fails);
        await Assert.ThrowsExactlyAsync<FailedDecoderException>(() => Decoder(twice).DecodeAsync(file, PictureFormat.Heic, ct));
        await Assert.That(twice.Asked).IsEqualTo(2);

        // Nothing is gained by asking again for a file that is damaged, or where an extension is missing.
        var certain = new FailingWic(1, () => new UnreadableImageException("Install HEIF Image Extensions."));
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => Decoder(certain).DecodeAsync(file, PictureFormat.Heic, ct));
        await Assert.That(certain.Asked).IsEqualTo(1);

        static WindowsPictureDecoder Decoder(IPictureDecoder wic) => new(StandInHevc.Of(9, 128, 128), wic, new HurriedClock(1000));
    }

    [Test]
    public async Task A_Photo_Waits_For_Trovolve_To_Be_Opened_Again_Only_Once_Windows_Hevc_Decoder_Has_Twice_Not_Started(CancellationToken ct)
    {
        int asked = 0, fails = 1;
        var hevc = new StandInHevc((image, _) => ++asked <= fails
            ? throw new WaitingPictureException(SystemPart.TrovolveOpenedAgain) : StandInHevc.Even(image.Width, image.Height, 9, 128, 128));
        var file = new TestHeif { Kind = "hvc1" }.Write();
        await Assert.That((await Decoder().DecodeAsync(file, PictureFormat.Heic, ct)).Rgb[0]).IsEqualTo((byte)9);
        await Assert.That(asked).IsEqualTo(2);

        // One that never starts is not waited for with each of thousands of photos.
        (asked, fails) = (0, int.MaxValue);
        var decoder = Decoder();
        for (var photo = 0; photo < 3; photo++)
            await Assert.ThrowsExactlyAsync<WaitingPictureException>(() => decoder.DecodeAsync(file, PictureFormat.Heic, ct));
        await Assert.That(asked).IsEqualTo(4);

        // Nor is one that is not there.
        hevc.Missing = SystemPart.HevcVideoExtensions;
        await Assert.ThrowsExactlyAsync<WaitingPictureException>(() => Decoder().DecodeAsync(file, PictureFormat.Heic, ct));
        await Assert.That(asked).IsEqualTo(4);

        WindowsPictureDecoder Decoder() => new(hevc, new StandInWic(), new HurriedClock(1000));
    }

    [Test]
    public async Task What_Windows_Lacks_For_A_Heic_Is_What_Its_Hevc_Decoder_Lacks(CancellationToken ct)
    {
        var hevc = StandInHevc.Of(9, 128, 128);
        var decoder = new WindowsPictureDecoder(hevc, new StandInWic(), new HurriedClock(1000));
        await Assert.That((decoder.Missing, new PictureAnalyzer(decoder).Missing)).IsEqualTo(((SystemPart?)null, (SystemPart?)null));
        hevc.Missing = SystemPart.MediaFeaturePack;
        await Assert.That((decoder.Missing, new PictureAnalyzer(decoder).Missing)).IsEqualTo(((SystemPart?)SystemPart.MediaFeaturePack, (SystemPart?)SystemPart.MediaFeaturePack));
    }

    [Test]
    public async Task A_Heic_Left_To_Windows_Waits_Too_Where_Windows_Has_No_Hevc_Decoder(CancellationToken ct)
    {
        var file = new TestHeif { Kind = "iden" }.Write();
        var hevc = StandInHevc.Of(9, 128, 128);
        var decoder = new WindowsPictureDecoder(hevc, new StandInWic(refuses: true), new HurriedClock(1000));
        // With one, it is Windows' to say what is wrong.
        var refused = await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => decoder.DecodeAsync(file, PictureFormat.Heic, ct));
        await Assert.That(refused!.Message).IsEqualTo("Windows' own words.");

        hevc.Missing = SystemPart.HevcVideoExtensions;
        var waits = await Assert.ThrowsExactlyAsync<WaitingPictureException>(() => decoder.DecodeAsync(file, PictureFormat.Heic, ct));
        await Assert.That(waits!.InnerException).IsTypeOf<UnreadableImageException>();
        await Assert.That(waits.IsLookedThrough).IsFalse();
        // Anything but a HEIC never waits for it, nor one Windows reads after all.
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => decoder.DecodeAsync([1], PictureFormat.WebP, ct));
        await Assert.That((await new WindowsPictureDecoder(hevc, new StandInWic(), new HurriedClock(1000)).DecodeAsync(file, PictureFormat.Heic, ct)).ReadBy).IsEqualTo("Windows, its own HEIF");
    }

    [Test]
    public async Task An_Extension_Installed_While_Trovolve_Runs_Is_Used_At_Once_Or_Once_It_Is_Opened_Again(CancellationToken ct)
    {
        // Installed before anything was asked of it, but after Trovolve started, it is new all the same.
        var late = false;
        var unasked = new HevcExtensions(() => true, () => false, () => late);
        late = true;
        await Assert.That(unasked.Missing()).IsEqualTo(SystemPart.TrovolveOpenedAgain);

        bool starts = false, listed = false, installed = false;
        var windows = new HevcExtensions(() => starts, () => listed, () => installed);
        await Assert.That(windows.Missing()).IsEqualTo(SystemPart.MediaFeaturePack);
        starts = true;
        await Assert.That(windows.Missing()).IsEqualTo(SystemPart.HevcVideoExtensions);
        installed = true;
        await Assert.That(windows.Missing()).IsEqualTo(SystemPart.TrovolveOpenedAgain);
        await Assert.That(new WaitingPictureException(SystemPart.TrovolveOpenedAgain).Message).StartsWith("Close Trovolve and open it again");
        listed = true;
        await Assert.That(windows.Missing()).IsNull();
    }

    [Test]
    public async Task An_Extension_That_Was_There_From_The_Start_And_Gives_No_Decoder_Is_Missing_However_Often_Trovolve_Is_Opened(CancellationToken ct)
    {
        var windows = new HevcExtensions(() => true, () => false, () => true);
        await Assert.That((windows.Missing(), windows.Missing())).IsEqualTo(((SystemPart?)SystemPart.HevcVideoExtensions, (SystemPart?)SystemPart.HevcVideoExtensions));
    }

    [Test]
    public async Task What_Is_Missing_Is_Looked_For_Again_Every_Second_Until_It_Is_There(CancellationToken ct)
    {
        var clock = new TestClock();
        var looked = 0;
        SystemPart? now = SystemPart.HevcVideoExtensions;
        var check = new MissingPart(() => { looked++; return now; }, clock);
        // Asked for each of thousands of photos, the system is not.
        await Assert.That((check.Now, check.Now, looked)).IsEqualTo(((SystemPart?)SystemPart.HevcVideoExtensions, (SystemPart?)SystemPart.HevcVideoExtensions, 1));
        now = null;
        clock.Now += MissingPart.LooksEvery;
        await Assert.That((check.Now, looked)).IsEqualTo(((SystemPart?)null, 2));
        // Once it is there it is never looked for again.
        now = SystemPart.HevcVideoExtensions;
        clock.Now += TimeSpan.FromDays(1);
        await Assert.That((check.Now, looked)).IsEqualTo(((SystemPart?)null, 2));
    }
}
