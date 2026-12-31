using System.Collections.Concurrent;
using Trovolve.Application.Scanning.Interfaces;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Application.Scanning.Services;

/// <summary>
/// Scans folders for pictures and videos: hashes each file, measures each picture, reads what each says about
/// itself, and keeps one record per file. A file unchanged since an earlier scan is skipped.
/// </summary>
public class ScanExecutionService : IScanExecutionService
{
    /// <summary>
    /// Raised whenever a scan starts recording something new about a file. Records written by an earlier
    /// version are read again rather than trusted as "unchanged".
    /// </summary>
    public const int AnalysisVersion = 6;

    /// <summary>
    /// Whether a record is out of date, so that the next scan reads its file again: an earlier version of the scan wrote it,
    /// its picture was read in a way <paramref name="analyzer"/> no longer reads by, as when the library is now on another chip,
    /// or it waited for a part of the system that is there now. One that waits for good is tried again only once its file changes,
    /// or the app has other ways of reading pictures than those that refused it, as after an update that reads more.
    /// </summary>
    /// <param name="record">What a scan recorded.</param>
    /// <param name="analyzer">What reads pictures here now.</param>
    public static bool IsOutOfDate(Photo record, IImageAnalyzer analyzer)
        => record.AnalysisVersion != AnalysisVersion || (record.ReadBy is { } name && !analyzer.DecoderNames.Contains(name))
            || (record.Waiting is { } why && (why == WaitingReason.Hevc ? analyzer.Missing is null : record.TriedBy != Ways(analyzer)));

    /// <summary>
    /// How pictures are read here now, "6 Windows": the version of the scan's measures and the decoder's names. It changes
    /// whenever records go out of date, so that the page says so once for each change.
    /// </summary>
    public static string ReadsAs(IImageAnalyzer analyzer) => $"{AnalysisVersion} {Ways(analyzer)}";

    // Every way there is of reading pictures here, by name.
    private static string Ways(IImageAnalyzer analyzer) => string.Join(", ", analyzer.DecoderNames);

    private readonly IPhotoRepository _repo;
    private readonly IImageHashingService _hash;
    private readonly IImageAnalyzer _analyzer;
    private readonly IPhotoMetadataExtractor _meta;
    private readonly IThumbnailStore _thumbnails;
    private readonly IScanProgressStore _progress;
    private readonly IPhotoFileSystem _files;
    // What a phone's photo library keeps of each file itself, null where the files' own records are all there is.
    private readonly ILibraryDetails? _library;
    private readonly IScanLogSink? _log;
    private readonly IScanHistory? _history;
    private readonly TimeProvider _time;
    private readonly int _parallelism;

    /// <summary>Scans with the services given.</summary>
    /// <param name="repo">Where each file's record is kept.</param>
    /// <param name="hash">Hashes a file's bytes, to tell identical files.</param>
    /// <param name="analyzer">Decodes and measures a picture.</param>
    /// <param name="meta">Reads when and where a file was taken.</param>
    /// <param name="thumbnails">Keeps each picture's preview.</param>
    /// <param name="progress">Where how far the scan has got is kept.</param>
    /// <param name="files">Where the photos are kept.</param>
    /// <param name="log">Where what the scan does is written, if anywhere.</param>
    /// <param name="parallelism">How many files are read at once; 0 for a number that suits this machine.</param>
    /// <param name="history">Where what each scan took is kept, so that the next can say how long it will be.</param>
    /// <param name="time">The clock; the system's when none is given.</param>
    public ScanExecutionService(IPhotoRepository repo, IImageHashingService hash, IImageAnalyzer analyzer, IPhotoMetadataExtractor meta,
        IThumbnailStore thumbnails, IScanProgressStore progress, IPhotoFileSystem files, IScanLogSink? log = null, int parallelism = 0,
        IScanHistory? history = null, TimeProvider? time = null)
    {
        _repo = repo; _hash = hash; _analyzer = analyzer; _meta = meta; _thumbnails = thumbnails; _progress = progress; _files = files; _log = log;
        _library = files as ILibraryDetails;
        _history = history;
        _time = time ?? TimeProvider.System;
        // Each decoded image is held in memory, so the number in flight is capped.
        _parallelism = parallelism > 0 ? parallelism : Math.Clamp(Environment.ProcessorCount - 2, 1, 8);
    }

