using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// Pictures decoded by the system (<see cref="IPictureDecoder"/>: Windows' own, ImageIO on a Mac, an iPhone or an iPad, or Android's)
/// and measured here, the same way whichever system decoded them: resized (<see cref="Pixels"/>), fingerprinted
/// (<see cref="ImageFingerprint"/>), and written as previews (<see cref="JpegWriter"/>).
/// </summary>
/// <param name="decoder">The system's decoder.</param>
/// <param name="labeler">What names what is in each picture, on a phone; null on a computer.</param>
/// <param name="room">How much may be decoded at once, on a phone; null on a computer, where the scan's own limit does.</param>
/// <param name="secondTry">
/// The clock to wait by before a picture that could not be decoded is tried once more, on a phone whose decoder fails now and
/// then on good pictures, as Android's does just after the phone has started; null where a failure is certain.
/// </param>
/// <param name="waits">
/// Why a picture that could not be decoded waits, on a phone (<see cref="PicturesThatWait"/>): null for one that is damaged, and
/// in place of it on a computer, where every one is unreadable but for want of a part of the system.
/// </param>
public sealed class PictureAnalyzer(IPictureDecoder decoder, IPictureLabeler? labeler = null, DecodingRoom? room = null, TimeProvider? secondTry = null,
    Func<byte[], PictureFormat, WaitingReason?>? waits = null) : IImageAnalyzer
{
    /// <summary>How long after a picture could not be decoded it is tried once more, where it is.</summary>
    public static readonly TimeSpan SecondTryAfter = TimeSpan.FromSeconds(3);

    /// <summary>The quality a preview is written at.</summary>
    public const int PreviewQuality = 82;

    /// <summary>The quality a picture a browser cannot show is written at, to be looked at whole.</summary>
    public const int ViewQuality = 88;

    /// <inheritdoc />
    public bool LabelsPictures => labeler is not null;

    /// <inheritdoc />
    public IReadOnlyCollection<string> DecoderNames => decoder.Names;

    /// <inheritdoc />
    public SystemPart? Missing => decoder.Missing;

    /// <inheritdoc />
    public Task<ImageAnalysis> AnalyzeAsync(Stream imageStream, CancellationToken ct) => MeasureAsync(imageStream, labeler, ct);

    /// <inheritdoc />
    public Task<ImageAnalysis> MeasureAsync(Stream imageStream, CancellationToken ct) => MeasureAsync(imageStream, null, ct);

    private async Task<ImageAnalysis> MeasureAsync(Stream imageStream, IPictureLabeler? named, CancellationToken ct)
    {
        var at = System.Diagnostics.Stopwatch.GetTimestamp();
        var (bytes, format) = await ReadAsync(imageStream, ct);
        Trial.Add(0, at);
        // Reduced once, at the size sharpness is measured at (ImageFingerprint.SharpnessEdge is WorkEdge); the preview and
        // the signature are made from it.
        var (width, height, work) = await DecodeAsync(bytes, format, ImageFingerprint.WorkEdge, ct);
        at = System.Diagnostics.Stopwatch.GetTimestamp();
        var thumbnail = PreviewOf(work);
        var sharpness = ImageFingerprint.Sharpness(work.Rgb, work.Width, work.Height);
        // Stretched to a square on purpose: aspect ratio is checked separately, and a fixed grid lets two signatures be compared cell by cell.
        var signature = Pixels.Resize(work.Rgb, work.Width, work.Height, ImageFingerprint.SignatureEdge, ImageFingerprint.SignatureEdge);
        at = Trial.Add(5, at);
        var labels = named is null ? null : await named.LabelsAsync(work, ct);
        Trial.Add(4, at);
        return new ImageAnalysis(width, height, format.ToString().ToUpperInvariant(), format == PictureFormat.Jpeg ? JpegQuality.Estimate(bytes) : null,
            ImageFingerprint.PerceptualHash(signature), work.MatchesByPixels ? signature : null, thumbnail, work.ReadBy ?? decoder.Names[0], sharpness, labels,
            // Told from the file, as ImageIO reads an HDR photo without a word of it.
            IsHdr: format == PictureFormat.Heic && HeifFile.IsHdr(bytes));
    }

    /// <inheritdoc />
    public async Task<byte[]> PreviewAsync(Stream imageStream, CancellationToken ct)
    {
        var (bytes, format) = await ReadAsync(imageStream, ct);
        // Through the size a scan measures at, as reduced in one step its bytes would not be the scan's.
        var (_, _, work) = await DecodeAsync(bytes, format, ImageFingerprint.WorkEdge, ct);
        return PreviewOf(work);
    }

    private static byte[] PreviewOf(DecodedPicture work)
    {
        var (across, down) = DecodedPicture.Fit(work.Width, work.Height, ImageFingerprint.ThumbnailEdge);
        return JpegWriter.Write(Pixels.Resize(work.Rgb, work.Width, work.Height, across, down), across, down, PreviewQuality);
    }

    /// <inheritdoc />
    public async Task<byte[]> RenderJpegAsync(Stream imageStream, int maxEdge, CancellationToken ct)
    {
        var (bytes, format) = await ReadAsync(imageStream, ct);
        var (_, _, picture) = await DecodeAsync(bytes, format, maxEdge, ct);
        return JpegWriter.Write(picture.Rgb, picture.Width, picture.Height, ViewQuality);
    }

    // The picture's full size, and the picture reduced. The whole one is let go of in here, before its room is given to another.
    private async Task<(int Width, int Height, DecodedPicture Reduced)> DecodeAsync(byte[] bytes, PictureFormat format, int maxEdge, CancellationToken ct)
    {
        var size = room is null || decoder.SizeOf(bytes, format) is not var (across, down) ? (long?)null : (long)across * down;
        // A picture decoded in one piece takes twice the room of one in small tiles, and at most all there is.
        if (size < room?.Pixels) size = Math.Clamp(2 * decoder.LargestPiece(bytes, format), size.Value, room.Pixels);
        if (secondTry is null) return await InRoom(() => DecodeOrSayWhy(decoder.DecodeAsync));
        if (await InRoom(DecodeOrNothing) is { } read) return read;
        // Its room is another picture's meanwhile.
        await Task.Delay(SecondTryAfter, secondTry, ct);
        return await InRoom(() => DecodeOrSayWhy(decoder.DecodeAgainAsync));

        // One too large is refused here, and not tried again: it is no smaller a moment later.
        Task<T> InRoom<T>(Func<Task<T>> work)
        {
            var at = System.Diagnostics.Stopwatch.GetTimestamp();
            return size is { } pixels ? room!.WithAsync(pixels, () => { Trial.Add(1, at); return work(); }, ct) : work();
        }

        async Task<(int, int, DecodedPicture)> Decode(Func<byte[], PictureFormat, CancellationToken, Task<DecodedPicture>> by)
        {
            var picture = await by(bytes, format, ct);
            if (picture.Whole is var (w, h)) return (w, h, picture);
            var at = System.Diagnostics.Stopwatch.GetTimestamp();
            var reduced = Reduced(picture, maxEdge, ct);
            Trial.Add(3, at);
            return (picture.Width, picture.Height, reduced);
        }

        // The last try. One too large to be given room never comes here: it is unreadable, whatever it is.
        async Task<(int, int, DecodedPicture)> DecodeOrSayWhy(Func<byte[], PictureFormat, CancellationToken, Task<DecodedPicture>> by)
        {
            try { return await Decode(by); }
            catch (UnreadableImageException ex) when (ex is not WaitingPictureException && waits?.Invoke(bytes, format) is { } reason)
            {
                throw new WaitingPictureException(reason, ex) { IsHdr = reason == WaitingReason.Hdr };
            }
        }

        async Task<(int, int, DecodedPicture)?> DecodeOrNothing()
        {
            try { return await Decode(decoder.DecodeAsync); }
            // One that waits for something the person has to add would only wait again.
            catch (UnreadableImageException ex) when (ex is not WaitingPictureException) { return null; }
        }
    }

    // The picture no larger than maxEdge on its long side, reduced here rather than by the decoder: one way for every
    // system, as a decoder's own reduction (WIC's scaler, a JPEG decoded at a fraction of its size) gives a picture its own
    // pixels, and the same picture decoded elsewhere would no longer measure alike.
    private static DecodedPicture Reduced(DecodedPicture picture, int maxEdge, CancellationToken ct)
    {
        if (Math.Max(picture.Width, picture.Height) <= maxEdge) return picture;
        var (across, down) = DecodedPicture.Fit(picture.Width, picture.Height, maxEdge);
        return picture with { Width = across, Height = down, Rgb = Pixels.Resize(picture.Rgb, picture.Width, picture.Height, across, down, ct) };
    }

    // The picture's bytes, and what its first bytes say it is: it is decoded as that and nothing else, so that a script,
    // a vector drawing or PostScript named .jpg is never handed to a reader of theirs.
    private static async Task<(byte[] Bytes, PictureFormat Format)> ReadAsync(Stream imageStream, CancellationToken ct)
    {
        imageStream.Position = 0;
        var copy = new MemoryStream();
        await imageStream.CopyToAsync(copy, ct);
        var bytes = copy.ToArray();
        // An empty file is a transfer that never finished.
        if (bytes.Length == 0) throw new UnreadableImageException("The file is empty.");
        var format = PictureSignature.Of(bytes.AsSpan(0, Math.Min(bytes.Length, PictureSignature.Needed)))
            ?? throw new UnreadableImageException("It is not a picture Trovolve reads: JPEG, PNG, GIF, BMP, TIFF, WebP or HEIC.");
        return (bytes, format);
    }
}
