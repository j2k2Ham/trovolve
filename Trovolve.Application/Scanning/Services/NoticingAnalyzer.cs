using Microsoft.Extensions.Logging;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Application.Scanning.Services;

/// <summary>
/// What reads pictures here, and notices when it no longer reads them as it did. An update of the system can change its
/// decoder while the decoder keeps its name, and photos read before and after would then be compared as if they had been read
/// alike. So a few small pictures are decoded as the program starts, and held to what was made of them before: when one has
/// moved, the decoder goes by another name from then on, and the next scan reads the library again as after any change of
/// decoder (<see cref="ScanExecutionService.IsOutOfDate"/>). Nothing stops decoding meanwhile.
/// </summary>
public sealed class NoticingAnalyzer : IImageAnalyzer
{
    /// <summary>
    /// How far, in grey levels, a check picture's reading may lie from the one kept before the decoder counts as another. The
    /// same decoder gives the very same reading each time, and the smallest change measured moved it twice as far
    /// (docs/adr/0003).
    /// </summary>
    public const double Moved = 0.05;

    private readonly IImageAnalyzer _analyzer;
    private readonly IReadOnlyList<CheckPicture> _pictures;
    private readonly IDecoderReadingStore _store;
    private readonly ILogger<NoticingAnalyzer> _log;
    private readonly ITenBitRoute? _tenBits;
    private readonly Lock _gate = new();
    private Task? _known, _check;
    // Whether a check picture waits for a part of the system that is not there, as a HEIC does without the HEVC extension.
    private bool _waits;
    // How the decoder was last known to read, and the names that gives it: worked out once, as every record is held to them.
    private volatile State _now;

    /// <summary>Notices when <paramref name="analyzer"/> no longer reads as it did.</summary>
    /// <param name="analyzer">What reads pictures here.</param>
    /// <param name="pictures">The check pictures.</param>
    /// <param name="store">Where what was made of them is kept.</param>
    /// <param name="log">Where a change is written.</param>
    /// <param name="tenBits">The way a phone reads ten bits, held to what other makers' give; null where there is no such way to doubt.</param>
    public NoticingAnalyzer(IImageAnalyzer analyzer, IReadOnlyList<CheckPicture> pictures, IDecoderReadingStore store, ILogger<NoticingAnalyzer> log, ITenBitRoute? tenBits = null)
    {
        _analyzer = analyzer; _pictures = pictures; _store = store; _log = log; _tenBits = tenBits;
        _now = Named(DecoderReadings.None);
    }

    /// <inheritdoc />
    public bool LabelsPictures => _analyzer.LabelsPictures;

    /// <inheritdoc />
    public IReadOnlyCollection<string> DecoderNames => _now.Names;

    /// <inheritdoc />
    public SystemPart? Missing => _analyzer.Missing;

