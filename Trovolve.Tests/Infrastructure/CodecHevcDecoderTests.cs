using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Tests.Infrastructure;

/// <summary>
/// A phone's own HEVC codec put to work on a HEIC's tiles: which one, what it is given, and what happens when it fails,
/// stalls or hands back something else. The codec and its clock are stood in for, so that nothing here waits.
/// </summary>
public class CodecHevcDecoderTests
{
    private readonly CodecClock _clock = new();
    private readonly StandInCodecs _codecs;
    private readonly CodecHevcDecoder _decoder;

    /// <summary>A phone with a software codec and its maker's.</summary>
    public CodecHevcDecoderTests()
    {
        _codecs = new StandInCodecs(_clock);
        _decoder = new CodecHevcDecoder(_codecs, _clock);
    }

    private static HevcImage Tile(int tile, byte told = 9) => new([0, 0, 0, 1, told], [0, 0, 0, 1, (byte)tile], 4, 2, HevcSamples.Usual);

    private static List<HevcImage> Tiles(int count) => [.. Enumerable.Range(0, count).Select(t => Tile(t))];

    [Test]
    [Arguments(1)]
    [Arguments(3)]
    [Arguments(12)]
    public async Task Every_Tile_Is_Handed_Back_In_Order_However_Many_The_Codec_Keeps_Back(int count, CancellationToken ct)
    {
        var pictures = _decoder.Decode(Tiles(count), ct).ToList();
        await Assert.That(pictures.Select(p => (int)p.Luma[0])).IsEquivalentTo(Enumerable.Range(1, count), CollectionOrdering.Matching);
        var run = _codecs.Runs.Single();
        await Assert.That((run.LetGo, run.TouchedAfter, run.Given.Count)).IsEqualTo((1, false, count));
    }

    [Test]
    public async Task What_The_Codec_Is_Told_Comes_With_The_First_Tile_And_Again_Only_When_It_Changes(CancellationToken ct)
    {
        _ = _decoder.Decode([Tile(0), Tile(1), Tile(2, told: 7), Tile(3, told: 7), Tile(4)], ct).ToList();
        var run = _codecs.Runs.Single();
        await Assert.That(run.First.ParameterSets[^1]).IsEqualTo((byte)9);
        await Assert.That(run.Given.Select(Convert.ToHexString)).IsEquivalentTo(
            ["0000000100", "0000000101", "00000001070000000102", "0000000103", "00000001090000000104"], CollectionOrdering.Matching);
        // Room for the largest, with what it may have to be told.
        await Assert.That(run.Largest).IsEqualTo(10);
    }

    private static readonly HevcSamples TenBits = new(ChromaSampling.TwoByTwo, 10);

    // The name of the codec a picture of a kind and size goes to on a phone with these; null where it is offered to none.
    private async Task<string?> Chosen(IReadOnlyList<HevcCodec> listed, HevcSamples samples, int width, int height, CancellationToken ct)
    {
        var codecs = new StandInCodecs(_clock) { Listed = listed };
        var decoder = new CodecHevcDecoder(codecs, _clock);
        // Asked of a small one first, as a scan meets photos of every size: the choice is each photo's own.
        _ = decoder.Decode(Tiles(1), ct).ToList();
        codecs.Runs.Clear();
        if (!decoder.Takes(samples, width, height)) return null;
        // Which it is is known once it has started, so no photo of that size is made up here.
        codecs.Answers = _ => throw new FailedDecoderException("Started.");
        await Assert.That(() => decoder.Decode([new HevcImage([1], [2], width, height, samples)], ct).ToList()).ThrowsExactly<FailedDecoderException>().WithMessage("Started.");
        return codecs.Runs.Single().Codec.Name;
    }

    /// <summary>The HEVC decoders of a phone, by what it said of them (issue 161), but for those for protected films, which an app is not told of.</summary>
    /// <param name="Name">The phone.</param>
    /// <param name="Codecs">Its decoders, in its own order.</param>
    /// <param name="TenBit">The one its ten-bit photos go to; null for none.</param>
    /// <param name="Wide">The one its eight-bit photos of 5,712 pixels in one piece go to.</param>
    public sealed record Phone(string Name, HevcCodec[] Codecs, string? TenBit, string Wide)
    {
        /// <inheritdoc />
        public override string ToString() => Name;
    }

