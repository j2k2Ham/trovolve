using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// Decodes pictures on Android: a HEIC by Trovolve's own reader (<see cref="HeifReader"/>), with only the HEVC inside it left
/// to the phone, and everything else by Android's own decoder. Android's HEIC reading changed three times in four versions,
/// and so gave a photo other pixels than its JPEG's (docs/adr/0003). A HEIC the reader does not read goes to Android's
/// decoder too, and is then only ever matched as an identical file: Android leaves out a turn, a crop or a picture laid over
/// another without a word, and draws what it can of a damaged photo, so what it draws may not be the photo.
/// </summary>
/// <param name="hevc">The phone's HEVC decoder.</param>
/// <param name="others">Android's own picture decoder.</param>
public sealed class AndroidPictures(IHevcDecoder hevc, IPictureDecoder others) : IPictureDecoder
{
    private readonly HeifReader _heic = new(hevc);

    // Not a name used while Android read their HEIC, or converted their colours: those are read again. Nor the second while
    // photos in ten bits and very wide ones were left to Android that a maker's codec can read ("Android, its own HEIF"). The
    // first was "Android, Trovolve's HEIC and colours" while large JPEGs were measured whole.
    private const string Main = "Android, Trovolve's HEIC and colours, large JPEGs halved", AndroidHeif = "Android's own HEIF";

    /// <summary>
    /// How long a JPEG's long side is, at the least, for Android to give it at half its size to be measured. Of the public
    /// stand-in set, halving these changed no verdict, where smaller ones came out up to 31% less sharp (issue #189).
    /// </summary>
    public const int HalvedFrom = 3_000;

    /// <summary>Whether Android's own decoder is to give a picture at half its size, where it is only to be measured.</summary>
    /// <param name="format">What its first bytes say it is.</param>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    public static bool IsHalved(PictureFormat format, int width, int height) => format == PictureFormat.Jpeg && Math.Max(width, height) >= HalvedFrom;

    /// <inheritdoc />
    public IReadOnlyList<string> Names { get; } = [Main, AndroidHeif];

    /// <inheritdoc />
    public IPictureDecoder ForMeasuring => new AndroidPictures(hevc, others.ForMeasuring);

    /// <inheritdoc />
    public (int Width, int Height)? SizeOf(byte[] picture, PictureFormat format)
        => (format == PictureFormat.Heic ? HeifFile.SizeOf(picture) : null) ?? others.SizeOf(picture, format);

    /// <inheritdoc />
    /// <remarks>
    /// A codec keeps several whole pieces at once, about 75 MB each for 24 megapixels in ten bits, and two photos in one such
    /// piece had Android end the app on a Galaxy S24. In a phone's own small tiles they are nothing.
    /// </remarks>
    public long LargestPiece(byte[] picture, PictureFormat format) => format == PictureFormat.Heic ? HeifFile.LargestPiece(picture) : 0;

    /// <inheritdoc />
    public async Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
        => format == PictureFormat.Heic ? await Task.Run(() => _heic.Read(picture, ct), ct) ?? await ByAndroidAsync(picture, ct) : await others.DecodeAsync(picture, format, ct);

    /// <inheritdoc />
    /// <remarks>
    /// An HDR photo is never left to Android, which does not bring its light down as Trovolve does, or cannot read it. Nor is
    /// a damaged file, on which it is not the phone's codec that failed.
    /// </remarks>
    public async Task<DecodedPicture> DecodeAgainAsync(byte[] picture, PictureFormat format, CancellationToken ct)
    {
        try { return await DecodeAsync(picture, format, ct); }
        catch (FailedDecoderException) when (format == PictureFormat.Heic && !HeifFile.IsHdr(picture)) { return await ByAndroidAsync(picture, ct); }
    }

    private async Task<DecodedPicture> ByAndroidAsync(byte[] picture, CancellationToken ct)
    {
        var read = await others.DecodeAsync(picture, PictureFormat.Heic, ct);
        return read with { ReadBy = AndroidHeif, MatchesByPixels = false };
    }
}
