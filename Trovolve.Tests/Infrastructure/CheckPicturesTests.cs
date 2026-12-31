using Trovolve.Domain.Imaging;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;
using Trovolve.Tests.LastingCheck;

namespace Trovolve.Tests.Infrastructure;

/// <summary>The pictures every program carries to notice a decoder that has changed, and the way a phone's hardware reads ten bits held to one of them.</summary>
public class CheckPicturesTests
{
    private static readonly HevcSamples TenBits = new(ChromaSampling.TwoByTwo, 10);

    [Test]
    public async Task They_Are_A_Heic_And_A_Jpeg_Of_One_Photo_Large_Enough_For_A_Hardware_Decoder(CancellationToken ct)
    {
        var read = new List<ImageAnalysis>();
        foreach (var picture in CheckPictures.All) read.Add(await MagickPictureDecoder.Analyzer.MeasureAsync(new MemoryStream(picture.Bytes), ct));
        // Under about a million pixels a Mac's hardware is not given a JPEG, and a change in it would not be seen.
        await Assert.That(read.Select(r => (r.Width, r.Height, r.Format))).IsEquivalentTo([(1280, 1792, "HEIC"), (1280, 1792, "JPEG")], CollectionOrdering.Matching);
        await Assert.That(PhotoMatcher.LumaDifference(read[0].Signature!, read[1].Signature!)).IsLessThan(PhotoMatcher.UnconfirmedSameDifference);
        await Assert.That(CheckPictures.All.Select(p => p.Key).Distinct().Count()).IsEqualTo(2);
    }

    [Test]
    [MethodDataSource(typeof(PictureDecodersTests), nameof(PictureDecodersTests.Decoders))]
    public async Task Each_Decoder_Reads_Them_The_Same_Each_Time_And_By_Its_Main_Way(DecoderCase decoder, CancellationToken ct)
    {
        var analyzer = decoder.Analyzer;
        // Windows without the HEVC extension, as GitHub's server, has only the JPEG to be known by.
        foreach (var picture in CheckPictures.All.Where(p => p.Name != "HEIC" || analyzer.Missing is null))
        {
            var read = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => analyzer.MeasureAsync(new MemoryStream(picture.Bytes), ct)));
            foreach (var one in read)
                await Assert.That((one.ReadBy, one.Signature!.SequenceEqual(read[0].Signature!))).IsEqualTo((decoder.Decoder.Names[0], true)).Because(picture.Name);
        }
    }

    [Test]
    public async Task What_The_Phones_Measured_Make_Of_The_One_In_Ten_Bits_Is_What_Any_Exact_Decoder_Does(CancellationToken ct)
    {
        Skip.Unless(OperatingSystem.IsMacOS(), "Only a Mac has the HEVC decoder this test uses.");
        if (!OperatingSystem.IsMacOS()) return;
        var route = new TenBitRoute(new MacHevcDecoder(), TimeProvider.System);
        await Assert.That(route.IsThere).IsTrue();
        await Assert.That(await route.ApartAsync(ct)).IsEqualTo(0);
    }

    [Test]
    [Explicit]
    public async Task Make_What_Is_Kept_Of_The_One_In_Ten_Bits_Again(CancellationToken ct)
    {
        if (!OperatingSystem.IsMacOS()) return;
        var picture = new HeifReader(new MacHevcDecoder()).Read(CheckPictures.TenBits, ct)!;
        var reading = await new PictureAnalyzer(new Reads(picture)).MeasureAsync(new MemoryStream(CheckPictures.TenBits), ct);
        await File.WriteAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "../../../../Trovolve.Infrastructure/Imaging/Check/check-10bit.reading"), reading.Signature!, ct);
    }

    /// <summary>A decoder that hands back one picture, whatever it is given.</summary>
    private sealed class Reads(DecodedPicture picture) : IPictureDecoder
    {
        /// <inheritdoc />
        public IReadOnlyList<string> Names => ["One"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] file, PictureFormat format, CancellationToken ct) => Task.FromResult(picture);
    }

    [Test]
    public async Task Ten_Bits_Can_Be_Kept_From_A_Phones_Hardware_And_Eight_Go_On(CancellationToken ct)
    {
        var codecs = StandInHevc.Of(512, 512, 512);
        var route = new TenBitRoute(codecs, TimeProvider.System);
        await Assert.That((route.IsThere, route.IsShut, route.Takes(TenBits, 4000, 3000), route.Takes(HevcSamples.Usual, 4000, 3000))).IsEqualTo((true, false, true, true));
        route.IsShut = true;
        await Assert.That((route.IsThere, route.IsShut, route.Takes(TenBits, 4000, 3000), route.Takes(HevcSamples.Usual, 4000, 3000))).IsEqualTo((true, true, false, true));
        // Grey all over, it is nothing like the picture; asked all the same while the way is shut, or it could never open again.
        await Assert.That(await route.ApartAsync(ct)).IsGreaterThan(NoticingLimit);
        await Assert.That((codecs.Asked.Count, codecs.Asked[0].Samples)).IsEqualTo((1, TenBits));

        codecs.Largest = (4096, 4096);
        await Assert.That(route.Takes(HevcSamples.Usual, 5000, 3000)).IsFalse();
        codecs.Missing = SystemPart.HevcVideoExtensions;
        await Assert.That(route.Missing).IsEqualTo(SystemPart.HevcVideoExtensions);
    }

    private const double NoticingLimit = Trovolve.Application.Scanning.Services.NoticingAnalyzer.Moved;

    [Test]
    public async Task A_Phone_Without_Such_Hardware_Says_So(CancellationToken ct)
    {
        var route = new TenBitRoute(new StandInHevc((_, _) => throw new FailedDecoderException("never asked")) { Only = HevcSamples.Usual }, new HurriedClock(1000));
        await Assert.That(route.IsThere).IsFalse();
        await Assert.ThrowsExactlyAsync<UnreadableImageException>(() => route.ApartAsync(ct));
    }

    [Test]
    public async Task Where_Ten_Bits_Are_Kept_From_The_Hardware_Android_Is_Asked_But_Never_For_An_Hdr_Photo(CancellationToken ct)
    {
        var route = new TenBitRoute(StandInHevc.Of(512, 512, 512), TimeProvider.System) { IsShut = true };
        var pictures = new AndroidPictures(route, new Reads(new DecodedPicture(1, 1, [7, 7, 7])));
        // An iPhone's photo is read by the phone's codecs as ever.
        await Assert.That((await pictures.DecodeAsync(new TestHeif().Write(), PictureFormat.Heic, ct)).ReadBy).IsNull();
        var read = await pictures.DecodeAsync(new TestHeif { Coding = (1, 10, 10) }.Write(), PictureFormat.Heic, ct);
        await Assert.That((read.ReadBy, read.MatchesByPixels)).IsEqualTo((pictures.Names[1], false));
        await Assert.That(async () => await pictures.DecodeAsync(new TestHeif { Coding = (1, 10, 10), Boxes = [TestHeif.Nclx(9, 16, 9)] }.Write(), PictureFormat.Heic, ct))
            .ThrowsExactly<UnreadableImageException>().WithMessage(HeifReader.HdrIsNotRead);
    }
}
