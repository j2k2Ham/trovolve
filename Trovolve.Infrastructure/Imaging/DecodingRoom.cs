using Trovolve.Domain.Services;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// How much may be decoded at once on a phone, which ends an app that takes too much memory. A picture decoded whole takes
/// memory by its size, 8 to 13 bytes a pixel through ImageIO, about 7 through Android's decoder and less through Trovolve's own
/// HEIC reader there but for a photo coded in one large piece (<see cref="IPictureDecoder.LargestPiece"/>), so ordinary photos
/// are decoded two at a time, a large one by itself, and one no phone could hold not at all.
/// </summary>
/// <param name="pixels">The pixels that may be decoded at once. One picture may have twice as many, by itself.</param>
public sealed class DecodingRoom(long pixels)
{
    /// <summary>
    /// What a phone may decode at once: two 24-megapixel photos or one of 48, in 400 to 650 MB. The largest an iPhone
    /// takes, a panorama of 63 megapixels, is decoded by itself.
    /// </summary>
    public const long OnAPhone = 50_000_000;

    /// <summary>The pixels that may be decoded at once.</summary>
    public long Pixels => pixels;

    // Room is counted a million pixels at a time.
    private const int Part = 1_000_000;

    private readonly int _parts = PartsOf(pixels);
    private readonly SemaphoreSlim _free = new(PartsOf(pixels));

    // One picture at a time gathers its room, so that a large one is not passed by smaller ones for ever.
    private readonly SemaphoreSlim _turn = new(1, 1);

    /// <summary>Does work on a picture of so many pixels once there is room for it.</summary>
    /// <param name="size">The picture's size in pixels.</param>
    /// <param name="work">What is done with it.</param>
    /// <param name="ct">Stops the wait.</param>
    /// <exception cref="UnreadableImageException">The picture is too large to decode here at all.</exception>
    public async Task<T> WithAsync<T>(long size, Func<Task<T>> work, CancellationToken ct)
    {
        if (size > pixels * 2)
            throw new UnreadableImageException($"The picture has {size / 1_000_000:N0} megapixels, more than this device has the memory to decode.");
        int needed = Math.Min(PartsOf(size), _parts), taken = 0;
        try
        {
            await _turn.WaitAsync(ct);
            try
            {
                for (; taken < needed; taken++) await _free.WaitAsync(ct);
            }
            finally
            {
                _turn.Release();
            }
            return await work();
        }
        finally
        {
            if (taken > 0) _free.Release(taken);
        }
    }

    private static int PartsOf(long pixels) => (int)Math.Max(1, (pixels + Part - 1) / Part);
}
