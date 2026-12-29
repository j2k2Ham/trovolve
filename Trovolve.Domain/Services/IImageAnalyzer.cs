namespace Trovolve.Domain.Services;

/// <summary>What one decode of an image yields for duplicate detection and review.</summary>
/// <param name="Width">Width in pixels as displayed (orientation applied).</param>
/// <param name="Height">Height in pixels as displayed (orientation applied).</param>
/// <param name="Format">The format as the decoder names it ("JPEG", "HEIC").</param>
/// <param name="EncodedQuality">Encoder quality (1-100) when the format records one (JPEG).</param>
/// <param name="PerceptualHash">The 64-bit hash of <see cref="ImageFingerprint.PerceptualHash"/>.</param>
/// <param name="Signature">The picture reduced to a grid of <see cref="ImageFingerprint.SignatureEdge"/> by <see cref="ImageFingerprint.SignatureEdge"/> colours; null for one not to be compared by its pixels (<see cref="DecodedPicture.MatchesByPixels"/>).</param>
/// <param name="ThumbnailJpeg">A JPEG preview no larger than <see cref="ImageFingerprint.ThumbnailEdge"/> on its long side.</param>
/// <param name="ReadBy">The name of the way it was read, one of <see cref="IImageAnalyzer.DecoderNames"/>.</param>
/// <param name="Sharpness">How sharp the picture is (<see cref="ImageFingerprint.Sharpness"/>); null where the decoder did not measure it.</param>
/// <param name="Labels">What is in the picture, as the phone's own labelling names it in lower case ("dog", "beach"); null where the decoder does not label.</param>
/// <param name="IsHdr">Whether it is an HDR photo (PQ or HLG), whoever brought its light to an ordinary screen's.</param>
public sealed record ImageAnalysis(
    int Width,
    int Height,
    string Format,
    int? EncodedQuality,
    ulong PerceptualHash,
    byte[]? Signature,
    byte[] ThumbnailJpeg,
    string ReadBy,
    double? Sharpness = null,
    IReadOnlyList<string>? Labels = null,
    bool IsHdr = false);

/// <summary>Decodes pictures: to compare them, and to show them where a browser cannot.</summary>
/// <remarks>
/// Each decoder throws its own kinds of error. Every implementation turns a picture it cannot decode into an
/// <see cref="UnreadableImageException"/>, so that callers catch that alone and never the decoder's own types.
/// </remarks>
public interface IImageAnalyzer
{
    /// <summary>Whether it names what is in each picture (<see cref="ImageAnalysis.Labels"/>), as a phone's own labelling does; a computer's does not.</summary>
    bool LabelsPictures { get; }

    /// <summary>
    /// The names its readings go by now (<see cref="IPictureDecoder.Names"/>): a picture on record under any other was read
    /// another way, and is read again by the next scan.
    /// </summary>
    IReadOnlyCollection<string> DecoderNames { get; }

    /// <summary>
    /// What the person has to add before HEIC can be read here (<see cref="IPictureDecoder.Missing"/>); null while it can be.
    /// Until then each one waits.
    /// </summary>
    SystemPart? Missing => null;

    /// <summary>Decodes the image once and measures it.</summary>
    /// <exception cref="UnreadableImageException">The image could not be decoded.</exception>
    /// <exception cref="WaitingPictureException">The image is whole, but this device cannot read it.</exception>
    Task<ImageAnalysis> AnalyzeAsync(Stream imageStream, CancellationToken ct);

    /// <summary>
    /// Makes the preview <see cref="AnalyzeAsync"/> gives (<see cref="ImageAnalysis.ThumbnailJpeg"/>), byte for byte, and that
    /// alone: nothing is measured, nor named, which on a phone takes its own model.
    /// </summary>
    /// <exception cref="UnreadableImageException">The image could not be decoded.</exception>
    /// <exception cref="WaitingPictureException">The image is whole, but this device cannot read it.</exception>
    Task<byte[]> PreviewAsync(Stream imageStream, CancellationToken ct);

    /// <summary>Renders the image as an upright JPEG no larger than <paramref name="maxEdge"/> on its long side.</summary>
    /// <param name="imageStream">The image's bytes.</param>
    /// <param name="maxEdge">The longest side, in pixels.</param>
    /// <param name="ct">Stops the work.</param>
    /// <exception cref="UnreadableImageException">The image could not be decoded.</exception>
    Task<byte[]> RenderJpegAsync(Stream imageStream, int maxEdge, CancellationToken ct);
}
