using System.Runtime.InteropServices;
using Trovolve.Application.Scanning.Interfaces;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Application.Scanning.Services;

/// <summary>
/// Finds the copies and look-alikes among the photos scans have recorded, and keeps the answer until a record
/// changes.
/// </summary>
public class DuplicateAnalysisService : IDuplicateAnalysisService
{
    private readonly IPhotoRepository _repo;
    private readonly PhotoRanking _ranking;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private (long Version, DuplicateAnalysis Analysis)? _cached;

    /// <summary>Finds them among the records in <paramref name="repo"/>.</summary>
    /// <param name="repo">What scans recorded.</param>
    /// <param name="ranking">Which copy of a picture is the best to keep; the usual ranking when none is given.</param>
    public DuplicateAnalysisService(IPhotoRepository repo, PhotoRanking? ranking = null)
    {
        _repo = repo;
        _ranking = ranking ?? new PhotoRanking();
    }

    /// <inheritdoc />
    public async Task<DuplicateAnalysis> GetAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            // The version is read first: a change made while analysing leaves the cache stale, never wrongly fresh.
            var version = _repo.Version;
            if (_cached is { } cached && cached.Version == version) return cached.Analysis;
            var photos = await _repo.GetAllAsync(ct);
            // Never on the caller's thread: on an iPhone that may be the main one, whose screen would stand still meanwhile.
            var analysis = await Task.Run(() => Analyze(photos, _ranking, ct: ct), ct);
            _cached = (version, analysis);
            return analysis;
        }
        finally { _gate.Release(); }
    }

    /// <summary>
    /// Groups the photos: identical files and confirmed copies around the best of them, then look-alikes among
    /// the photos kept. Each photo is in one group of each kind at most.
    /// </summary>
    /// <param name="photos">The photos to group.</param>
    /// <param name="ranking">Which copy is the best to keep; the usual ranking when none is given.</param>
    /// <param name="atOnce">How many pictures are compared with the rest at once; 0 for one on each of the processor's cores. The answer is the same.</param>
    /// <param name="ct">Stops the grouping part way, with nothing to show for it.</param>
    public static DuplicateAnalysis Analyze(IReadOnlyList<Photo> photos, PhotoRanking? ranking = null, int atOnce = 0, CancellationToken ct = default)
    {
        var bestFirst = (ranking ?? new PhotoRanking()).BestFirst;

        // A Live Photo's video belongs to its picture and goes wherever the picture goes. Matched on its own
        // it could be removed as a copy in one folder while its twin is removed with its picture in another.
        var livePictures = photos.Where(p => !p.IsVideo && p.LivePhotoId is not null).Select(LivePhotoKey).ToHashSet();

        // Identical files are one picture; the best of them stands for the rest when comparing pictures.
        var units = photos
            .Where(p => !string.IsNullOrWhiteSpace(p.ContentHash))
            .Where(p => !(p.IsVideo && p.LivePhotoId is not null && livePictures.Contains(LivePhotoKey(p))))
            .GroupBy(p => p.ContentHash!, StringComparer.OrdinalIgnoreCase)
            .Select(g => new Unit(g.OrderBy(p => p, bestFirst).ToList()))
            // A HEIC this device cannot read is the original of any JPEG matched with it, whatever format is preferred, so it
            // comes first and claims them.
            .OrderBy(u => u.Best.Waiting is null)
            .ThenBy(u => u.Best, bestFirst)
            .ToList();

        var links = FindLinks(units, atOnce > 0 ? atOnce : Environment.ProcessorCount, ct);

        // Best first, each unclaimed picture becomes a keeper and claims the unclaimed pictures confirmed
        // against it. Whatever is claimed was therefore compared with the very photo that is kept, and is
        // never better than it. What matches only a JPEG claimed by its details is left alone for that reason:
        // nobody can tell whether it shows what the HEIC does.
        var duplicates = new List<DuplicateGroup>();
        var keepers = new List<int>();
        var claimed = new bool[units.Count];
        for (int i = 0; i < units.Count; i++)
        {
            if (claimed[i]) continue;
            claimed[i] = true;
            keepers.Add(i);
            var keeper = units[i].Best;
            var members = units[i].Photos.Skip(1).Select(p => new DuplicateMember(p, MatchKind.Identical, 0, 0)).ToList();
            foreach (var (other, verdict) in links[i])
            {
                if (claimed[other] || verdict.Kind == MatchKind.Similar) continue;
                claimed[other] = true;
                members.AddRange(units[other].Photos.Select(p => new DuplicateMember(p, verdict.Kind, verdict.HashDistance, verdict.Difference)));
            }
            if (members.Count > 0) duplicates.Add(new DuplicateGroup(keeper, members));
        }

        // Look-alikes are gathered the same way among the keepers only; a photo already set to go
        // with its keeper is not offered again.
        var similar = new List<DuplicateGroup>();
        var isKeeper = new bool[units.Count];
        foreach (var k in keepers) isKeeper[k] = true;
        var grouped = new bool[units.Count];
        foreach (var i in keepers)
        {
            if (grouped[i]) continue;
            var members = new List<DuplicateMember>();
            foreach (var (other, verdict) in links[i])
            {
                if (!isKeeper[other] || grouped[other]) continue;
                grouped[other] = true;
                members.Add(new DuplicateMember(units[other].Best, MatchKind.Similar, verdict.HashDistance, verdict.Difference));
            }
            if (members.Count == 0) continue;
            grouped[i] = true;
            similar.Add(new DuplicateGroup(units[i].Best, members));
        }

        return new DuplicateAnalysis(
            duplicates.OrderByDescending(g => g.ReclaimableBytes).ToList(),
            similar.OrderByDescending(g => g.Members.Count).ToList());
    }

    // Both halves of a Live Photo sit in one folder, share a name and carry the same identifier.
    private static (string Folder, string Item, string Id) LivePhotoKey(Photo p)
    {
        // A record holding a bare file name has no folder to spell out in full.
        var folder = Path.GetDirectoryName(p.SourcePath);
        return (string.IsNullOrEmpty(folder) ? string.Empty : PhotoPath.Key(folder), PhotoNaming.ItemOf(p.FileName), p.LivePhotoId!.ToUpperInvariant());
    }

    // Every pair of pictures whose hashes are close, checked directly, and every JPEG made from a HEIC that waits. links[i]
    // holds the pictures matched with i, best first; a JPEG's do not hold such a HEIC, as the JPEG is never the one to stay.
    private static List<(int Other, PhotoMatcher.Verdict Verdict)>[] FindLinks(List<Unit> units, int atOnce, CancellationToken ct)
    {
        // The pictures that can be compared, side by side in memory, as every one's hash is held against every other's.
        var pictures = new List<int>(units.Count);
        var hashes = new List<ulong>(units.Count);
        for (int i = 0; i < units.Count; i++)
        {
            if (units[i].Best.Signature is null || !PhotoMatcher.TryParseHash(units[i].Best.PerceptualHash, out var hash)) continue;
            pictures.Add(i);
            hashes.Add(hash);
        }

        // Each picture against those after it, on every core, each keeping its own matches so that none waits for another.
        var matches = new List<(int Other, PhotoMatcher.Verdict Verdict)>[pictures.Count];
        Parallel.For(0, pictures.Count, new ParallelOptions { MaxDegreeOfParallelism = atOnce, CancellationToken = ct }, a =>
        {
            matches[a] = [];
            var all = CollectionsMarshal.AsSpan(hashes);
            var best = units[pictures[a]].Best;
            for (int b = a + 1; b < all.Length; b++)
            {
                if (PhotoMatcher.HashDistance(all[a], all[b]) > PhotoMatcher.CandidateBits) continue;
                // One picture can look like thousands of others, as blank ones do, so each comparison can be the last.
                ct.ThrowIfCancellationRequested();
                if (PhotoMatcher.Compare(best, units[pictures[b]].Best) is { } verdict) matches[a].Add((pictures[b], verdict));
            }
        });

        // Put together in the pictures' own order, so that the groups are the same whichever core finished first.
        var links = new List<(int, PhotoMatcher.Verdict)>[units.Count];
        for (int i = 0; i < links.Length; i++) links[i] = [];
        for (int a = 0; a < matches.Length; a++)
            foreach (var (other, verdict) in matches[a])
            {
                links[pictures[a]].Add((other, verdict));
                links[other].Add((pictures[a], verdict));
            }
        var ofOneCapture = Enumerable.Range(0, units.Count).ToLookup(i => CaptureOf(units[i].Best));
        // Those that wait come first.
        for (int i = 0; i < units.Count && units[i].Best.Waiting is not null; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (CaptureOf(units[i].Best) is not { } capture) continue;
            foreach (var j in ofOneCapture[capture])
                if (PhotoMatcher.IsMadeFrom(units[i].Best, units[j].Best)) links[i].Add((j, new(MatchKind.ByDetails, 0, 0)));
        }
        return links;
    }

    // What the files of one capture have in common; null for a photo that says nothing of its own. Thousands of photos that
    // name no capture can say the same of themselves, so the moment they were taken stands for the name.
    private static (CaptureDetails Details, DateTime? Taken)? CaptureOf(Photo photo) => photo.Details switch
    {
        null => null,
        { PhotoIdentifier: not null } named => (named, null),
        var unnamed => photo.TakenOn is { } taken ? (unnamed, taken) : null,
    };

    // Identical files, best first: the first stands for them all when pictures are compared.
    private sealed class Unit(List<Photo> photos)
    {
        /// <summary>The identical files, best first.</summary>
        public List<Photo> Photos { get; } = photos;
        /// <summary>The one that stands for them all.</summary>
        public Photo Best => Photos[0];
    }
}
