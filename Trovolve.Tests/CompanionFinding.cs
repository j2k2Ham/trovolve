using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests;

/// <summary>What goes with a photo, for a test that has not looked through its folder itself.</summary>
internal static class CompanionFinding
{
    /// <summary>Looks through the photo's folder on the disk for the other files of its name, and asks which go with it.</summary>
    public static Task<IReadOnlyList<string>> FindForAsync(this ICompanionFileFinder finder, string path, CancellationToken ct)
        => finder.FindAmongAsync(path, [.. TestFiles.Disk.FilesIn(Path.GetDirectoryName(path)!).Where(f => PhotoNaming.ItemOf(f) == PhotoNaming.ItemOf(path) && !PhotoPath.Comparer.Equals(f, path))], ct);
}
