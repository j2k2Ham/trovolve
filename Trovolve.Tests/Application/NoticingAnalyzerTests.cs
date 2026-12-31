using Microsoft.Extensions.Logging;
using Moq;
using Trovolve.Application.Scanning.Services;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.Application;

/// <summary>A decoder that changes while its name stays, as with an update of the system: noticed by what it makes of two check pictures.</summary>
public class NoticingAnalyzerTests
{
    private static readonly CheckPicture Heic = new("HEIC", [1]), Jpeg = new("JPEG", [2]);

    private readonly ChangingDecoder _decoder = new();
    private readonly MemoryDecoderReadingStore _store = new();
    private readonly ListLogger<NoticingAnalyzer> _log = new();

    // The program as it starts: another analyzer each time, on the same records.
    private NoticingAnalyzer Started(ITenBitRoute? tenBits = null) => new(_decoder, [Heic, Jpeg], _store, _log, tenBits);

    private async Task<IReadOnlyCollection<string>> NamesAfterAStartAsync(CancellationToken ct, ITenBitRoute? tenBits = null)
    {
        var analyzer = Started(tenBits);
        await analyzer.CheckedAsync(ct);
        return analyzer.DecoderNames;
    }

    [Test]
    public async Task A_First_Start_Is_Not_Taken_For_A_Change_Nor_Is_The_Same_Reading_Again(CancellationToken ct)
    {
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        await Assert.That(_log.Lines).IsEmpty();
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public async Task A_Reading_Further_Than_The_Limit_From_The_One_Kept_Gives_The_Decoder_Another_Name(int picture, CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);

        _decoder.Moves[(byte)picture] = 0.06;
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);

