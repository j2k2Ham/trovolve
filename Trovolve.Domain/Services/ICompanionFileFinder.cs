namespace Trovolve.Domain.Services;

/// <summary>Finds the sidecars and Live Photo videos that go wherever their picture goes.</summary>
public interface ICompanionFileFinder
{
    /// <summary>
    /// Files that exist only to accompany the given photo or video and would be left without a purpose if it
    /// were removed: its edit sidecars and, for a picture, its Live Photo video. Empty while anything else in
    /// the folder still uses them. Must be called while the file is still in place.
    /// </summary>
    /// <param name="path">The photo or video.</param>
    /// <param name="siblings">
    /// The other files in its folder that carry the item's name. The caller looks through the folder, once however many of
    /// its files are asked about: on an iPhone the library itself is read each time.
    /// </param>
    /// <param name="ct">Stops the reading of the files' identifiers.</param>
    Task<IReadOnlyList<string>> FindAmongAsync(string path, IReadOnlyList<string> siblings, CancellationToken ct);
}