    /// <inheritdoc />
    public async Task<ScanSummary> RunAsync(ScanRequest request, string instanceId, CancellationToken ct)
    {
        _progress.ScanStarted(instanceId);
        var startedUtc = _time.GetUtcNow().UtcDateTime;
        var began = _time.GetTimestamp();
        try
        {
            // Without this check a mistyped folder would look like an empty one and every record would be pruned.
            var missing = new[] { request.PrimaryPath, request.SecondaryPath }
                .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p) && !_files.FolderExists(p));
            if (string.IsNullOrWhiteSpace(request.PrimaryPath) || missing is not null)
            {
                _log?.Log(instanceId, "Error", $"Scan not started: folder not found: {missing ?? "(none given)"}");
                return new ScanSummary(0, 0, 0, 0, 0);
            }

            // The names the decoder goes by are to be the same from the first record to the last.
            await _analyzer.CheckedAsync(ct);

            // Only once the folders are known to be there: a mistyped path must not cost the earlier results.
            if (request.StartOver)
            {
                var forgotten = await _repo.ClearAsync(ct);
                await _thumbnails.ClearAsync(ct);
                _log?.Log(instanceId, "Info", $"Starting over: forgot {forgotten} files recorded by earlier scans");
            }

            // A file reachable from both folders is scanned once, as part of the primary set.
            var claimed = new HashSet<string>(StringComparer.Ordinal);
            var primary = Enumerate(request.PrimaryPath, request.Recursive, claimed);
            var secondary = string.IsNullOrWhiteSpace(request.SecondaryPath) ? [] : Enumerate(request.SecondaryPath, request.Recursive, claimed);
            _progress.SetTotals(instanceId, primary.Count, secondary.Count);
            _log?.Log(instanceId, "Info", $"Scanning {primary.Count + secondary.Count} files");

            // What a file took to read in earlier scans says how long this one will be: that much for each
            // file it has not seen before, or whose record is out of date. The rest are mostly skipped, in next to no time.
            if (_history is not null)
            {
                var seen = (await _repo.GetAllAsync(ct)).Where(p => !IsOutOfDate(p, _analyzer)).Select(p => PhotoPath.Key(p.SourcePath)).ToHashSet();
                await ExpectAsync(instanceId, _history, primary.Concat(secondary).Count(f => !seen.Contains(PhotoPath.Key(f))), ct);
            }

            // Identical files have identical sizes, so a video whose size no other video shares cannot have a
            // duplicate. Only the others are read in full; videos are large and most of them are unique.
            var sharedVideoSizes = primary.Concat(secondary).Where(MediaFiles.IsVideo)
                .GroupBy(SizeOf).Where(g => g.Key > 0 && g.Count() > 1).Select(g => g.Key).ToHashSet();

            var run = new Run(instanceId, primary.Count + secondary.Count, sharedVideoSizes);
            await ProcessAsync(primary, request.PrimaryPath, PhotoSet.Primary, run, ct);
            await ProcessAsync(secondary, request.SecondaryPath!, PhotoSet.Secondary, run, ct);

            var stale = (await _repo.GetAllAsync(ct)).Select(p => p.Id).Where(id => !run.Touched.ContainsKey(id)).ToList();
            if (stale.Count > 0) await _repo.DeleteAllAsync(stale, ct);

