namespace Trovolve.Domain.Services;

/// <summary>
/// Names what is in a picture, for Search: a phone's own recognition, which its app supplies (on an iPhone Apple's Vision).
/// Everything else about a picture is measured alike on every device. A computer has none.
/// </summary>
public interface IPictureLabeler
{
    /// <summary>What it sees in a picture, in lower case ("dog", "sport ball"); empty when it sees nothing it is sure of.</summary>
    /// <param name="picture">The picture, reduced to the size it is measured at (<see cref="ImageFingerprint.WorkEdge"/>).</param>
    /// <param name="ct">Stops the work.</param>
    /// <returns>The names, or null when it cannot tell yet, as while the phone is still fetching what it recognises with: the next scan then asks again.</returns>
    Task<IReadOnlyList<string>?> LabelsAsync(DecodedPicture picture, CancellationToken ct);
}
