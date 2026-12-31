using Trovolve.Domain.Services;

namespace Trovolve.Domain.Repositories;

/// <summary>What a device's decoder made of the check pictures, kept beside the records of the photos it read.</summary>
/// <param name="Signatures">What it made of each (<see cref="ImageAnalysis.Signature"/>), by the picture's checksum.</param>
/// <param name="Changes">How many times it has been found to read otherwise than before, though its name stayed.</param>
/// <param name="TenBitsShut">Whether this phone's decoder was found not to read ten bits as it should.</param>
public sealed record DecoderReadings(IReadOnlyDictionary<string, byte[]> Signatures, int Changes = 0, bool TenBitsShut = false)
{
    /// <summary>Nothing kept yet.</summary>
    public static DecoderReadings None { get; } = new(new Dictionary<string, byte[]>());
}

/// <summary>Keeps what each decoder made of the check pictures, by which a change in one is noticed.</summary>
public interface IDecoderReadingStore
{
    /// <summary>What <paramref name="decoder"/> made of them, or <see cref="DecoderReadings.None"/> before it was first asked.</summary>
    Task<DecoderReadings> GetAsync(string decoder, CancellationToken ct);

    /// <summary>Keeps <paramref name="readings"/> of <paramref name="decoder"/> in place of those before.</summary>
    Task SaveAsync(string decoder, DecoderReadings readings, CancellationToken ct);
}
