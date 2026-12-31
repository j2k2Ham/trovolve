using Trovolve.Domain.ValueObjects;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// The small pictures every program carries to notice a decoder that has changed (docs/adr/0003): a piece of one photo of the
/// public stand-in set as a HEIC and as a JPEG, and a piece of another in ten bits. Check/README.md says how they were made.
/// </summary>
public static class CheckPictures
{
    /// <summary>Those every device decodes as Trovolve starts, each held to what the device made of it before.</summary>
    public static IReadOnlyList<CheckPicture> All { get; } = [new("HEIC", Read("check.heic")), new("JPEG", Read("check.jpg"))];

    /// <summary>The one in ten bits, for a phone whose hardware reads them.</summary>
    public static byte[] TenBits { get; } = Read("check-10bit.heic");

    /// <summary>What every maker's hardware that was measured makes of <see cref="TenBits"/> (<see cref="Domain.Services.ImageAnalysis.Signature"/>).</summary>
    public static byte[] TenBitsReading { get; } = Read("check-10bit.reading");

    private static byte[] Read(string name)
    {
        using var stream = typeof(CheckPictures).Assembly.GetManifestResourceStream($"Trovolve.Infrastructure.Imaging.Check.{name}")!;
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