    /// <summary>The phones measured, and GitHub's emulators.</summary>
    public static IEnumerable<Func<Phone>> Phones()
    {
        const string android = "c2.android.hevc.decoder";
        yield return () => new("Galaxy S24, Qualcomm",
            [Maker("c2.qti.hevc.decoder", 8192), Maker("OMX.qcom.video.decoder.hevc", 8192, isAlias: true), Maker("c2.qti.hevc.decoder.low_latency", 8192), .. Androids(4096, 4096)], "c2.qti.hevc.decoder", "c2.qti.hevc.decoder");
        yield return () => new("Galaxy A35, Exynos", [Maker("c2.exynos.hevc.decoder", 8192), .. Androids(4096, 4096)], "c2.exynos.hevc.decoder", "c2.exynos.hevc.decoder");
        yield return () => new("Pixel 8a, Tensor", [Maker("c2.exynos.hevc.decoder", 7680), .. Androids(4096, 4096)], "c2.exynos.hevc.decoder", "c2.exynos.hevc.decoder");
        // Eight bits alone, and nothing wide: Android's own is given what it does not list either, and decodes it all the same.
        yield return () => new("Galaxy A16, MediaTek Helio G99",
            [Maker("c2.mtk.hevc.decoder", 2560, tenBits: false), Maker("OMX.MTK.VIDEO.DECODER.HEVC", 2560, tenBits: false, isAlias: true), .. Androids(1920, 1088)], null, android);
        yield return () => new("Android 14 emulator", [.. Androids(4096, 4096), Maker("c2.goldfish.hevc.decoder", 4096, tenBits: false)], null, android);
        yield return () => new("Android 11 emulator", [new("OMX.google.hevc.decoder", IsAlias: false) { IsSoftwareOnly = true, Lists = StandInCodecs.UpTo(2048, 2048) }], null, "OMX.google.hevc.decoder");

        static HevcCodec Maker(string name, int largest, bool tenBits = true, bool isAlias = false) => new(name, isAlias) { IsHardware = true, TakesTenBits = tenBits, Lists = StandInCodecs.UpTo(largest, largest) };

        static HevcCodec[] Androids(int widest, int highest)
            => [new(android, IsAlias: false) { IsSoftwareOnly = true, Lists = StandInCodecs.UpTo(widest, highest) }, new("OMX.google.hevc.decoder", IsAlias: true) { IsSoftwareOnly = true, Lists = StandInCodecs.UpTo(widest, highest) }];
    }

    [Test]
    [MethodDataSource(nameof(Phones))]
    public async Task Each_Photo_Goes_To_The_Codec_That_Reads_It_As_Every_Phone_Does(Phone phone, CancellationToken ct)
    {
        // An iPhone's tiles, always Android's own, so that every phone reads them alike.
        var own = phone.Codecs.First(c => c is { IsSoftwareOnly: true, IsAlias: false }).Name;
        await Assert.That(await Chosen(phone.Codecs, HevcSamples.Usual, 512, 512, ct)).IsEqualTo(own);
        await Assert.That(await Chosen(phone.Codecs, HevcSamples.Usual, 5712, 4284, ct)).IsEqualTo(phone.Wide);
        // Ten bits in tiles, and in one piece as cameras save them.
        await Assert.That(await Chosen(phone.Codecs, TenBits, 512, 512, ct)).IsEqualTo(phone.TenBit);
        await Assert.That(await Chosen(phone.Codecs, TenBits, 5712, 4284, ct)).IsEqualTo(phone.TenBit);
        // Wider than any lists: a phone has no way to read it in ten bits, and Android's own is tried in eight.
        await Assert.That(await Chosen(phone.Codecs, TenBits, 9000, 6000, ct)).IsNull();
        await Assert.That(await Chosen(phone.Codecs, HevcSamples.Usual, 9000, 6000, ct)).IsEqualTo(own);
        // No phone's codec reads finer colours, and some stall on them.
        foreach (var chroma in new[] { ChromaSampling.TwoAcross, ChromaSampling.EachPixel })
            foreach (var bits in new[] { 8, 10 })
                await Assert.That(await Chosen(phone.Codecs, new(chroma, bits), 512, 512, ct)).IsNull();
    }

