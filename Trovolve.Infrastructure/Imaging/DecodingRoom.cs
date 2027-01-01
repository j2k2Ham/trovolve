using Trovolve.Domain.Services;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// How much may be decoded at once on a phone, which ends an app that takes too much memory. A picture decoded whole takes
/// memory by its size, 8 to 13 bytes a pixel through ImageIO, about 7 through Android's decoder and less through Trovolve's own
/// HEIC reader there but for a photo coded in one large piece (<see cref="IPictureDecoder.LargestPiece"/>), so ordinary photos
/// are decoded two or three at a time, a large one by itself, and one no phone could hold not at all.
/// </summary>
/// <param name="pixels">The pixels that may be decoded at once.</param>
/// <param name="largest">The most pixels one picture may have, decoded by itself; twice as many as at once where nothing is said.</param>
public sealed class DecodingRoom(long pixels, long? largest = null)
{
    /// <summary>
    /// What a phone may decode at once: two 24-megapixel photos or one of 48, in 400 to 650 MB. The largest an iPhone
    /// takes, a panorama of 63 megapixels, is decoded by itself.
    /// </summary>
    public const long OnAPhone = 50_000_000;

    /// <summary>
    /// What an iPhone or iPad with memory to spare may decode at once: three 24-megapixel photos, which takes some 300 MB
    /// more than two. Four were no quicker on an iPhone 18 Pro Max (issue #189).
    /// </summary>
    public const long OnARoomyIPhone = 75_000_000;

    // An iPhone 18 Pro Max, given 3.5 GB, was seen to take up to 2.3 of it with three at once: one given less than 3 has two.
    private const long Roomy = 3_000_000_000;

    /// <summary>The room on an iPhone or iPad. The largest picture it takes is the same however much memory there is, so that every one reads the same photos.</summary>
    /// <param name="memory">How many bytes iOS lets the app take as it starts; nought where it does not say, as in a simulator.</param>
    public static DecodingRoom OnAnIPhone(long memory) => new(memory >= Roomy ? OnARoomyIPhone : OnAPhone, OnAPhone * 2);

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
        if (size > (largest ?? pixels * 2))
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
