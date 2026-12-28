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

    [Test]
    public async Task The_Phones_Software_Codec_Is_Found_By_What_It_Says_Of_Itself_And_The_Makers_Used_Only_Without_One(CancellationToken ct)
    {
        HevcCodec alias = new("c2.android.hevc.decoder", IsSoftwareOnly: true, IsAlias: true), makersAlias = new("OMX.maker", IsSoftwareOnly: false, IsAlias: true);
        await Assert.That(await Chosen([StandInCodecs.Hardware, alias, StandInCodecs.Software])).IsEqualTo("software");
        await Assert.That(await Chosen([alias, makersAlias, StandInCodecs.Hardware])).IsEqualTo("hardware");

        async Task<string> Chosen(IReadOnlyList<HevcCodec> listed)
        {
            var codecs = new StandInCodecs(_clock) { Listed = listed };
            var decoder = new CodecHevcDecoder(codecs, _clock);
            await Assert.That(decoder.Takes(HevcSamples.Usual)).IsTrue();
            _ = decoder.Decode(Tiles(1), ct).ToList();
            return codecs.Runs.Single().Codec.Name;
        }
    }

    [Test]
    public async Task Only_An_Iphones_Kind_Of_Numbers_Is_Ever_Offered()
    {
        foreach (var chroma in Enum.GetValues<ChromaSampling>())
            foreach (var bits in new[] { 8, 10 })
                await Assert.That(_decoder.Takes(new(chroma, bits))).IsEqualTo((chroma, bits) == (ChromaSampling.TwoByTwo, 8));
    }

    [Test]
    public async Task A_Phone_That_Lists_No_Codec_Yet_Has_Failed_And_Is_Asked_Again_The_Next_Time(CancellationToken ct)
    {
        _codecs.Listed = [new("alias", IsSoftwareOnly: true, IsAlias: true)];
        await Assert.That(_decoder.Takes(HevcSamples.Usual)).IsTrue();
        await Assert.That(() => _decoder.Decode(Tiles(1), ct).ToList()).ThrowsExactly<FailedDecoderException>();
        _codecs.Listed = [StandInCodecs.Software];
        await Assert.That(_decoder.Decode(Tiles(1), ct).Count()).IsEqualTo(1);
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