    /// <inheritdoc />
    public Task NamesKnownAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_known is null or { IsFaulted: true }) _known = LoadAsync();
            return _known.WaitAsync(ct);
        }
    }

    /// <inheritdoc />
    public Task CheckedAsync(CancellationToken ct) => CheckedAsync(againForWhatWaits: true, ct);

    // Once for each start, but for one the database failed, and for a picture that can be read only now: what it is read by
    // has to be known before an update can change it. Only a scan that begins looks for the second, never a photo within
    // one, as the names are to stay while it runs.
    private Task CheckedAsync(bool againForWhatWaits, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_check is null or { IsFaulted: true } || (againForWhatWaits && _check.IsCompleted && _waits && _analyzer.Missing is null))
                // Shared by everyone waiting, so nobody's leaving stops it, and off their threads, as it decodes.
                _check = Task.Run(CheckAsync, CancellationToken.None);
            return _check.WaitAsync(ct);
        }
    }

    /// <inheritdoc />
    public async Task<ImageAnalysis> AnalyzeAsync(Stream imageStream, CancellationToken ct)
    {
        await CheckedAsync(againForWhatWaits: false, ct);
        return Renamed(await _analyzer.AnalyzeAsync(imageStream, ct));
    }

    /// <inheritdoc />
    public async Task<ImageAnalysis> MeasureAsync(Stream imageStream, CancellationToken ct)
    {
        await CheckedAsync(againForWhatWaits: false, ct);
        return Renamed(await _analyzer.MeasureAsync(imageStream, ct));
    }

    /// <inheritdoc />
    public async Task<byte[]> PreviewAsync(Stream imageStream, CancellationToken ct)
    {
        // Not for the names: hardware that is known to read ten bits wrongly is to be kept from this too.
        await NamesKnownAsync(ct);
        return await _analyzer.PreviewAsync(imageStream, ct);
    }

    /// <inheritdoc />
    public async Task<byte[]> RenderJpegAsync(Stream imageStream, int maxEdge, CancellationToken ct)
    {
        await NamesKnownAsync(ct);
        return await _analyzer.RenderJpegAsync(imageStream, maxEdge, ct);
    }

    // Kept by the decoder's own main name and the scan's version: a library now read by another chip, or by an app that
    // measures otherwise, is read again for that alone, and its decoder is met for the first time.
    private string Key => $"{ScanExecutionService.AnalysisVersion} {_analyzer.DecoderNames.First()}";

    private async Task LoadAsync()
    {
        if (_analyzer.DecoderNames.Count > 0) Know(await _store.GetAsync(Key, CancellationToken.None));
    }

    private void Know(DecoderReadings readings)
    {
        if (_tenBits is not null) _tenBits.IsShut = readings.TenBitsShut;
        _now = Named(readings);
    }

    private async Task CheckAsync()
    {
        await NamesKnownAsync(CancellationToken.None);
        // Where the system has no decoder, as where only the tests run.
        if (_analyzer.DecoderNames.Count == 0) return;
        var kept = _now.Readings;
        var read = new Dictionary<string, byte[]>();
        var moved = false;
        var missing = _analyzer.Missing;
        _waits = false;
        foreach (var picture in _pictures)
        {
            if (await ReadAsync(picture, missing) is not { } reading) continue;
            if (kept.Signatures.TryGetValue(picture.Key, out var before) && PhotoMatcher.LumaDifference(before, reading) > Moved)
            {
                // Read once more before it is believed: reading a whole library again takes a phone an hour or more.
                if (await ReadAsync(picture, missing) is not { } again) continue;
                reading = again;
                var apart = PhotoMatcher.LumaDifference(before, reading);
                if (apart > Moved)
                {
                    moved = true;
                    TrovolveLog.DecoderChanged(_log, _analyzer.DecoderNames.First(), picture.Name, apart);
                }
            }
            read[picture.Key] = reading;
        }
        var shut = await AreTenBitsShutAsync(kept.TenBitsShut);
        // Until it changes, the reading kept is the first, by which the photos on record were read: small moves add up to one.
        var isNew = moved || read.Keys.Any(k => !kept.Signatures.ContainsKey(k));
        if (!isNew && shut == kept.TenBitsShut) return;
        // Ten bits read right again are a change too: the name from before they were shut is that of what was read wrongly.
        var changes = moved || (kept.TenBitsShut && !shut) ? kept.Changes + 1 : kept.Changes;
        var now = new DecoderReadings(moved ? read : kept.Signatures.Concat(read).DistinctBy(r => r.Key).ToDictionary(), changes, shut);
        await _store.SaveAsync(Key, now, CancellationToken.None);
        Know(now);
    }

    // What the decoder makes of a check picture; null where it cannot be read, or not by the decoder's main way, whose
    // reading alone says anything of it.
    private async Task<byte[]?> ReadAsync(CheckPicture picture, SystemPart? missing)
    {
        string why;
        try
        {
            var analysis = await _analyzer.MeasureAsync(new MemoryStream(picture.Bytes), CancellationToken.None);
            if (analysis.ReadBy == _analyzer.DecoderNames.First() && analysis.Signature is { } signature) return signature;
            why = "it was left to another decoder";
        }
        // A decoder that is there and does not start has the picture wait too, but has failed: it would again each time.
        catch (WaitingPictureException ex) when (ex.Reason == WaitingReason.Hevc && missing is not null)
        {
            _waits = true;
            return null;
        }
        catch (UnreadableImageException ex) { why = ex.Message; }
        TrovolveLog.CheckPictureUnread(_log, _analyzer.DecoderNames.First(), picture.Name, why);
        return null;
    }

    // Whether a phone's hardware is to be given no photos in ten bits: as before where the picture cannot be read by it.
    private async Task<bool> AreTenBitsShutAsync(bool before)
    {
        if (_tenBits is not { IsThere: true }) return before;
        try
        {
            var apart = await _tenBits.ApartAsync(CancellationToken.None);
            if (apart > Moved == before) return before;
            // Once more here too, before anything is changed for it.
            apart = await _tenBits.ApartAsync(CancellationToken.None);
            if (apart > Moved == before) return before;
            if (before) TrovolveLog.TenBitsOpened(_log, apart);
            else TrovolveLog.TenBitsShut(_log, apart);
            return !before;
        }
        catch (UnreadableImageException ex)
        {
            TrovolveLog.CheckPictureUnread(_log, _analyzer.DecoderNames.First(), "10-bit", ex.Message);
            return before;
        }
    }

    private ImageAnalysis Renamed(ImageAnalysis analysis) => analysis with { ReadBy = Renamed(analysis.ReadBy, _now.Readings) };

    private State Named(DecoderReadings readings) => new(readings, [.. _analyzer.DecoderNames.Select(n => Renamed(n, readings))]);

    private static string Renamed(string name, DecoderReadings readings)
        => name + (readings.Changes == 0 ? "" : $", change {readings.Changes}") + (readings.TenBitsShut ? ", without ten bits" : "");

    /// <summary>How the decoder is known to read.</summary>
    /// <param name="Readings">What it made of the check pictures, as kept.</param>
    /// <param name="Names">The names it goes by for that.</param>
    private sealed record State(DecoderReadings Readings, IReadOnlyList<string> Names);
}
