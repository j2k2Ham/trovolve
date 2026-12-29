using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Tests;

/// <summary>
/// Measures pictures with Magick.NET, but for those a test says are HEIC, which wait as on a device with no HEVC decoder, and
/// those it says a phone never reads. Such a file need not be a HEIC: what it holds is read for its details only.
/// </summary>
internal sealed class WaitingAnalyzer : IImageAnalyzer
{
    /// <inheritdoc />
    public bool LabelsPictures => false;

    private readonly PictureAnalyzer _pictures = MagickPictureDecoder.Analyzer;

    /// <summary>The files that are HEIC, whole.</summary>
    public List<byte[]> Heic { get; } = [];

    /// <summary>The files nothing on this phone reads, and why.</summary>
    public List<(byte[] File, WaitingReason Why)> NeverRead { get; } = [];

    /// <summary>Whether they were looked through for damage, as all but those left to Windows are.</summary>
    public bool LooksThrough { get; set; } = true;

    /// <summary>Whether they are HDR photos.</summary>
    public bool IsHdr { get; set; }

    /// <inheritdoc />
    public IReadOnlyCollection<string> DecoderNames => _pictures.DecoderNames;

    /// <inheritdoc />
    public SystemPart? Missing => Heic.Count > 0 ? SystemPart.HevcVideoExtensions : null;

    /// <inheritdoc />
    public async Task<ImageAnalysis> AnalyzeAsync(Stream imageStream, CancellationToken ct) => await _pictures.AnalyzeAsync(await ReadableAsync(imageStream, ct), ct);

    /// <inheritdoc />
    public async Task<byte[]> PreviewAsync(Stream imageStream, CancellationToken ct) => await _pictures.PreviewAsync(await ReadableAsync(imageStream, ct), ct);

    // The file, unless it is one of those that wait.
    private async Task<MemoryStream> ReadableAsync(Stream imageStream, CancellationToken ct)
    {
        var file = new MemoryStream();
        await imageStream.CopyToAsync(file, ct);
        if (Heic.Any(h => h.AsSpan().SequenceEqual(file.ToArray()))) throw new WaitingPictureException(SystemPart.HevcVideoExtensions) { IsLookedThrough = LooksThrough, IsHdr = IsHdr };
        foreach (var (never, why) in NeverRead)
            if (never.AsSpan().SequenceEqual(file.ToArray())) throw new WaitingPictureException(why, new UnreadableImageException("No route reads it.")) { IsHdr = why == WaitingReason.Hdr };
        file.Position = 0;
        return file;
    }

    /// <inheritdoc />
    public Task<byte[]> RenderJpegAsync(Stream imageStream, int maxEdge, CancellationToken ct) => _pictures.RenderJpegAsync(imageStream, maxEdge, ct);
}
