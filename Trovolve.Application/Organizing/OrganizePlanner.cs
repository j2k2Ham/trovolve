using System.Collections.Concurrent;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Application.Organizing;

/// <summary>
/// Where a set of files is to go: a folder, made new or already there. Inside it a file can be given a
/// subfolder of its own; one that is given none goes into a subfolder for its year when the folder is split so.
/// </summary>
public sealed record OrganizeDestination
{
    private static readonly char[] Unusable = ['<', '>', ':', '"', '|', '?', '*'];

    /// <summary>The folder the files go to, before any split by year.</summary>
    public string Folder { get; }

    /// <summary>A file given no subfolder of its own goes into a subfolder named for the year it was taken.</summary>
    public bool YearSplit { get; }

    /// <summary>A destination inside a folder that is there.</summary>
    /// <param name="basePath">The folder the new folder is made in.</param>
    /// <param name="folderName">The new folder's name; either slash makes subfolders.</param>
    /// <param name="direct">Put the files in the base folder itself, without a new folder.</param>
    /// <param name="yearSplit">Put each file given no subfolder into one named for its year.</param>
    /// <param name="files">Where the base folder is looked for.</param>
    /// <exception cref="ArgumentException">The destination cannot be used; the message says why.</exception>
    /// <exception cref="DirectoryNotFoundException">The base folder is not there.</exception>
    public OrganizeDestination(string? basePath, string? folderName, bool direct, bool yearSplit, IPhotoFileSystem files)
    {
        if (string.IsNullOrWhiteSpace(basePath) || !Path.IsPathFullyQualified(basePath)) throw new ArgumentException("Choose where the files go.");
        if (!files.FolderExists(basePath)) throw new DirectoryNotFoundException($"Folder not found: {basePath}");
        YearSplit = yearSplit;
        Folder = Path.GetFullPath(basePath);
        if (direct) return;

        var names = Names(folderName);
        if (names.Count == 0) throw new ArgumentException("Give the folder a name first.");
        Folder = names.Aggregate(Folder, Path.Combine);
    }

    // The folders a name stands for, outermost first; either slash in it makes a subfolder.
    private static List<string> Names(string? name)
    {
        // Windows drops dots and spaces from the end of a name; so does this, before anything is made.
        var names = (name ?? string.Empty).Split('\\', '/').Select(n => n.Trim().TrimEnd('.', ' ')).Where(n => n.Length > 0).ToList();
        // A name of dots alone has gone by now, so nothing here can lead out of the folder it is made in.
        if (names.Any(n => n.IndexOfAny(Unusable) >= 0 || n.Any(char.IsControl))) throw new ArgumentException("Folder names cannot contain < > : \" / | ? or *");
        return names;
    }

    /// <summary>A subfolder asked for a file, as it will be made inside the destination; null when none is asked for.</summary>
    /// <exception cref="ArgumentException">It cannot be used as the name of a folder.</exception>
    public static string? Subfolder(string? wanted)
    {
        var names = Names(wanted);
        return names.Count > 0 ? Path.Combine([.. names]) : null;
    }

    /// <summary>The folder a file goes to: its own subfolder when one is asked for, else its year's when the folder is split so.</summary>
    /// <param name="file">The file going.</param>
    /// <param name="subfolder">The subfolder asked for this file, if one was.</param>
    /// <exception cref="ArgumentException">The subfolder cannot be used as the name of a folder.</exception>
    public string FolderFor(LibraryFile file, string? subfolder = null)
        => Subfolder(subfolder) is { } inside ? Path.Combine(Folder, inside) : YearSplit ? Path.Combine(Folder, file.Date.Year.ToString("0000")) : Folder;
}

/// <summary>
/// The files of each folder by the item they belong to, read once for a folder however many of its files
/// are asked about. Only a file whose item has other files can have companions.
/// </summary>
internal sealed class SiblingIndex(IPhotoFileSystem files)
{
    private readonly Dictionary<string, ILookup<string, string>> _items = new(PhotoPath.Comparer);

    /// <summary>The other files in the file's folder that carry its item's name.</summary>
    /// <param name="path">The file.</param>
    /// <param name="stillThere">
    /// Leave out files that have gone since the folder was read: for a caller that moves files as it goes.
    /// </param>
    public IReadOnlyList<string> SiblingsOf(string path, bool stillThere = false)
    {
        var folder = Path.GetDirectoryName(path)!;
        if (!_items.TryGetValue(folder, out var items))
            _items[folder] = items = files.FilesIn(folder).ToLookup(PhotoNaming.ItemOf);
        return items[PhotoNaming.ItemOf(path)].Where(f => !PhotoPath.Comparer.Equals(f, path) && (!stillThere || files.FileExists(f))).ToList();
    }
}

