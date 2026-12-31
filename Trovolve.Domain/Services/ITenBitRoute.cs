namespace Trovolve.Domain.Services;

/// <summary>
/// A phone's own hardware as the way photos in ten bits are read. Nobody has measured every chip, so what it makes of a
/// picture in ten bits is held to what every maker's that was measured made of it (docs/adr/0003).
/// </summary>
public interface ITenBitRoute
{
    /// <summary>Whether this phone says it has such hardware.</summary>
    bool IsThere { get; }

    /// <summary>Whether photos in ten bits are kept from it, as on a phone without any.</summary>
    bool IsShut { get; set; }

    /// <summary>How far, in grey levels, it reads the check picture from what the makers' that were measured gave, whether it is shut or not.</summary>
    /// <exception cref="UnreadableImageException">It could not read the picture.</exception>
    Task<double> ApartAsync(CancellationToken ct);
}
