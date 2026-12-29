using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// Decodes pictures on Windows: a HEIC by Trovolve's own reader (<see cref="HeifReader"/>), with only the HEVC inside it
/// left to Windows, and everything else by Windows Imaging Component. Both give a photo the pixels every other decoder
/// does, so an iPhone's HEIC is found to be the same photo as the JPEG made from it (docs/adr/0003). A HEIC the reader does
/// not read goes to Windows Imaging Component too, whose HEIC is only compared with its own.
/// </summary>
/// <param name="hevc">Windows' HEVC decoder.</param>
/// <param name="others">Windows Imaging Component.</param>
/// <param name="clock">What the wait before a second try is measured by.</param>
public sealed class WindowsPictureDecoder(IHevcDecoder hevc, IPictureDecoder others, TimeProvider clock) : IPictureDecoder
{
    /// <summary>
    /// How long after Windows failed on a HEIC it is asked once more. Its extensions now and then fail on the first picture a
    /// program gives them, and read the same one a moment later: a good photo would be on record as unreadable.
    /// </summary>
    public static readonly TimeSpan SecondTryAfter = TimeSpan.FromSeconds(1);

    private readonly HeifReader _heic = new(hevc);
    // Set once the HEVC decoder has twice not started, so that thousands of photos do not each wait for it.
    private volatile bool _doesNotStart;

    // Not a name used before, as pictures were recorded when Windows read their HEIC, or converted their colours too: those
    // are read again. One left to Windows was named its own HEIC until Trovolve read cameras' files too.
    private const string Main = "Windows, Trovolve's HEIC and colours", WindowsHeif = "Windows, its own HEIF";

    /// <inheritdoc />
    public IReadOnlyList<string> Names { get; } = [Main, WindowsHeif, .. others.Names.Skip(1)];

    /// <inheritdoc />
    public SystemPart? Missing => hevc.Missing;

    /// <inheritdoc />
    public async Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
    {
        if (format != PictureFormat.Heic) return await others.DecodeAsync(picture, format, ct);
        if (await FirstTryAsync(picture, ct) is { } read) return read;
        await Task.Delay(SecondTryAfter, clock, ct);
        try { return await HeicAsync(picture, ct); }
        catch (UnreadableImageException ex) when (DidNotStart(ex))
        {
            _doesNotStart = true;
            throw;
        }
    }

    // Nothing where Windows failed in a way it may not another time.
    private async Task<DecodedPicture?> FirstTryAsync(byte[] picture, CancellationToken ct)
    {
        try { return await HeicAsync(picture, ct); }
        catch (UnreadableImageException ex) when (ex is FailedDecoderException || (DidNotStart(ex) && !_doesNotStart)) { return null; }
    }

    // Whether the photo was left waiting though nothing is missing: Windows lists its HEVC decoder, which would not start.
    private bool DidNotStart(UnreadableImageException ex) => ex is WaitingPictureException && hevc.Missing is null;

    private async Task<DecodedPicture> HeicAsync(byte[] picture, CancellationToken ct)
    {
        if (await Task.Run(() => _heic.Read(picture, ct), ct) is { } read) return read;
        try
        {
            var windows = await others.DecodeAsync(picture, PictureFormat.Heic, ct);
            return windows with { ReadBy = windows.ReadBy ?? WindowsHeif };
        }
        // Windows' reader needs the same decoder. Its error codes do not say which part is missing, so they are not asked.
        catch (UnreadableImageException ex) when (hevc.Missing is { } missing)
        {
            throw new WaitingPictureException(missing, ex);
        }
    }
}