    [Test]
    public async Task A_Codec_Is_Chosen_By_What_It_Says_Of_Itself_And_Not_By_Its_Name_Or_Place(CancellationToken ct)
    {
        HevcCodec alias = new("c2.android.hevc.decoder", IsAlias: true) { IsSoftwareOnly = true, TakesTenBits = true, Lists = StandInCodecs.UpTo(9000, 9000) },
            makersAlias = new("OMX.maker", IsAlias: true) { IsHardware = true, TakesTenBits = true, Lists = StandInCodecs.UpTo(9000, 9000) },
            // A maker's that works in software, in part: its ten bits were never measured.
            makersSoftware = new("maker's software", IsAlias: false) { TakesTenBits = true, Lists = StandInCodecs.UpTo(9000, 9000) };
        HevcCodec wide = StandInCodecs.Hardware with { Name = "wide", Lists = StandInCodecs.UpTo(8192, 4096) }, high = StandInCodecs.Hardware with { Name = "high", Lists = StandInCodecs.UpTo(4096, 8192) };

        await Assert.That(await Chosen([StandInCodecs.Hardware, alias, StandInCodecs.Software], HevcSamples.Usual, 512, 512, ct)).IsEqualTo("software");
        await Assert.That(await Chosen([alias, makersAlias, StandInCodecs.Hardware], HevcSamples.Usual, 512, 512, ct)).IsEqualTo("hardware");
        // With no software one, any there is, even for a photo larger than it lists.
        await Assert.That(await Chosen([alias, StandInCodecs.Hardware], HevcSamples.Usual, 8000, 6000, ct)).IsEqualTo("hardware");
        await Assert.That(await Chosen([alias, makersSoftware], HevcSamples.Usual, 512, 512, ct)).IsEqualTo("maker's software");
        // Both ways count, and only hardware takes the software one's place.
        await Assert.That(await Chosen([StandInCodecs.Software, makersSoftware, wide, high], HevcSamples.Usual, 6000, 3000, ct)).IsEqualTo("wide");
        await Assert.That(await Chosen([StandInCodecs.Software, makersSoftware, wide, high], HevcSamples.Usual, 3000, 6000, ct)).IsEqualTo("high");
        await Assert.That(await Chosen([StandInCodecs.Software, makersSoftware, wide, high], HevcSamples.Usual, 6000, 6000, ct)).IsEqualTo("software");
        // As a maker's may: 8,192 either way, and not both ways at once.
        var either = StandInCodecs.Hardware with { TakesTenBits = true, Lists = (width, height) => Math.Max(width, height) <= 8192 && Math.Min(width, height) <= 4320 };
        await Assert.That(await Chosen([StandInCodecs.Software, either], HevcSamples.Usual, 5712, 4284, ct)).IsEqualTo("hardware");
        await Assert.That(await Chosen([StandInCodecs.Software, either], HevcSamples.Usual, 8192, 6144, ct)).IsEqualTo("software");
        await Assert.That(await Chosen([StandInCodecs.Software, either], TenBits, 8192, 6144, ct)).IsNull();
        // Ten bits only to hardware that lists them, never to another name for it.
        await Assert.That(await Chosen([alias, makersAlias, makersSoftware, StandInCodecs.Hardware, StandInCodecs.Software], TenBits, 512, 512, ct)).IsNull();
        await Assert.That(await Chosen([makersAlias, wide with { TakesTenBits = true }, high with { TakesTenBits = true }], TenBits, 3000, 6000, ct)).IsEqualTo("high");
    }

    [Test]
    public async Task A_Phone_That_Lists_No_Codec_Yet_Has_Failed_And_Is_Asked_Again_The_Next_Time(CancellationToken ct)
    {
        // Every Android has one, so a photo is not given up for one not listed yet; one of a kind no phone reads is.
        _codecs.Listed = [new("alias", IsAlias: true) { IsSoftwareOnly = true }];
        await Assert.That((_decoder.Takes(HevcSamples.Usual, 512, 512), _decoder.Takes(TenBits, 512, 512), _decoder.Takes(new(ChromaSampling.TwoAcross, 10), 512, 512))).IsEqualTo((true, true, false));
        await Assert.That(() => _decoder.Decode(Tiles(1), ct).ToList()).ThrowsExactly<FailedDecoderException>();
        _codecs.Listed = [StandInCodecs.Software];
        await Assert.That(_decoder.Decode(Tiles(1), ct).Count()).IsEqualTo(1);
        await Assert.That(_decoder.Takes(TenBits, 512, 512)).IsFalse();
    }