/// <summary>A file that would move, and the folder it would go to.</summary>
/// <param name="File">The file.</param>
/// <param name="Folder">Where it would go.</param>
public sealed record PlannedFile(LibraryFile File, string Folder);

/// <summary>A file already in the folder another is going to, under that file's name or that name with a number.</summary>
/// <param name="File">The file already there.</param>
/// <param name="PlaceName">Where it was taken, in words, when it says.</param>
/// <param name="Identical">It holds the very same bytes as the file going there.</param>
public sealed record ExistingFile(LibraryFile File, string? PlaceName, bool Identical);

/// <summary>A file whose name is taken where it would go.</summary>
/// <param name="File">The file going.</param>
/// <param name="Existing">The files already there under its name or that name with a number, the very name first.</param>
/// <param name="NextFree">The name it would arrive under.</param>
public sealed record PlannedClash(LibraryFile File, IReadOnlyList<ExistingFile> Existing, string NextFree);

/// <summary>Where each file would go and which names are taken there; nothing has moved.</summary>
/// <param name="Destination">The folder the files would go to.</param>
/// <param name="Exists">That folder is there already.</param>
/// <param name="Items">The files that would move, each with its folder.</param>
/// <param name="Clashes">The files whose names are taken; each lists at least the file that has the very name.</param>
/// <param name="Taken">Every file name in each folder files are going to.</param>
/// <param name="Companions">Live Photo videos and edit files that would be left behind unless brought along.</param>
public sealed record OrganizePlan(
    string Destination, bool Exists, IReadOnlyList<PlannedFile> Items, IReadOnlyList<PlannedClash> Clashes,
    IReadOnlyDictionary<string, List<string>> Taken, int Companions);

/// <summary>Works out where each file would go and which names are already taken there. Nothing is moved.</summary>
public sealed class OrganizePlanner
{
    private readonly OrganizeLibrary _library;
    private readonly ICompanionFileFinder _companions;
    private readonly PlaceLookup _places;
    private readonly IPhotoFileSystem _files;

    /// <summary>Plans over the files Organize knows.</summary>
    public OrganizePlanner(OrganizeLibrary library, ICompanionFileFinder companions, PlaceLookup places, IPhotoFileSystem files)
    {
        _library = library;
        _companions = companions;
        _places = places;
        _files = files;
    }