        // The new reading is the one kept: the decoder is not said to change again until it does.
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);
        _decoder.Moves[(byte)picture] = 0;
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main, change 2", "Fallback, change 2"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Small_Moves_Are_Not_A_Change_Until_Together_They_Pass_The_Limit(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        _decoder.Moves[2] = 0.03;
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        // Another 0.03 from the last reading, and 0.06 from the one the photos on record were read by.
        _decoder.Moves[2] = 0.06;
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Change_Is_Logged_With_How_Far_The_Picture_Moved(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        _decoder.Moves[1] = 0.5;
        await NamesAfterAStartAsync(ct);
        var line = _log.Lines.Single();
        await Assert.That((line.Level, line.EventId, line.Message)).IsEqualTo((LogLevel.Warning, 1800,
            "Main no longer reads the HEIC check picture as it did: 0.52 grey levels apart. The next scan reads every picture again"));
    }

    [Test]
    public async Task A_Reading_That_Moves_Only_Once_Is_Not_Taken_For_A_Change(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        _decoder.MovesOnce[2] = 1;
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        await Assert.That(_log.Lines).IsEmpty();

        // Nor is one that then cannot be read at all.
        (_decoder.MovesOnce[2], _decoder.Fails[2]) = (1, new UnreadableImageException("no frame"));
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Check_Picture_That_Cannot_Be_Read_Is_Logged_And_Changes_Nothing(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        _decoder.Fails[1] = new UnreadableImageException("the decoder did not start");
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        var line = _log.Lines.Single();
        await Assert.That((line.Level, line.EventId, line.Message)).IsEqualTo((LogLevel.Warning, 1801,
            "Main could not read the HEIC check picture, so it is not known whether it has changed: the decoder did not start"));

        // The reading kept from before still stands, and a change since is found once the picture can be read.
        _decoder.Fails.Clear();
        _decoder.Moves[1] = 0.06;
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task After_A_Change_A_Picture_That_Failed_Meanwhile_Is_Met_Afresh(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        // Both have moved, but only one can be read: the library is read again once for the two, not once for each.
        (_decoder.Moves[1], _decoder.Moves[2], _decoder.Fails[1]) = (0.5, 0.5, new UnreadableImageException("no frame"));
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);
        _decoder.Fails.Clear();
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_Check_Picture_Read_By_The_Fallback_Says_Nothing_Of_The_Decoder(bool named, CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        if (named) _decoder.ByFallback.Add(1); else _decoder.Unmatched.Add(1);
        _decoder.Moves[1] = 2;
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        await Assert.That(_log.Lines.Single().Message).IsEqualTo("Main could not read the HEIC check picture, so it is not known whether it has changed: it was left to another decoder");
    }

    [Test]
    public async Task A_Computer_Without_The_Hevc_Extension_And_One_Added_Later_Are_Not_Taken_For_A_Change(CancellationToken ct)
    {
        _decoder.Missing = SystemPart.HevcVideoExtensions;
        var running = Started();
        await running.CheckedAsync(ct);
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);

        // Added while Trovolve runs: the first scan that reads HEIC keeps how it read the check picture.
        _decoder.Missing = null;
        await running.CheckedAsync(ct);
        await Assert.That(running.DecoderNames).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        await Assert.That(_log.Lines).IsEmpty();

        // So an update of the extension before the next start is noticed there.
        _decoder.Moves[1] = 0.06;
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Hevc_Decoder_That_Is_There_And_Does_Not_Start_Is_Tried_Once_For_Each_Start(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        // As on a Windows PC until Trovolve is opened again: the photo waits, though nothing is missing.
        _decoder.Fails[1] = new WaitingPictureException(SystemPart.TrovolveOpenedAgain);
        var analyzer = Started();
        await analyzer.CheckedAsync(ct);
        var read = _decoder.Read;

        await analyzer.CheckedAsync(ct);
        await analyzer.AnalyzeAsync(new MemoryStream([8]), ct);
        await Assert.That(_decoder.Read - read).IsEqualTo(1);
        await Assert.That(_log.Lines.Single().EventId).IsEqualTo(1801);
        await Assert.That(analyzer.DecoderNames.First()).IsEqualTo("Main");
    }

    [Test]
    public async Task The_Names_Stay_While_A_Scan_Runs_Though_The_Extension_Arrives_Meanwhile(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        _decoder.Missing = SystemPart.HevcVideoExtensions;
        var analyzer = Started();
        await analyzer.CheckedAsync(ct);

        // One that reads otherwise than the one there was before, added part of the way through a scan.
        (_decoder.Missing, _decoder.Moves[1]) = (null, 0.06);
        await Assert.That((await analyzer.AnalyzeAsync(new MemoryStream([8]), ct)).ReadBy).IsEqualTo("Main");
        // The next scan finds it out before it reads anything.
        await analyzer.CheckedAsync(ct);
        await Assert.That((await analyzer.AnalyzeAsync(new MemoryStream([8]), ct)).ReadBy).IsEqualTo("Main, change 1");
    }

    [Test]
    public async Task Nobody_Who_Has_Stopped_Asking_Is_Answered(CancellationToken ct)
    {
        var analyzer = Started();
        await analyzer.CheckedAsync(ct);
        var stopped = new CancellationToken(canceled: true);
        await Assert.ThrowsAsync<OperationCanceledException>(() => analyzer.CheckedAsync(stopped));
        await Assert.ThrowsAsync<OperationCanceledException>(() => analyzer.NamesKnownAsync(stopped));
        IImageAnalyzer plain = _decoder;
        await Assert.ThrowsAsync<OperationCanceledException>(() => plain.CheckedAsync(stopped));
        await Assert.ThrowsAsync<OperationCanceledException>(() => plain.NamesKnownAsync(stopped));
    }

    [Test]
    public async Task A_Photo_Is_Recorded_Under_The_Name_The_Decoder_Goes_By_And_Previews_Do_Not_Wait(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        _decoder.Moves[2] = 0.06;
        _decoder.ByFallback.Add(9);
        var hold = new TaskCompletionSource();
        _decoder.Holds = hold.Task;
        var analyzer = Started();

        // While the check picture is still being read, a preview and a picture to look at are made all the same.
        var measured = analyzer.AnalyzeAsync(new MemoryStream([8]), ct);
        await Assert.That(await analyzer.PreviewAsync(new MemoryStream([8]), ct)).IsEquivalentTo(new byte[] { 4 });
        await Assert.That(await analyzer.RenderJpegAsync(new MemoryStream([8]), 100, ct)).IsEquivalentTo(new byte[] { 5 });
        await Assert.That(measured.IsCompleted).IsFalse();
        hold.SetResult();

        await Assert.That((await measured).ReadBy).IsEqualTo("Main, change 1");
        await Assert.That((await analyzer.MeasureAsync(new MemoryStream([9]), ct)).ReadBy).IsEqualTo("Fallback, change 1");
        await Assert.That((analyzer.LabelsPictures, analyzer.Missing)).IsEqualTo((false, (SystemPart?)null));
    }

    [Test]
    public async Task The_Names_Of_A_Change_Noticed_Before_Are_Known_Without_Reading_A_Picture(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        _decoder.Moves[2] = 0.06;
        await NamesAfterAStartAsync(ct);

        _decoder.Holds = new TaskCompletionSource().Task;
        var analyzer = Started();
        var check = analyzer.CheckedAsync(ct);
        await analyzer.NamesKnownAsync(ct);
        await Assert.That(analyzer.DecoderNames).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);
        await Assert.That(check.IsCompleted).IsFalse();
        // Nobody has to go on waiting for it.
        await Assert.ThrowsAsync<OperationCanceledException>(() => analyzer.CheckedAsync(new CancellationToken(canceled: true)));
    }

    [Test]
    public async Task Another_Decoder_Is_Met_For_The_First_Time_And_The_First_Is_Known_Again(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        // The same library on another chip, which reads otherwise.
        (_decoder.DecoderNames, _decoder.Moves[1]) = (["Other chip"], 0.3);
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Other chip"], CollectionOrdering.Matching);
        (_decoder.DecoderNames, _decoder.Moves[1]) = (["Main", "Fallback"], 0);
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        await Assert.That(_log.Lines).IsEmpty();
    }

    [Test]
    public async Task Another_Check_Picture_In_Place_Of_One_Is_Not_A_Change(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        (_decoder.Moves[3], _decoder.Moves[2]) = (5, 0.03);
        var updated = new NoticingAnalyzer(_decoder, [new CheckPicture("HEIC", [3]), Jpeg], _store, _log);
        await updated.CheckedAsync(ct);
        await Assert.That(updated.DecoderNames).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        // The other picture is still held to its first reading.
        _decoder.Moves[2] = 0.06;
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Where_Nothing_Decodes_There_Is_Nothing_To_Check(CancellationToken ct)
    {
        _decoder.DecoderNames = [];
        await Assert.That(await NamesAfterAStartAsync(ct)).IsEmpty();
        await Assert.That((_store.Saved, _log.Lines.Count)).IsEqualTo((0, 0));
    }

    [Test]
    public async Task Nothing_Is_Written_While_Nothing_Is_New(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        await NamesAfterAStartAsync(ct);
        await Assert.That(_store.Saved).IsEqualTo(1);
    }

    [Test]
    public async Task What_Went_Wrong_With_The_Database_Is_Tried_Again_By_The_Next_To_Ask(CancellationToken ct)
    {
        var failing = new Mock<IDecoderReadingStore>();
        failing.SetupSequence(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("busy")).ReturnsAsync(DecoderReadings.None);
        var analyzer = new NoticingAnalyzer(_decoder, [Heic, Jpeg], failing.Object, _log);
        await Assert.ThrowsAsync<IOException>(() => analyzer.CheckedAsync(ct));
        await analyzer.CheckedAsync(ct);
        failing.Verify(s => s.SaveAsync("6 Main", It.Is<DecoderReadings>(r => r.Signatures.Count == 2), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ---- ten bits, on Android

    [Test]
    public async Task Ten_Bits_Read_As_Every_Measured_Maker_Reads_Them_Leave_The_Names_As_They_Are(CancellationToken ct)
    {
        var route = new StandInRoute { Apart = 0.004 };
        await Assert.That(await NamesAfterAStartAsync(ct, route)).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        await Assert.That((route.IsShut, _log.Lines.Count)).IsEqualTo((false, 0));
    }

    [Test]
    public async Task Ten_Bits_Read_Otherwise_Are_Kept_From_The_Phones_Hardware_Until_It_Reads_Them_Right(CancellationToken ct)
    {
        var wrong = new StandInRoute { Apart = 0.2 };
        await Assert.That(await NamesAfterAStartAsync(ct, wrong)).IsEquivalentTo(["Main, without ten bits", "Fallback, without ten bits"], CollectionOrdering.Matching);
        await Assert.That(wrong.IsShut).IsTrue();
        await Assert.That((_log.Lines.Single().EventId, _log.Lines.Single().Message)).IsEqualTo((1802,
            "This phone's hardware reads ten bits 0.20 grey levels from what was measured on others: photos in ten bits are no longer given to it"));

        // Shut from the start the next time, before the picture is read, and still so when it cannot be read or is not asked for.
        foreach (var route in new StandInRoute[] { new() { Apart = 0.2 }, new() { Fails = true }, new() { IsThere = false } })
        {
            var analyzer = Started(route);
            await analyzer.NamesKnownAsync(ct);
            await Assert.That(route.IsShut).IsTrue();
            await analyzer.CheckedAsync(ct);
            await Assert.That((route.IsShut, analyzer.DecoderNames.First())).IsEqualTo((true, "Main, without ten bits"));
        }
        await Assert.That(_log.Lines[^1].Message).IsEqualTo("Main could not read the 10-bit check picture, so it is not known whether it has changed: no frame");

        // Nor is a preview made by it, should one be asked for before anything else.
        var early = new StandInRoute { Apart = 0.2 };
        await Started(early).PreviewAsync(new MemoryStream([8]), ct);
        await Assert.That(early.IsShut).IsTrue();
        early.IsShut = false;
        await Started(early).RenderJpegAsync(new MemoryStream([8]), 100, ct);
        await Assert.That(early.IsShut).IsTrue();

        // An update of the phone put it right. What it read wrongly before was recorded as "Main", so that name is not used again.
        var right = new StandInRoute();
        await Assert.That(await NamesAfterAStartAsync(ct, right)).IsEquivalentTo(["Main, change 1", "Fallback, change 1"], CollectionOrdering.Matching);
        await Assert.That((right.IsShut, _log.Lines[^1].EventId)).IsEqualTo((false, 1803));
    }

    [Test]
    public async Task Ten_Bits_Read_Otherwise_Only_Once_Or_Not_At_All_Shut_Nothing(CancellationToken ct)
    {
        await Assert.That(await NamesAfterAStartAsync(ct, new StandInRoute { ApartOnce = 3 })).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        await Assert.That(await NamesAfterAStartAsync(ct, new StandInRoute { Fails = true })).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
        await Assert.That(await NamesAfterAStartAsync(ct, new StandInRoute { IsThere = false, Apart = 3 })).IsEquivalentTo(["Main", "Fallback"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Decoder_Can_Have_Changed_And_Be_Without_Ten_Bits(CancellationToken ct)
    {
        await NamesAfterAStartAsync(ct);
        _decoder.Moves[1] = 0.06;
        await Assert.That(await NamesAfterAStartAsync(ct, new StandInRoute { Apart = 0.2 })).IsEquivalentTo(["Main, change 1, without ten bits", "Fallback, change 1, without ten bits"], CollectionOrdering.Matching);
    }
}

/// <summary>A phone's hardware for ten bits that reads the check picture as far from the makers' as a test says.</summary>
internal sealed class StandInRoute : ITenBitRoute
{
    /// <summary>How far it always reads it.</summary>
    public double Apart { get; init; }
    /// <summary>How far it reads it the first time, in place of <see cref="Apart"/>.</summary>
    public double? ApartOnce { get; set; }
    /// <summary>Whether it cannot read it.</summary>
    public bool Fails { get; init; }
    /// <inheritdoc />
    public bool IsThere { get; init; } = true;
    /// <inheritdoc />
    public bool IsShut { get; set; }
    /// <inheritdoc />
    public Task<double> ApartAsync(CancellationToken ct)
    {
        if (Fails) throw new UnreadableImageException("no frame");
        var apart = ApartOnce ?? Apart;
        ApartOnce = null;
        return Task.FromResult(apart);
    }
}

/// <summary>A decoder whose readings a test moves, as an update of the system does. Its pictures are one byte, which says which picture it is.</summary>
internal sealed class ChangingDecoder : IImageAnalyzer
{
    /// <summary>How far, in grey levels, each picture is read from how it was at first; those not here are read as they were.</summary>
    public Dictionary<byte, double> Moves { get; } = [];

    /// <summary>As <see cref="Moves"/>, for the next reading alone.</summary>
    public Dictionary<byte, double> MovesOnce { get; } = [];

    /// <summary>Why each of these pictures cannot be read.</summary>
    public Dictionary<byte, UnreadableImageException> Fails { get; } = [];

    /// <summary>The pictures its fallback reads.</summary>
    public HashSet<byte> ByFallback { get; } = [];

    /// <summary>The pictures it reads only to be matched as identical files.</summary>
    public HashSet<byte> Unmatched { get; } = [];

    /// <summary>How many pictures it was asked to read.</summary>
    public int Read { get; private set; }

    /// <summary>What it waits for before it reads anything.</summary>
    public Task Holds { get; set; } = Task.CompletedTask;

    /// <inheritdoc />
    public bool LabelsPictures { get; set; }

    /// <inheritdoc />
    public IReadOnlyCollection<string> DecoderNames { get; set; } = ["Main", "Fallback"];

    /// <inheritdoc />
    public SystemPart? Missing { get; set; }

    /// <inheritdoc />
    public Task<ImageAnalysis> AnalyzeAsync(Stream imageStream, CancellationToken ct) => MeasureAsync(imageStream, ct);

    /// <inheritdoc />
    public async Task<ImageAnalysis> MeasureAsync(Stream imageStream, CancellationToken ct)
    {
        Read++;
        await Holds.WaitAsync(ct);
        var picture = (byte)imageStream.ReadByte();
        // The first picture is the HEIC, which waits while something is missing.
        if (picture == 1 && Missing is { } missing) throw new WaitingPictureException(missing);
        if (!MovesOnce.Remove(picture, out var moved))
        {
            if (Fails.TryGetValue(picture, out var error)) throw error;
            moved = Moves.GetValueOrDefault(picture);
        }
        return new ImageAnalysis(640, 480, "JPEG", 90, 1, Unmatched.Contains(picture) ? null : TestPhotos.Signature(moved), [1, 2, 3], ByFallback.Contains(picture) ? DecoderNames.Last() : DecoderNames.First(), 250);
    }

    /// <inheritdoc />
    public Task<byte[]> PreviewAsync(Stream imageStream, CancellationToken ct) => Task.FromResult<byte[]>([4]);

    /// <inheritdoc />
    public Task<byte[]> RenderJpegAsync(Stream imageStream, int maxEdge, CancellationToken ct) => Task.FromResult<byte[]>([5]);
}