    [Test]
    public async Task A_Codec_That_Hands_Back_Nothing_For_Ten_Seconds_Is_Let_Go_Of_Whole_And_Never_Touched_Again(CancellationToken ct)
    {
        // After two tiles; at once; and one that does not even take what it is given.
        _codecs.Answers = place => place < 2 ? new HevcCodecAnswer(place, StandInCodecs.Picture(Tile(0), place), false) : null;
        await StallsAsync(handedBack: 2);
        _codecs.Answers = _ => null;
        await StallsAsync(handedBack: 0);
        _codecs.TakesNone = true;
        await StallsAsync(handedBack: 0);
        // Nor does saying something, but no picture, over and over put it off.
        (_codecs.TakesNone, _codecs.Answers) = (false, _ => { _clock.Passed += TimeSpan.FromSeconds(1); return new HevcCodecAnswer(0, null, false); });
        _codecs.Holds = 1;
        await Assert.That(() => _decoder.Decode(Tiles(40), ct).ToList()).ThrowsExactly<FailedDecoderException>();

        async Task StallsAsync(int handedBack)
        {
            var from = _clock.Passed;
            var taken = 0;
            var failed = await Assert.That(() => { foreach (var _ in _decoder.Decode(Tiles(8), ct)) taken++; }).ThrowsExactly<FailedDecoderException>();
            await Assert.That(failed!.Message).Contains("10 seconds");
            await Assert.That(taken).IsEqualTo(handedBack);
            await Assert.That(_clock.Passed - from).IsBetween(CodecHevcDecoder.StalledAfter, CodecHevcDecoder.StalledAfter + TimeSpan.FromSeconds(1));
            await Assert.That((_codecs.Runs[^1].LetGo, _codecs.Runs[^1].TouchedAfter)).IsEqualTo((1, false));
        }
    }

    [Test]
    public async Task A_Slow_Codec_Is_Not_Taken_For_One_That_Stalled_Nor_A_Slow_Reader(CancellationToken ct)
    {
        // Nine seconds for each tile, and as long again before the next is asked for.
        _codecs.Slow = TimeSpan.FromSeconds(9);
        var taken = 0;
        foreach (var _ in _decoder.Decode(Tiles(5), ct))
        {
            _clock.Passed += TimeSpan.FromSeconds(9);
            taken++;
        }
        await Assert.That(taken).IsEqualTo(5);
    }

    [Test]
    public async Task A_Codec_That_Leaves_Tiles_Out_Or_Mixes_Them_Up_Has_Failed(CancellationToken ct)
    {
        // The third in the second's place: drawn there, the photo would be put together wrongly.
        _codecs.Answers = place => new(place == 1 ? 2 : place, StandInCodecs.Picture(Tile(0), place), false);
        await Assert.That(() => _decoder.Decode(Tiles(4), ct).ToList()).ThrowsExactly<FailedDecoderException>();
        // The end said with a picture, and with none.
        _codecs.Answers = place => new(place, StandInCodecs.Picture(Tile(0), place), IsLast: place == 2);
        await Assert.That(() => _decoder.Decode(Tiles(4), ct).ToList()).ThrowsExactly<FailedDecoderException>();
        _codecs.Answers = _ => new(0, null, IsLast: true);
        await Assert.That(() => _decoder.Decode(Tiles(4), ct).ToList()).ThrowsExactly<FailedDecoderException>();
        await Assert.That(_codecs.Runs.All(r => r is { LetGo: 1, TouchedAfter: false })).IsTrue();
        // Said with the last picture it is as it should be.
        _codecs.Answers = place => new(place, StandInCodecs.Picture(Tile(0), place), IsLast: place == 3);
        await Assert.That(_decoder.Decode(Tiles(4), ct).Count()).IsEqualTo(4);
    }

    [Test]
    public async Task A_Codec_Is_Let_Go_Of_However_Its_Work_Ends(CancellationToken ct)
    {
        _codecs.Answers = _ => throw new FailedDecoderException("The codec's own words.");
        await Assert.That(() => _decoder.Decode(Tiles(4), ct).ToList()).ThrowsExactly<FailedDecoderException>().WithMessage("The codec's own words.");
        // Whoever asks stops part way, or is stopped.
        _codecs.Answers = null;
        await Assert.That(_decoder.Decode(Tiles(8), ct).First().Luma[0]).IsEqualTo((byte)1);
        using var stop = new CancellationTokenSource();
        await Assert.That(() => { foreach (var _ in _decoder.Decode(Tiles(8), stop.Token)) stop.Cancel(); }).Throws<OperationCanceledException>();
        await Assert.That(_codecs.Runs.Select(r => (r.LetGo, r.TouchedAfter))).IsEquivalentTo([(1, false), (1, false), (1, false)]);
    }

    [Test]
    public async Task A_Damaged_Tile_Is_Found_Before_Any_Codec_Is_Started(CancellationToken ct)
    {
        await Assert.That(() => _decoder.Decode(Broken(), ct).ToList()).ThrowsExactly<InvalidDataException>();
        await Assert.That(_decoder.Decode([], ct)).IsEmpty();
        await Assert.That(_codecs.Runs).IsEmpty();

        static IEnumerable<HevcImage> Broken()
        {
            yield return Tile(0);
            throw new InvalidDataException("A part of the photo is cut short.");
        }
    }
}