            var summary = new ScanSummary(run.Total, run.Analyzed, run.Unchanged, run.Unreadable, stale.Count, run.Waiting.Values.Sum());
            // Said once for all of a kind: a library may hold thousands.
            foreach (var (reason, photos) in run.Waiting.OrderBy(w => w.Key)) _log?.Log(instanceId, "Warn", WaitingLine(reason, photos));
            _log?.Log(instanceId, "Info",
                $"Scan complete: {summary.Analyzed} analyzed, {summary.Unchanged} unchanged, {summary.Waiting} waiting, {summary.Unreadable} unreadable, {summary.Pruned} no longer present");
            if (_history is not null)
                await _history.AddAsync(new ScanRecord
                {
                    StartedUtc = startedUtc, Seconds = _time.GetElapsedTime(began).TotalSeconds,
                    Total = summary.Total, Read = summary.Total - summary.Unchanged, Unchanged = summary.Unchanged
                }, ct);
            return summary;
        }
        finally
        {
            _progress.ScanCompleted(instanceId);
        }
    }

    /// <inheritdoc />
    public async Task ReadWaitingAsync(string instanceId, CancellationToken ct)
    {
        _progress.ScanStarted(instanceId, onlyWaiting: true);
        try
        {
            await _analyzer.CheckedAsync(ct);
            var waiting = (await _repo.GetAllAsync(ct)).Where(p => p.Waiting == WaitingReason.Hevc).ToList();
            var primary = waiting.Count(p => p.Set == PhotoSet.Primary);
            _progress.SetTotals(instanceId, primary, waiting.Count - primary);
            _log?.Log(instanceId, "Info", $"Reading {Photos(waiting.Count)} that waited");
            if (_history is not null) await ExpectAsync(instanceId, _history, waiting.Count, ct);

            // Only pictures wait, so there are no videos to compare the sizes of.
            var run = new Run(instanceId, waiting.Count, [], onlyWaiting: true);
            foreach (var folder in waiting.GroupBy(p => (p.ScanRoot, p.Set)))
                await ProcessAsync([.. folder.Select(p => p.SourcePath)], folder.Key.ScanRoot, folder.Key.Set, run, ct);

            // Said once for them all, as a disk that has been unplugged may have held thousands.
            if (run.PassedOver > 0) _log?.Log(instanceId, "Warn", $"{Photos(run.PassedOver)} passed over: moved or gone since the last scan. Scan again to find any that moved.");
            _log?.Log(instanceId, "Info", $"Finished: {run.Total - run.Waiting.Values.Sum() - run.Unreadable - run.PassedOver} read, {run.Waiting.Values.Sum()} still waiting, {run.Unreadable} unreadable, {run.PassedOver} passed over");
        }
        finally
        {
            _progress.ScanCompleted(instanceId);
        }
    }

    private static string Photos(int count) => count == 1 ? "1 iPhone photo" : $"{count:N0} iPhone photos";

    // How long so many files should take to read, by what earlier scans took.
    private async Task ExpectAsync(string instanceId, IScanHistory history, int files, CancellationToken ct)
        => _progress.Expect(instanceId, ScanEstimate.SecondsPerFileRead(await history.RecentAsync(10, ct)) * files);

    private static string WaitingLine(WaitingReason reason, int photos)
    {
        var (one, more) = reason switch
        {
            WaitingReason.Camera => ("photo from a camera can't", "photos from a camera can't"),
            WaitingReason.Hdr => ("HDR photo can't", "HDR photos can't"),
            WaitingReason.Tiff => ("TIFF picture can't", "TIFF pictures can't"),
            _ => ("iPhone photo waits", "iPhone photos wait"),
        };
        var why = reason == WaitingReason.Hevc ? "for HEVC Video Extensions" : "be read on this device";
        return photos == 1 ? $"1 {one} {why}. Exact copies of it are still found." : $"{photos:N0} {more} {why}. Exact copies of them are still found.";
    }

    // A file gone since the folder was listed has no size another can share.
    private long SizeOf(string file) => _files.Describe(file)?.Length ?? -1;

    private List<string> Enumerate(string root, bool recursive, HashSet<string> claimed)
        => PhotoFileEnumerator.Enumerate(_files, root, recursive).Where(f => claimed.Add(PhotoPath.Key(f))).ToList();

    private Task ProcessAsync(List<string> files, string? root, PhotoSet set, Run run, CancellationToken ct)
        => Parallel.ForEachAsync(files, new ParallelOptions { MaxDegreeOfParallelism = _parallelism, CancellationToken = ct }, async (file, token) =>
        {
            try
            {
                await ProcessFileAsync(file, root, set, run, token);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Interlocked.Increment(ref run.Unreadable);
                _log?.Log(run.InstanceId, "Warn", $"Could not read {file}: {ex.Message}");
                // The file is there but could not be opened this time; an earlier record of it stays.
                if (await _repo.GetByPathAsync(file, token) is { } known) run.Touched[known.Id] = true;
            }
            _progress.IncrementProcessed(run.InstanceId, set == PhotoSet.Primary);
            var done = Interlocked.Increment(ref run.Done);
            if (done % 100 == 0) _log?.Log(run.InstanceId, "Info", $"Processed {done}/{run.Total} files");
        });

    private async Task ProcessFileAsync(string file, string? root, PhotoSet set, Run run, CancellationToken ct)
    {
        if (run.OnlyWaiting && (_files.Describe(file) is null || await _repo.GetByPathAsync(file, ct) is null))
        {
            Interlocked.Increment(ref run.PassedOver);
            return;
        }
        var info = _files.Describe(file) ?? throw new FileNotFoundException("The file is no longer there.", file);
        var isVideo = MediaFiles.IsVideo(file);
        // An empty file (a transfer that never completed) is the same as every other empty file without
        // being a copy of any of them, so it is recorded but never matched.
        var needsHash = info.Length > 0 && (!isVideo || run.SharedVideoSizes.Contains(info.Length));
        var existing = await _repo.GetByPathAsync(file, ct);
        if (existing is not null && !IsOutOfDate(existing, _analyzer)
            && existing.FileSizeBytes == info.Length && existing.FileModifiedUtc == info.ModifiedUtc
            && (existing.ContentHash is not null || !needsHash)
            // A phone that labels pictures reads once more a picture measured before it did.
            && (IsLabelled(existing) || isVideo || existing.PerceptualHash is null))
        {
            if (existing.Set != set || existing.ScanRoot != root)
            {
                existing.Set = set;
                existing.ScanRoot = root;
                await _repo.AddOrUpdateAsync(existing, ct);
            }
            run.Touched[existing.Id] = true;
            Interlocked.Increment(ref run.Unchanged);
            if (existing.Waiting is { } reason) run.Waits(reason);
            if (existing.PerceptualHash is not null) _progress.Read(run.InstanceId, existing.Id.ToString());
            return;
        }

        var inLibrary = _library?.DetailsOf(file);
        if (isVideo && !needsHash && inLibrary is not null)
        {
            await RecordFromLibraryAsync(file, root, set, info, existing, inLibrary, run, ct);
            return;
        }

        await using var stream = await _files.OpenReadAsync(file, ct);
        var photo = new Photo
        {
            Id = existing?.Id ?? PhotoId.New(),
            SourcePath = file,
            FileName = Path.GetFileName(file),
            FileSizeBytes = info.Length,
            FileModifiedUtc = info.ModifiedUtc,
            ScanRoot = root,
            ContentHash = needsHash ? await _hash.ComputeHashAsync(stream, ct) : null,
            AnalysisVersion = AnalysisVersion,
            Set = set,
            IsKept = existing?.IsKept ?? false,
            // What the phone's own library says of it, where it says anything, beside what its name and folder say. Only a
            // picture is a screenshot or a shot of a burst: a Live Photo's video shares its picture's marks, and is neither.
            IsScreenshot = !isVideo && (MediaKinds.IsScreenshot(file) || (_files is IPhotoKinds marked && marked.IsScreenshot(file))),
            BurstId = isVideo ? null : (_files as IPhotoKinds)?.BurstOf(file),
        };

        if (isVideo)
        {
            // Videos are matched as identical files only, so there is nothing to decode.
            photo.Format = Path.GetExtension(file).TrimStart('.').ToUpperInvariant();
            Interlocked.Increment(ref run.Analyzed);
        }
        else if (info.Length == 0)
        {
            // An empty file has no picture in it to decode; it is recorded all the same.
            Interlocked.Increment(ref run.Unreadable);
            _log?.Log(run.InstanceId, "Warn", $"Could not decode {file}: it is empty.");
        }
        else
        {
            // Identical files take turns, each until its record is kept, so that those after the first find its measures there.
            var turn = run.Turns.GetOrAdd(photo.ContentHash!, _ => new SemaphoreSlim(1, 1));
            await turn.WaitAsync(ct);
            try
            {
                var mayBeDamaged = await MeasureAsync(photo, stream, run, ct);
                await RecordAsync(photo, stream, inLibrary, mayBeDamaged, run, ct);
            }
            finally
            {
                turn.Release();
            }
            return;
        }
        await RecordAsync(photo, stream, inLibrary, mayBeDamaged: false, run, ct);
    }

    // The picture's measures and its preview: an identical file's when one was read already, else its own, decoded. Says
    // whether the picture waits and may be damaged for all that is known of it.
    private async Task<bool> MeasureAsync(Photo photo, Stream stream, Run run, CancellationToken ct)
    {
        if (await MeasuredAlreadyAsync(photo.ContentHash!, run, ct) is { } identical)
        {
            photo.TakeMeasuresOf(identical);
            Interlocked.Increment(ref run.Analyzed);
            return false;
        }
        try
        {
            stream.Position = 0;
            var analysis = await _analyzer.AnalyzeAsync(stream, ct);
            photo.Width = analysis.Width;
            photo.Height = analysis.Height;
            photo.Format = analysis.Format;
            photo.IsHdr = analysis.IsHdr;
            photo.EncodedQuality = analysis.EncodedQuality;
            photo.PerceptualHash = analysis.PerceptualHash.ToString("X16");
            photo.Signature = analysis.Signature;
            photo.ReadBy = analysis.ReadBy;
            photo.Sharpness = analysis.Sharpness;
            photo.Labels = analysis.Labels is { } labels ? [.. labels] : null;
            await _thumbnails.SaveAsync(photo.ContentHash!, analysis.ThumbnailJpeg, ct);
            Interlocked.Increment(ref run.Analyzed);
        }
        // Whole, but not to be read here, or not yet: known by its bytes and its details until it can be.
        catch (WaitingPictureException ex)
        {
            photo.Waiting = ex.Reason;
            photo.TriedBy = Ways(_analyzer);
            photo.IsHdr = ex.IsHdr;
            photo.Format = (ex.Reason == WaitingReason.Tiff ? nameof(PictureFormat.Tiff) : nameof(PictureFormat.Heic)).ToUpperInvariant();
            run.Waits(ex.Reason);
            return !ex.IsLookedThrough;
        }
        // A picture its decoder could not make sense of, or a preview the disk would not keep.
        catch (Exception ex) when (ex is UnreadableImageException or IOException or UnauthorizedAccessException)
        {
            // Recorded anyway: a file that cannot be decoded can still be matched as an identical file.
            Interlocked.Increment(ref run.Unreadable);
            _log?.Log(run.InstanceId, "Warn", $"Could not decode {photo.SourcePath}: {ex.Message}");
        }
        return false;
    }

    // Whether a phone that labels pictures has labelled this one; elsewhere nothing is to be labelled.
    private bool IsLabelled(Photo photo) => !_analyzer.LabelsPictures || photo.Labels is not null;

    // A record of a file with these very bytes, from this scan or an earlier one, measured as this file would be now. One
    // that could not be read names no way it was, so the file is tried itself, as a decoder can fail once. One a phone has
    // not labelled is left too, unless this scan made it: the phone could not label this file now either.
    private async Task<Photo?> MeasuredAlreadyAsync(string contentHash, Run run, CancellationToken ct)
    {
        var identical = (await _repo.GetByHashAsync(contentHash, ct)).FirstOrDefault(p =>
            p.ReadBy is not null && !IsOutOfDate(p, _analyzer) && (IsLabelled(p) || run.Touched.ContainsKey(p.Id)));
        if (identical is null) return null;
        try
        {
            return await _thumbnails.GetAsync(contentHash, ct) is null ? null : identical;
        }
        // A preview that cannot be opened is as good as none: the file itself can be read, and is.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task RecordAsync(Photo photo, Stream stream, MediaDetails? inLibrary, bool mayBeDamaged, Run run, CancellationToken ct)
    {
        stream.Position = 0;
        await _meta.ExtractAsync(photo, stream, ct);
        // Matched by its details it would be the one that stays, and the JPEG that goes may be the only good one.
        if (mayBeDamaged) photo.Details = null;
        // The library pairs a Live Photo's picture and video by its own id, where their files each name another: a
        // video recorded from the library and its picture read from its file must name the same.
        if (inLibrary is not null) photo.LivePhotoId = inLibrary.LivePhotoId;
        if (run.OnlyWaiting)
        {
            // Organize may have moved the file while it was read, its record with it: written down here, it would be on
            // record twice. A keep mark made meanwhile stands.
            if (await _repo.GetByPathAsync(photo.SourcePath, ct) is not { } now)
            {
                Interlocked.Increment(ref run.PassedOver);
                return;
            }
            photo.IsKept = now.IsKept;
        }
        await _repo.AddOrUpdateAsync(photo, ct);
        run.Touched[photo.Id] = true;
        // Only a picture that was decoded has a preview, and only once it is on record, as the preview is asked for by its id.
        if (photo.PerceptualHash is not null) _progress.Read(run.InstanceId, photo.Id.ToString());
    }

    // On a phone, opening a file copies it whole out of the library, downloading it from iCloud first where only a
    // smaller copy is kept: a video of hundreds of megabytes, only for when and where it was taken, which the library
    // says already. A video no other shares a size with is never hashed, so it is recorded from the library alone.
    // The library has a fix of its date or place already, so the fixes' reader is not needed.
    private async Task RecordFromLibraryAsync(string file, string? root, PhotoSet set, StoredFile info, Photo? existing, MediaDetails kept, Run run, CancellationToken ct)
    {
        var video = new Photo
        {
            Id = existing?.Id ?? PhotoId.New(),
            SourcePath = file,
            FileName = Path.GetFileName(file),
            FileSizeBytes = info.Length,
            FileModifiedUtc = info.ModifiedUtc,
            ScanRoot = root,
            AnalysisVersion = AnalysisVersion,
            Set = set,
            IsKept = existing?.IsKept ?? false,
            Format = Path.GetExtension(file).TrimStart('.').ToUpperInvariant(),
            TakenOn = kept.TakenOn,
            Width = kept.Width,
            Height = kept.Height,
            DurationSeconds = kept.DurationSeconds,
            Latitude = kept.Latitude,
            Longitude = kept.Longitude,
            LivePhotoId = kept.LivePhotoId,
        };
        await _repo.AddOrUpdateAsync(video, ct);
        run.Touched[video.Id] = true;
        Interlocked.Increment(ref run.Analyzed);
    }

    private sealed class Run(string instanceId, int total, HashSet<long> sharedVideoSizes, bool onlyWaiting = false)
    {
        /// <summary>The scan.</summary>
        public readonly string InstanceId = instanceId;
        /// <summary>Files the scan covers.</summary>
        public readonly int Total = total;
        /// <summary>The sizes more than one video has: only those videos can have a copy, and are read in full.</summary>
        public readonly HashSet<long> SharedVideoSizes = sharedVideoSizes;
        /// <summary>Whether only the pictures that waited are read, and one no longer there is passed over.</summary>
        public readonly bool OnlyWaiting = onlyWaiting;
        /// <summary>The records this scan found a file for; the rest are dropped at the end.</summary>
        public readonly ConcurrentDictionary<PhotoId, bool> Touched = new();
        /// <summary>For each picture's checksum, the turn to be measured and recorded: identical files take it one at a time.</summary>
        public readonly ConcurrentDictionary<string, SemaphoreSlim> Turns = new();
        /// <summary>Files gone through, read and measured, skipped as unchanged, and that could not be read.</summary>
        public int Done, Analyzed, Unchanged, Unreadable;
        /// <summary>How many pictures wait for each reason, new or unchanged.</summary>
        public readonly ConcurrentDictionary<WaitingReason, int> Waiting = new();
        /// <summary>Pictures that waited whose file or record had moved or gone by the time they were read.</summary>
        public int PassedOver;

        /// <summary>Counts one more picture that waits for this reason.</summary>
        public void Waits(WaitingReason reason) => Waiting.AddOrUpdate(reason, 1, (_, count) => count + 1);
    }
}
