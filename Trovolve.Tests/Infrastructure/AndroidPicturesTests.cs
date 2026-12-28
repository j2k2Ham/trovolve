using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Tests.Infrastructure;

/// <summary>
/// Which way each picture is read on Android, and the name its record is given, with the phone's codec and Android's own
/// decoder stood in for.
/// </summary>
public class AndroidPicturesTests
{
    private const string Own = "Android, its own HEIF";

    /// <summary>Stands in for Android's own decoder: a picture of one pixel.</summary>
    /// <param name="refuses">Whether it can read nothing.</param>
    private sealed class StandInAndroid(bool refuses = false) : IPictureDecoder
    {
        /// <summary>The formats it was asked for.</summary>
        public List<PictureFormat> Asked { get; } = [];

        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["Android"];

        /// <inheritdoc />
        public (int Width, int Height)? SizeOf(byte[] picture, PictureFormat format) => (100, 50);

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
        {
            Asked.Add(format);
            if (refuses) throw new UnreadableImageException("Android's own words.");
            return Task.FromResult(new DecodedPicture(1, 1, [7, 7, 7]));
        }
    }

    // A phone's codec, eight bits in 4:2:0 alone, that fails so many times first.
    private static StandInHevc Codec(int fails = 0)
    {
        var asked = 0;
        return new((image, _) => asked++ < fails ? throw new FailedDecoderException("The codec stalled.") : StandInHevc.Even(image.Width, image.Height, 9, 128, 128)) { Only = HevcSamples.Usual };
    }

    private static readonly byte[] Heic = new TestHeif().Write();

    [Test]
    public async Task A_Heic_And_A_Jpeg_Are_Read_Under_One_Name_And_The_Heic_By_Trovolve(CancellationToken ct)
    {
        var android = new StandInAndroid();
        var decoder = new AndroidPictures(Codec(), android);
        var heic = await decoder.DecodeAsync(Heic, PictureFormat.Heic, ct);
        await Assert.That((heic.Width, heic.Rgb[0], heic.ReadBy)).IsEqualTo((6, (byte)9, (string?)null));
        await Assert.That(android.Asked).IsEmpty();
        var jpeg = await decoder.DecodeAsync([1], PictureFormat.Jpeg, ct);
        await Assert.That((jpeg.Rgb[0], jpeg.ReadBy)).IsEqualTo(((byte)7, (string?)null));
        await Assert.That((await decoder.DecodeAgainAsync([1], PictureFormat.Jpeg, ct)).ReadBy).IsNull();
        // Not a name a library may already hold, from when Android read HEIC itself.
        await Assert.That(decoder.Names).IsEquivalentTo(["Android, Trovolve's HEIC and colours", Own], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Heic_The_Reader_Leaves_Goes_To_Android_Under_A_Name_Of_Its_Own_And_Is_Matched_Only_As_An_Identical_File(CancellationToken ct)
    {
        // One made of other pictures, and those no phone's codec is offered.
        foreach (var heif in new[] { new TestHeif { Kind = "iden" }, new() { Coding = (1, 10, 10) }, new() { Coding = (2, 8, 8) }, new() { Coding = (3, 8, 8) } })
        {
            var codec = Codec();
            var read = await new AndroidPictures(codec, new StandInAndroid()).DecodeAsync(heif.Write(), PictureFormat.Heic, ct);
            await Assert.That((read.Rgb[0], read.ReadBy, read.MatchesByPixels, codec.Asked.Count)).IsEqualTo(((byte)7, Own, false, 0));
        }
    }

    [Test]
    public async Task A_Codec_That_Fails_Once_Is_Tried_Again_And_Only_One_That_Fails_Twice_Leaves_The_Photo_To_Android(CancellationToken ct)
    {
        var android = new StandInAndroid();
        var once = await new PictureAnalyzer(new AndroidPictures(Codec(fails: 1), android), secondTry: new HurriedClock(1000)).AnalyzeAsync(new MemoryStream(Heic), ct);
        await Assert.That((once.Width, once.ReadBy, once.Signature is null, android.Asked.Count)).IsEqualTo((6, "Android, Trovolve's HEIC and colours", false, 0));
        var twice = await new PictureAnalyzer(new AndroidPictures(Codec(fails: 2), android), secondTry: new HurriedClock(1000)).AnalyzeAsync(new MemoryStream(Heic), ct);
        await Assert.That((twice.Width, twice.ReadBy, twice.Signature is null, android.Asked.Count)).IsEqualTo((1, Own, true, 1));
        // Nor can Android read it: its own words are the last.
        var none = await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => new PictureAnalyzer(new AndroidPictures(Codec(fails: 2), new StandInAndroid(refuses: true)), secondTry: new HurriedClock(1000))
            .AnalyzeAsync(new MemoryStream(Heic), ct));
        await Assert.That(none!.Message).IsEqualTo("Android's own words.");
    }

    [Test]
    public async Task A_Damaged_Photo_And_An_Hdr_One_Are_Never_Left_To_Android(CancellationToken ct)
    {
        var android = new StandInAndroid();
        byte[] hdr = new TestHeif { Boxes = [TestHeif.Nclx(9, 16, 9)] }.Write(), wide = new TestHeif { Coding = (1, 10, 10), Boxes = [TestHeif.Nclx(9, 16, 9)] }.Write();
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => new AndroidPictures(Codec(), android).DecodeAgainAsync(Heic[..60], PictureFormat.Heic, ct));
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => new AndroidPictures(Codec(), android).DecodeAgainAsync(wide, PictureFormat.Heic, ct));
        await Assert.ThrowsExactlyAsync<FailedDecoderException>(() => new AndroidPictures(Codec(fails: 9), android).DecodeAgainAsync(hdr, PictureFormat.Heic, ct));
        await Assert.That(android.Asked).IsEmpty();
    }

    [Test]
    public async Task A_Heics_Size_Is_Told_By_Its_File_And_Anything_Elses_By_Android()
    {
        var decoder = new AndroidPictures(Codec(), new StandInAndroid());
        await Assert.That(decoder.SizeOf(Heic, PictureFormat.Heic)).IsEqualTo((6, 4));
        await Assert.That(decoder.SizeOf(new TestHeif { Kind = "iden" }.Write(), PictureFormat.Heic)).IsEqualTo((100, 50));
        await Assert.That(decoder.SizeOf([1], PictureFormat.Jpeg)).IsEqualTo((100, 50));
    }
}