    /// <summary>Where each file would go, which names are taken there, and what would be left behind.</summary>
    /// <param name="destination">Where the files would go.</param>
    /// <param name="fileIds">The files, by id.</param>
    /// <param name="subfolders">A subfolder of the destination for each file, in the order of the files; none for a file leaves it to the destination. Null for none at all.</param>
    /// <param name="ct">Stops the planning.</param>
    public async Task<OrganizePlan> PlanAsync(OrganizeDestination destination, IReadOnlyList<string> fileIds, IReadOnlyList<string?>? subfolders, CancellationToken ct)
    {
        // Each file is taken as the listing last saw it. Asking the disk about thousands of files again takes
        // long on a slow or busy disk, and whether a file is still there is settled when it is moved.
        var found = new PlannedFile?[fileIds.Count];
        await Parallel.ForEachAsync(Enumerable.Range(0, fileIds.Count), ct, async (i, token) =>
        {
            // A file nothing is known of, or already in the folder it would go to, has nowhere to be moved.
            if ((_library.Recall(fileIds[i]) ?? await _library.FindAsync(fileIds[i], token)) is not { } file) return;
            var folder = destination.FolderFor(file, subfolders?.ElementAtOrDefault(i));
            if (!PhotoPath.Comparer.Equals(file.Folder, folder)) found[i] = new PlannedFile(file, folder);
        });
        var items = found.OfType<PlannedFile>().ToList();

        var taken = new Dictionary<string, TakenNames>(PhotoPath.Comparer);
        foreach (var folder in items.Select(i => i.Folder).Distinct(PhotoPath.Comparer).Where(_files.FolderExists))
            taken[folder] = new TakenNames(_files.FilesIn(folder).Select(f => Path.GetFileName(f)!));

        // What has each name taken is looked at several files at a time: a second backup going where the first went can
        // find thousands of its names there, each to be read.
        var wanted = items.Where(i => taken.TryGetValue(i.Folder, out var names) && names.Has(i.File.Name)).ToList();
        var there = new List<ExistingFile>[wanted.Count];
        await Parallel.ForEachAsync(Enumerable.Range(0, wanted.Count), new ParallelOptions { MaxDegreeOfParallelism = OrganizeLibrary.ReadersAtOnce, CancellationToken = ct }, async (i, token) =>
        {
            var (file, folder) = wanted[i];
            there[i] = [];
            foreach (var name in taken[folder].FamilyOf(file.Name))
            {
                // Gone since the folder was read: its name is free again.
                if (await _library.DescribeAsync(Path.Combine(folder, name), token) is not { } existing) { taken[folder].Gone(name); continue; }
                // Files of different sizes cannot be the same; only equal sizes are worth reading through.
                var identical = existing.SizeBytes == file.SizeBytes && await SameBytesAsync(existing, file, token);
                there[i].Add(new ExistingFile(existing, _places.Describe(existing.Details.Latitude, existing.Details.Longitude), identical));
            }
        });
        // Told once every name has been looked at, so that a number is free whichever file was looked at first.
        var clashes = wanted.Zip(there).Where(w => taken[w.First.Folder].Has(w.First.File.Name))
            .Select(w => new PlannedClash(w.First.File, w.Second, NameRules.NextFree(w.First.File.Name, taken[w.First.Folder].Has))).ToList();

        // Live Photo videos and edit files that would be left behind, not counting any that are going anyway.
        var going = items.Select(i => i.File.Path).ToHashSet(PhotoPath.Comparer);
        var siblings = new SiblingIndex(_files);
        var withSiblings = items.Select(i => (i.File.Path, Siblings: siblings.SiblingsOf(i.File.Path))).Where(i => i.Siblings.Count > 0).ToList();
        var left = new ConcurrentBag<string>();
        await Parallel.ForEachAsync(withSiblings, ct, async (i, token) =>
        {
            foreach (var companion in await _companions.FindAmongAsync(i.Path, i.Siblings, token)) left.Add(companion);
        });
        var companions = left.Where(c => !going.Contains(c)).Distinct(PhotoPath.Comparer).Count();

        return new OrganizePlan(destination.Folder, _files.FolderExists(destination.Folder), items, clashes, taken.ToDictionary(t => t.Key, t => t.Value.Still(), PhotoPath.Comparer), companions);
    }

    /// <summary>The names in a folder that files are going to, found without going through them all for each file.</summary>
    private sealed class TakenNames
    {
        private readonly List<string> _names;
        // Each name under itself, and a numbered one under the name it was made from as well.
        private readonly ILookup<string, string> _families;
        private readonly ConcurrentDictionary<string, bool> _gone = new(PhotoPath.Comparer);

        /// <summary>The names, as the folder lists them.</summary>
        public TakenNames(IEnumerable<string> names)
        {
            _names = [.. names];
            _families = _names.Select(n => (Of: n, Name: n)).Concat(_names.Select(n => (Of: NameRules.WithoutNumber(n)!, Name: n)).Where(n => n.Of is not null))
                .ToLookup(n => n.Of, n => n.Name, PhotoPath.Comparer);
        }

        /// <summary>Whether a file there has this name.</summary>
        public bool Has(string name) => !_gone.ContainsKey(name) && _families[name].Contains(name, PhotoPath.Comparer);

        /// <summary>The name and the same name with a number: the very name first, then the numbered ones in the order of their numbers.</summary>
        public IEnumerable<string> FamilyOf(string name) => _families[name].OrderBy(n => n.Length).ThenBy(n => n, StringComparer.OrdinalIgnoreCase);

        /// <summary>The file with this name is no longer there.</summary>
        public void Gone(string name) => _gone[name] = true;

        /// <summary>The names still there, as the folder lists them.</summary>
        public List<string> Still() => [.. _names.Where(n => !_gone.ContainsKey(n))];
    }

    /// <summary>Whether two files hold the same bytes; false when either has gone or cannot be opened.</summary>
    private async Task<bool> SameBytesAsync(LibraryFile one, LibraryFile other, CancellationToken ct)
    {
        try { return await _library.HashAsync(one, ct) == await _library.HashAsync(other, ct); }
        // One of them has gone or cannot be opened: they are not known to be the same.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}
