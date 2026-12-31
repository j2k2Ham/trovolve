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
    private const string Own = "Android's own HEIF";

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

    // A phone whose maker's codec reads ten bits and wide photos, as most do, beside Android's own; its clock stands still.
    private static (AndroidPictures Pictures, StandInCodecs Codecs, StandInAndroid Android) Phone(bool tenBits)
    {
        var clock = new CodecClock();
        var codecs = new StandInCodecs(clock) { Listed = [StandInCodecs.Hardware with { TakesTenBits = tenBits, Lists = StandInCodecs.UpTo(8192, 8192) }, StandInCodecs.Software with { Lists = StandInCodecs.UpTo(4, 4) }] };
        codecs.Answers = place => new(place, StandInHevc.Of(9, 128, 128).Decode([codecs.Runs[^1].First], CancellationToken.None).Single(), IsLast: false);
        var android = new StandInAndroid();
        return (new AndroidPictures(new CodecHevcDecoder(codecs, clock), android), codecs, android);
    }

    [Test]
    public async Task A_Heic_Says_How_Large_The_Pieces_It_Is_Decoded_In_Are()
    {
        IPictureDecoder pictures = new AndroidPictures(Codec(), new StandInAndroid());
        // As an iPhone and other phones save 24 megapixels, in tiles, and as some programs do, in one piece.
        byte[] tiles = new TestHeif { Size = (5712, 4284), Tile = (512, 512), Grid = (12, 9) }.Write(), whole = new TestHeif { Kind = "hvc1", Size = (5712, 4284) }.Write();
        await Assert.That((pictures.LargestPiece(tiles, PictureFormat.Heic), pictures.LargestPiece(whole, PictureFormat.Heic))).IsEqualTo((512L * 512, 5712L * 4284));
        // A damaged one and another format say nothing, nor does a decoder that keeps no more than the picture.
        await Assert.That((pictures.LargestPiece(whole[..60], PictureFormat.Heic), pictures.LargestPiece(whole, PictureFormat.Jpeg))).IsEqualTo((0L, 0L));
        await Assert.That(((IPictureDecoder)new StandInAndroid()).LargestPiece(whole, PictureFormat.Heic)).IsEqualTo(0);
    }

    [Test]
    public async Task What_The_Makers_Codec_Decodes_Is_Read_Under_The_Readers_Own_Name(CancellationToken ct)
    {
        var (pictures, codecs, android) = Phone(tenBits: true);
        // In tiles by Android's own; larger, in ten bits and in HDR by the maker's.
        TestHeif tiles = new(), wide = new() { Kind = "hvc1" }, ten = new() { Coding = (1, 10, 10) }, hdr = new() { Coding = (1, 10, 10), Boxes = [TestHeif.Nclx(9, 16, 9)] };
        foreach (var heif in new[] { tiles, wide, ten, hdr })
        {
            var read = await new PictureAnalyzer(pictures).AnalyzeAsync(new MemoryStream(heif.Write()), ct);
            await Assert.That((read.ReadBy, read.Signature is null, read.IsHdr)).IsEqualTo((pictures.Names[0], false, heif == hdr));
        }
        await Assert.That(codecs.Runs.Select(r => (r.Codec.Name, r.First.Samples.Bits))).IsEquivalentTo([("software", 8), ("hardware", 8), ("hardware", 10), ("hardware", 10)], CollectionOrdering.Matching);
        await Assert.That(android.Asked).IsEmpty();
    }

    [Test]
    public async Task On_A_Phone_With_No_Codec_For_Ten_Bits_Android_Is_Asked_But_Never_For_An_Hdr_Photo(CancellationToken ct)
    {
        var (pictures, codecs, android) = Phone(tenBits: false);
        var read = await pictures.DecodeAsync(new TestHeif { Coding = (1, 10, 10) }.Write(), PictureFormat.Heic, ct);
        await Assert.That((read.ReadBy, read.MatchesByPixels, android.Asked.Count)).IsEqualTo((Own, false, 1));
        var hdr = new TestHeif { Coding = (1, 10, 10), Boxes = [TestHeif.Nclx(9, 18, 9)] }.Write();
        foreach (var decode in new[] { pictures.DecodeAsync, (Func<byte[], PictureFormat, CancellationToken, Task<DecodedPicture>>)pictures.DecodeAgainAsync })
            await Assert.That(async () => await decode(hdr, PictureFormat.Heic, ct)).ThrowsExactly<UnreadableImageException>().WithMessage(HeifReader.HdrIsNotRead);
        await Assert.That((android.Asked.Count, codecs.Runs.Count)).IsEqualTo((1, 0));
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
