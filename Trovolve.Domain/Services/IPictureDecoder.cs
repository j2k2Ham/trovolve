using Trovolve.Domain.ValueObjects;

namespace Trovolve.Domain.Services;

/// <summary>
/// A picture as a decoder hands it back: at full size (but for <see cref="Whole"/>), the right way up, in standard colours (sRGB), three bytes a pixel
/// (red, green, blue), row by row from the top.
/// </summary>
/// <param name="Width">Its width, the right way up, in pixels.</param>
/// <param name="Height">Its height, the right way up.</param>
/// <param name="Rgb">Its pixels: <paramref name="Width"/> × <paramref name="Height"/> × 3 bytes.</param>
public sealed record DecodedPicture(int Width, int Height, byte[] Rgb)
{
    /// <summary>
    /// The name of the way it was read (<see cref="IPictureDecoder.Names"/>), where the decoder's main way could not read it
    /// and another did; null for the main one.
    /// </summary>
    public string? ReadBy { get; init; }

    /// <summary>
    /// Whether its pixels tell which other pictures are the same one. False where they were read in a way that sets a picture
    /// apart even from its own copies: such a picture is only ever matched as an identical file.
    /// </summary>
    public bool MatchesByPixels { get; init; } = true;

    /// <summary>Its full size, the right way up, where the decoder gave it at half of that to be measured; null where it gave it whole.</summary>
    public (int Width, int Height)? Whole { get; init; }

    /// <summary>The widest or tallest picture decoded, in pixels: wider than any phone's panorama. A larger one is unreadable.</summary>
    public const int MaxEdge = 32_768;

    /// <summary>
    /// The size a picture of <paramref name="width"/> × <paramref name="height"/> is reduced to, asked for no more than
    /// <paramref name="maxEdge"/> on its long side: that long side, or the picture's own when smaller, and the short side
    /// in proportion, at least one pixel.
    /// </summary>
    public static (int Width, int Height) Fit(int width, int height, int maxEdge)
    {
        var longest = Math.Max(width, height);
        if (longest <= maxEdge) return (width, height);
        var scale = (double)maxEdge / longest;
        return width >= height
            ? (maxEdge, Math.Max(1, (int)Math.Round(height * scale)))
            : (Math.Max(1, (int)Math.Round(width * scale)), maxEdge);
    }
}

/// <summary>
/// Decodes pictures with what the system itself has: Windows Imaging Component on Windows, ImageIO on a Mac, an iPhone or
/// an iPad. A decoder only turns a picture's bytes into pixels, at full size; reducing them, measuring them and writing
/// previews is the same for every decoder (<c>PictureAnalyzer</c>), so that every device measures a picture alike. A decoder
/// that reduced a picture itself would set it apart from the same picture decoded elsewhere. The one exception is measured
/// and kept to what changes no verdict: <see cref="ForMeasuring"/>.
/// </summary>
public interface IPictureDecoder
{
    /// <summary>
    /// What its readings are known by, kept with every picture's record: the main way first, one name for every format it
    /// reads, so that a HEIC and the JPEG made from it can be compared; then any fallback, whose readings are not to be
    /// compared with the main way's. Pictures under different names are never compared by their pixels, so a decoder that
    /// comes to read a picture otherwise takes a new name, or the scan's version rises.
    /// </summary>
    IReadOnlyList<string> Names { get; }

    /// <summary>
    /// The decoder to ask for a picture that is only to be measured, and so reduced to a small one: this one, but on Android,
    /// whose own gives a large JPEG at half its size in a fraction of the time (<see cref="DecodedPicture.Whole"/>).
    /// </summary>
    IPictureDecoder ForMeasuring => this;

    /// <summary>What the person has to add before HEIC can be read (<see cref="IHevcDecoder.Missing"/>); null while it can be.</summary>
    SystemPart? Missing => null;

    /// <summary>
    /// How large a picture says it is, read from its description alone; null where that cannot be told without decoding it,
    /// and for a picture that cannot be read, which <see cref="DecodeAsync"/> says.
    /// </summary>
    /// <param name="picture">The picture's bytes.</param>
    /// <param name="format">What its first bytes say it is.</param>
    (int Width, int Height)? SizeOf(byte[] picture, PictureFormat format) => null;

    /// <summary>
    /// How many pixels of a picture the system decodes in one piece, where it keeps several such pieces in memory at once
    /// and so takes more than the picture's size says; nought where it does not.
    /// </summary>
    /// <param name="picture">The picture's bytes.</param>
    /// <param name="format">What its first bytes say it is.</param>
    long LargestPiece(byte[] picture, PictureFormat format) => 0;

    /// <summary>
    /// Decodes a picture at full size, the right way up, in standard colours.
    /// </summary>
    /// <param name="picture">The picture's bytes.</param>
    /// <param name="format">What its first bytes say it is (<see cref="PictureSignature"/>); it is read as that and nothing else.</param>
    /// <param name="ct">Stops it before it starts.</param>
    /// <exception cref="UnreadableImageException">
    /// The picture could not be decoded, is larger than <see cref="DecodedPicture.MaxEdge"/>, or the system lacks what
    /// it needs to read that format, which the message says how to get.
    /// </exception>
    /// <exception cref="WaitingPictureException">It is a HEIC, and <see cref="Missing"/> is why it cannot be read yet.</exception>
    Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct);

    /// <summary>
    /// Decodes a picture that could not be a moment ago, for the last time: as <see cref="DecodeAsync"/> does, and, should
    /// the system's decoder fail on it again, in whatever other way there is.
    /// </summary>
    /// <param name="picture">The picture's bytes.</param>
    /// <param name="format">What its first bytes say it is.</param>
    /// <param name="ct">Stops it before it starts.</param>
    /// <exception cref="UnreadableImageException">As for <see cref="DecodeAsync"/>.</exception>
    Task<DecodedPicture> DecodeAgainAsync(byte[] picture, PictureFormat format, CancellationToken ct) => DecodeAsync(picture, format, ct);
}
