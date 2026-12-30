using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Tests.Infrastructure;

/// <summary>
/// Which pictures a phone has no way to read are said to wait, and why, and which are damaged all the same. The phone's codec
/// and its own decoder are stood in for.
/// </summary>
public class PicturesThatWaitTests
{
    /// <summary>Stands in for a phone's own decoder, which reads a picture of one pixel or nothing at all.</summary>
    /// <param name="reads">Whether it reads anything.</param>
    private sealed class OwnDecoder(bool reads) : IPictureDecoder
    {
        /// <summary>The formats it was asked for, each time.</summary>
        public List<PictureFormat> Asked { get; } = [];

        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["Own"];

        /// <inheritdoc />
        public (int Width, int Height)? SizeOf(byte[] picture, PictureFormat format) => (100, 50);

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
        {
            Asked.Add(format);
            return reads ? Task.FromResult(new DecodedPicture(1, 1, [7, 7, 7])) : throw new UnreadableImageException("The phone's own words.");
        }
    }

    // Eight bits in 4:2:0 alone, as Android's own codec takes; one that fails gives up on every photo.
    private static StandInHevc Codec(bool fails = false)
        => new((image, _) => fails ? throw new FailedDecoderException("The codec stalled.") : StandInHevc.Even(image.Width, image.Height, 9, 128, 128)) { Only = HevcSamples.Usual };

    private static PictureAnalyzer Android(OwnDecoder own, bool codecFails = false, DecodingRoom? room = null)
        => new(new AndroidPictures(Codec(codecFails), own), room: room, secondTry: new HurriedClock(1000), waits: PicturesThatWait.OnAndroid);

    private static PictureAnalyzer IPhone(OwnDecoder own) => new(own, waits: PicturesThatWait.OnAnIPhone);

    private static readonly byte[] Tiff = [0x49, 0x49, 0x2A, 0x00, 8, 0, 0, 0, 0, 0, 0, 0];

    private static readonly byte[] Hdr = new TestHeif { Coding = (1, 10, 10), Boxes = [TestHeif.Nclx(9, 16, 9)] }.Write();

    private static byte[] Camera((int Chroma, int Luma, int Colour) coding) => new TestHeif { Coding = coding }.Write();

    // Why a picture waits; null for one said to be unreadable.
    private static async Task<(WaitingReason? Why, bool IsHdr, bool IsLookedThrough, string Said)> WhyAsync(PictureAnalyzer pictures, byte[] picture, CancellationToken ct)
    {
        var refused = await Assert.ThrowsAsync<UnreadableImageException>(() => pictures.AnalyzeAsync(new MemoryStream(picture), ct));
        return refused is WaitingPictureException waits ? (waits.Reason, waits.IsHdr, waits.IsLookedThrough, waits.Message) : (null, false, false, refused!.Message);
    }

    [Test]
    public async Task On_Android_A_Tiff_Is_Offered_To_Android_And_Waits_Once_It_Is_Refused_Twice(CancellationToken ct)
    {
        var own = new OwnDecoder(reads: false);
        await Assert.That(await WhyAsync(Android(own), Tiff, ct)).IsEqualTo(((WaitingReason?)WaitingReason.Tiff, false, false, "The phone's own words."));
        await Assert.That(own.Asked).IsEquivalentTo([PictureFormat.Tiff, PictureFormat.Tiff], CollectionOrdering.Matching);
        // A maker's Android may read one, and then it is read.
        await Assert.That((await Android(new OwnDecoder(reads: true)).AnalyzeAsync(new MemoryStream(Tiff), ct)).Format).IsEqualTo("TIFF");
    }

    [Test]
    public async Task On_Android_A_Camera_Photo_Nothing_Reads_Waits(CancellationToken ct)
    {
        // Colours finer than a phone's, ten bits, and one made of other pictures, which nobody can look through.
        foreach (var heif in new[] { Camera((2, 8, 8)), Camera((1, 10, 10)), new TestHeif { Kind = "iden" }.Write() })
        {
            var own = new OwnDecoder(reads: false);
            await Assert.That(await WhyAsync(Android(own), heif, ct)).IsEqualTo(((WaitingReason?)WaitingReason.Camera, false, false, "The phone's own words."));
            await Assert.That(own.Asked.Count).IsEqualTo(2);
        }
        // One the phone's codec fails on twice, and Android then refuses too, as one wider than either takes.
        await Assert.That((await WhyAsync(Android(new OwnDecoder(reads: false), codecFails: true), Camera((1, 8, 8)), ct)).Why).IsEqualTo(WaitingReason.Camera);
        // One it does read is read.
        await Assert.That((await Android(new OwnDecoder(reads: true)).AnalyzeAsync(new MemoryStream(Camera((2, 8, 8))), ct)).Format).IsEqualTo("HEIC");
    }

    [Test]
    public async Task On_Android_An_Hdr_Photo_Nothing_Reads_Waits_As_One_And_Android_Is_Never_Asked(CancellationToken ct)
    {
        var own = new OwnDecoder(reads: true);
        await Assert.That(await WhyAsync(Android(own), Hdr, ct)).IsEqualTo(((WaitingReason?)WaitingReason.Hdr, true, false, HeifReader.HdrIsNotRead));
        // One of a kind the codec takes, and fails on twice.
        var taken = new TestHeif { Boxes = [TestHeif.Nclx(9, 18, 9)] }.Write();
        await Assert.That((await WhyAsync(Android(own, codecFails: true), taken, ct)).Why).IsEqualTo(WaitingReason.Hdr);
        await Assert.That(own.Asked).IsEmpty();
    }

    [Test]
    public async Task A_Damaged_Picture_Or_One_Of_Another_Format_Or_Too_Large_Is_Unreadable_As_Before(CancellationToken ct)
    {
        var own = new OwnDecoder(reads: false);
        // Cut short, and a tile that was never written, of kinds no phone reads.
        byte[] cut = Hdr[..60], unwritten = new TestHeif { Coding = (2, 8, 8), Coded = _ => [0] }.Write(), jpeg = MediaSamples.Picture();
        foreach (var damaged in new[] { cut, unwritten, jpeg })
        {
            await Assert.That((await WhyAsync(Android(own), damaged, ct)).Why).IsNull();
            await Assert.That((await WhyAsync(IPhone(own), damaged, ct)).Why).IsNull();
        }
        await Assert.That((await WhyAsync(Android(own, room: new DecodingRoom(1000)), Tiff, ct)).Why).IsNull();
    }

    [Test]
    public async Task On_An_IPhone_Only_A_Photo_Saved_Unlike_A_Phones_Own_Waits(CancellationToken ct)
    {
        var own = new OwnDecoder(reads: false);
        await Assert.That(await WhyAsync(IPhone(own), Camera((2, 8, 8)), ct)).IsEqualTo(((WaitingReason?)WaitingReason.Camera, false, false, "The phone's own words."));
        await Assert.That((await WhyAsync(IPhone(own), new TestHeif { Kind = "iden" }.Write(), ct)).Why).IsEqualTo(WaitingReason.Camera);
        await Assert.That((await WhyAsync(IPhone(own), Hdr, ct)).Why).IsEqualTo(WaitingReason.Hdr);
        // iOS reads every photo saved as a phone saves one, and TIFF: one of those it refuses is damaged.
        await Assert.That((await WhyAsync(IPhone(own), Camera((1, 8, 8)), ct)).Why).IsNull();
        await Assert.That((await WhyAsync(IPhone(own), Tiff, ct)).Why).IsNull();
    }
}
