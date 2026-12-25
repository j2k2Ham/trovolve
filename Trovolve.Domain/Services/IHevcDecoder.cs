namespace Trovolve.Domain.Services;

/// <summary>One picture coded in HEVC, as a HEIC holds each tile of a photo.</summary>
/// <param name="ParameterSets">What a decoder has to be told before the picture, each part after a start code (0, 0, 0, 1).</param>
/// <param name="Picture">The coded picture, each part after a start code too.</param>
/// <param name="Width">The width the file gives it, in pixels.</param>
/// <param name="Height">The height the file gives it.</param>
public sealed record HevcImage(byte[] ParameterSets, byte[] Picture, int Width, int Height);

/// <summary>
/// A picture as an HEVC decoder hands it back, before it has red, green and blue: how bright each pixel is, and two
/// numbers for the colour of each two by two of them (4:2:0), a byte each, row by row with nothing between the rows.
/// </summary>
/// <param name="Width">Its width: the one asked for, or more where the decoder works in larger steps.</param>
/// <param name="Height">Its height, as the width.</param>
/// <param name="Luma">The brightness: <paramref name="Width"/> × <paramref name="Height"/> bytes.</param>
/// <param name="Cb">How blue: half as many each way, rounded up.</param>
/// <param name="Cr">How red: as many as <paramref name="Cb"/>.</param>
public sealed record HevcPicture(int Width, int Height, byte[] Luma, byte[] Cb, byte[] Cr)
{
    /// <summary>A picture as systems keep one in memory (NV12): every row of brightness, then for each two rows one of colour, its two numbers side by side.</summary>
    /// <param name="width">The picture's width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="samples">The rows, all of one length, which may be longer than the picture is wide.</param>
    /// <exception cref="UnreadableImageException">There are fewer than the picture has.</exception>
    public static HevcPicture FromNv12(int width, int height, ReadOnlySpan<byte> samples)
    {
        int across = (width + 1) / 2, down = (height + 1) / 2, row = samples.Length / Math.Max(1, height + down);
        if (width <= 0 || height <= 0 || row < across * 2) throw new UnreadableImageException("The system's HEVC decoder handed back less than a picture.");
        byte[] luma = new byte[width * height], cb = new byte[across * down], cr = new byte[across * down];
        for (var y = 0; y < height; y++) samples.Slice(y * row, width).CopyTo(luma.AsSpan(y * width));
        for (var y = 0; y < down; y++)
        {
            var both = samples.Slice((height + y) * row, across * 2);
            for (var x = 0; x < across; x++) (cb[y * across + x], cr[y * across + x]) = (both[x * 2], both[x * 2 + 1]);
        }
        return new HevcPicture(width, height, luma, cb, cr);
    }
}

/// <summary>
/// The system's own HEVC decoder, which is all of a HEIC Trovolve leaves to the system (docs/adr/0003): Media Foundation's
/// on Windows. Trovolve has none of its own, and ships none.
/// </summary>
public interface IHevcDecoder
{
    /// <summary>What the person has to add before the system can decode any HEVC; null while it can, as on every system but Windows.</summary>
    SystemPart? Missing => null;

    /// <summary>Decodes the pictures one file holds, each handed back before the next is asked for.</summary>
    /// <param name="images">The coded pictures, all of one size and kind.</param>
    /// <param name="ct">Stops it between two pictures.</param>
    /// <returns>Each picture, in the same order.</returns>
    /// <exception cref="UnreadableImageException">One could not be decoded, or the system lacks the decoder, which the message says how to get.</exception>
    IEnumerable<HevcPicture> Decode(IEnumerable<HevcImage> images, CancellationToken ct);
}
