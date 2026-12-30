namespace Trovolve.Domain.Imaging;

/// <summary>Shares a whole picture's pixels out over the processor's cores, for work on each pixel by itself.</summary>
internal static class PixelShares
{
    // How much of a picture a core takes at a time, in bytes: whole pixels, and enough that handing it out costs nothing.
    private const int Share = 3 << 17;

    /// <summary>What is done to some of a picture's pixels, where they are.</summary>
    /// <param name="rgb">The pixels: red, green and blue, a byte each.</param>
    internal delegate void Work(Span<byte> rgb);

    /// <summary>Does the work on every pixel.</summary>
    /// <param name="rgb">The picture's pixels: red, green and blue, a byte each.</param>
    /// <param name="work">The work, done on several parts at once.</param>
    /// <param name="ct">Stops it part way.</param>
    public static void Each(byte[] rgb, Work work, CancellationToken ct)
        => Parallel.For(0, (rgb.Length + Share - 1) / Share, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount, CancellationToken = ct },
            share => work(rgb.AsSpan(share * Share, Math.Min(Share, rgb.Length - share * Share))));
}
