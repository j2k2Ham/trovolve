using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Trovolve.Application.Scanning;
using Trovolve.Application.Scanning.Interfaces;
using Trovolve.Application.Scanning.Services;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Hashing;
using Trovolve.Infrastructure.Persistence;

namespace Trovolve.Tests.Application;

/// <summary>Scanning folders: what is read, skipped, recorded and dropped.</summary>
public sealed class ScanExecutionServiceTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("trovolve-scan-");
    private readonly InMemoryPhotoRepository _repo = new();
    private readonly FakeAnalyzer _analyzer = new();
    private readonly FakeThumbnails _thumbnails = new();
    private readonly InMemoryScanProgressStore _progress = new(new TestClock());
    private readonly Mock<IScanLogSink> _log = new();
    // A file held open by another program cannot be read on Windows alone; this disk refuses to on any system.
    private readonly FailingDisk _disk = new();
    private readonly ScanExecutionService _service;

    public ScanExecutionServiceTests()
        => _service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, _log.Object, parallelism: 2);

    public void Dispose() => _root.Delete(true);

    private string Write(string relativePath, string content)
    {
        var path = Path.Combine(_root.FullName, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    // ---- how long scans take

    /// <summary>Scans kept in a list, newest first, as the real history hands them back.</summary>
    private sealed class History : IScanHistory
    {
        /// <summary>The scans kept, newest first.</summary>
        public List<ScanRecord> Scans { get; } = [];
        /// <inheritdoc />
        public Task AddAsync(ScanRecord scan, CancellationToken ct) { Scans.Insert(0, scan); return Task.CompletedTask; }
        /// <inheritdoc />
        public Task<IReadOnlyList<ScanRecord>> RecentAsync(int take, CancellationToken ct) => Task.FromResult<IReadOnlyList<ScanRecord>>(Scans.Take(take).ToList());
    }

    /// <summary>A clock that moves on seven seconds each time it is read.</summary>
    private sealed class SteppingClock : TimeProvider
    {
        private long _seconds;
        /// <summary>The day it always tells.</summary>
        public static readonly DateTimeOffset Day = new(2026, 10, 7, 20, 0, 0, TimeSpan.Zero);
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => _seconds += 7;
        public override DateTimeOffset GetUtcNow() => Day;
    }

    [Test]
    public async Task Keeps_What_Each_Scan_Took_And_Tells_The_Next_How_Long_To_Expect(CancellationToken ct)
    {
        var history = new History();
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk,
            parallelism: 2, history: history, time: new SteppingClock());
        Write("a.jpg", "picture a");

        // The first scan has nothing to go by, and leaves a record of itself.
        await service.RunAsync(new ScanRequest(_root.FullName, null, true), "first", ct);
        await Assert.That(_progress.Get("first").ExpectedSeconds).IsNull();
        var first = history.Scans.Single();
        await Assert.That((first.StartedUtc, first.Seconds, first.Total, first.Read, first.Unchanged)).IsEqualTo((SteppingClock.Day.UtcDateTime, 7d, 1, 1, 0));

        // A scan long enough to tell: two seconds a file. The next has two files it has not seen before.
        history.Scans.Insert(0, new ScanRecord { Seconds = 200, Read = 100, Total = 100 });
        Write("b.jpg", "picture b");
        File.WriteAllBytes(Path.Combine(_root.FullName, "c.jpg"), []);   // an empty file: recorded, and nothing in it to analyse
        await service.RunAsync(new ScanRequest(_root.FullName, null, true), "second", ct);

        await Assert.That(_progress.Get("second").ExpectedSeconds).IsEqualTo(4);
        var second = history.Scans[0];
        await Assert.That((second.Total, second.Read + second.Unchanged, second.Unchanged)).IsEqualTo((3, 3, 1));
    }

    [Test]
    public async Task A_Scan_That_Was_Not_Started_Leaves_No_Record_Of_Itself(CancellationToken ct)
    {
        var history = new History();
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, history: history);
        await service.RunAsync(new ScanRequest(Path.Combine(_root.FullName, "not-there"), null, true), "missing", ct);
        await Assert.That(history.Scans).IsEmpty();
    }

    private Task<ScanSummary> ScanAsync(CancellationToken ct, string? secondary = null, bool recursive = true, string instance = "scan")
        => _service.RunAsync(new ScanRequest(_root.FullName, secondary, recursive), instance, ct);

    [Test]
    public async Task Records_Each_Image_With_Its_Hashes_And_Measurements(CancellationToken ct)
    {
        var path = Write("a.jpg", "picture a");
        Write("notes.txt", "not a picture");

        var summary = await ScanAsync(ct);

        await Assert.That(summary).IsEqualTo(new ScanSummary(Total: 1, Analyzed: 1, Unchanged: 0, Unreadable: 0, Pruned: 0));
        var photo = (await _repo.GetAllAsync(ct)).Single();
        await Assert.That(photo.SourcePath).IsEqualTo(path);
        await Assert.That(photo.FileName).IsEqualTo("a.jpg");
        await Assert.That(photo.FileSizeBytes).IsEqualTo(new FileInfo(path).Length);
        await Assert.That(photo.FileModifiedUtc).IsEqualTo(new FileInfo(path).LastWriteTimeUtc);
        await Assert.That(photo.ScanRoot).IsEqualTo(_root.FullName);
        await Assert.That(photo.Set).IsEqualTo(PhotoSet.Primary);
        await Assert.That(photo.ContentHash!.Length).IsEqualTo(64);
        await Assert.That(photo.PerceptualHash).IsEqualTo(FakeAnalyzer.HashOf("picture a").ToString("X16"));
        await Assert.That((photo.Width, photo.Height, photo.Format, photo.EncodedQuality)).IsEqualTo((640, 480, "JPEG", 90));
        await Assert.That(photo.Signature).IsNotNull();
        await Assert.That(_thumbnails.Saved.ContainsKey(photo.ContentHash)).IsTrue();
        var progress = _progress.Get("scan");
        await Assert.That((progress.PrimaryTotal, progress.PrimaryProcessed)).IsEqualTo((1, 1));
        await Assert.That(progress.CompletedUtc).IsNotNull();
    }

    [Test]
    public async Task Scanning_Again_Does_Not_Make_A_File_A_Duplicate_Of_Itself(CancellationToken ct)
    {
        Write("a.jpg", "picture a");
        Write("b.jpg", "picture b");
        await ScanAsync(ct);
        var firstIds = (await _repo.GetAllAsync(ct)).Select(p => p.Id).OrderBy(i => i.Value).ToList();

        var second = await ScanAsync(ct, instance: "again");

        await Assert.That(second).IsEqualTo(new ScanSummary(Total: 2, Analyzed: 0, Unchanged: 2, Unreadable: 0, Pruned: 0));
        await Assert.That((await _repo.GetAllAsync(ct)).Select(p => p.Id).OrderBy(i => i.Value)).IsEquivalentTo(firstIds, CollectionOrdering.Matching);
        await Assert.That(_analyzer.Calls).IsEqualTo(2); // unchanged files are not decoded again
        await Assert.That(DuplicateAnalysisService.Analyze(await _repo.GetAllAsync(ct), ct: ct).Duplicates).IsEmpty();
    }

    [Test]
    public async Task A_Changed_File_Is_Read_Again_And_Keeps_Its_Record_And_Keep_Mark(CancellationToken ct)
    {
        var path = Write("a.jpg", "picture a");
        await ScanAsync(ct);
        var before = (await _repo.GetAllAsync(ct)).Single();
        before.IsKept = true;
        await _repo.AddOrUpdateAsync(before, ct);

        File.WriteAllText(path, "picture a, edited and longer");
        var summary = await ScanAsync(ct, instance: "again");

        await Assert.That(summary.Analyzed).IsEqualTo(1);
        var after = (await _repo.GetAllAsync(ct)).Single();
        await Assert.That(after.Id).IsEqualTo(before.Id);
        await Assert.That(after.ContentHash).IsNotEqualTo(before.ContentHash);
        await Assert.That(after.IsKept).IsTrue();
    }

    [Test]
    public async Task Forgets_Files_That_Are_No_Longer_There(CancellationToken ct)
    {
        var gone = Write("gone.jpg", "picture");
        Write("stays.jpg", "another");
        await ScanAsync(ct);

        File.Delete(gone);
        var summary = await ScanAsync(ct, instance: "again");

        await Assert.That(summary.Pruned).IsEqualTo(1);
        await Assert.That((await _repo.GetAllAsync(ct)).Single().FileName).IsEqualTo("stays.jpg");
    }

    [Test]
    public async Task A_Missing_Folder_Scans_Nothing_And_Forgets_Nothing(CancellationToken ct)
    {
        Write("a.jpg", "picture a");
        await ScanAsync(ct);

        var missing = Path.Combine(_root.FullName, "no-such-folder");
        var summary = await _service.RunAsync(new ScanRequest(missing, null, true), "typo", ct);
        var blank = await _service.RunAsync(new ScanRequest(" ", null, true), "blank", ct);
        var missingSecondary = await ScanAsync(ct, secondary: missing, instance: "typo2");

        await Assert.That(summary).IsEqualTo(new ScanSummary(0, 0, 0, 0, 0));
        await Assert.That(blank).IsEqualTo(new ScanSummary(0, 0, 0, 0, 0));
        await Assert.That(missingSecondary).IsEqualTo(new ScanSummary(0, 0, 0, 0, 0));
        await Assert.That(await _repo.GetAllAsync(ct)).HasSingleItem();
        await Assert.That(_progress.Get("typo").CompletedUtc).IsNotNull();
        _log.Verify(l => l.Log("typo", "Error", It.Is<string>(m => m.Contains(missing))), Times.Once);
    }

    [Test]
    public async Task Starting_Over_Forgets_Earlier_Results_And_Reads_Every_File_Again(CancellationToken ct)
    {
        var path = Write("a.jpg", "picture a");
        Write("b.jpg", "picture b");
        await ScanAsync(ct);
        var before = (await _repo.GetAllAsync(ct)).Single(p => p.SourcePath == path);
        before.IsKept = true;
        await _repo.AddOrUpdateAsync(before, ct);
        // Left over from a scan of some other folder: an ordinary scan would only drop it at its end.
        await _repo.AddOrUpdateAsync(new Photo { SourcePath = Path.Combine(Path.GetTempPath(), "elsewhere", "old.jpg"), FileName = "old.jpg", ContentHash = "OLD" }, ct);
        _thumbnails.Saved["STALE"] = [9];

        var summary = await _service.RunAsync(new ScanRequest(_root.FullName, null, true, StartOver: true), "fresh", ct);

        // Nothing is taken as unchanged, and nothing is counted as having gone missing.
        await Assert.That(summary).IsEqualTo(new ScanSummary(Total: 2, Analyzed: 2, Unchanged: 0, Unreadable: 0, Pruned: 0));
        await Assert.That(_analyzer.Calls).IsEqualTo(4);
        var after = (await _repo.GetAllAsync(ct)).Single(p => p.SourcePath == path);
        await Assert.That(after.Id).IsNotEqualTo(before.Id);
        await Assert.That(after.IsKept).IsFalse();                          // marks made on the earlier results go with them
        await Assert.That((await _repo.GetAllAsync(ct)).Count).IsEqualTo(2);
        await Assert.That(_thumbnails.Saved.Keys).DoesNotContain("STALE");
        await Assert.That(_thumbnails.Saved.Count).IsEqualTo(2);
        _log.Verify(l => l.Log("fresh", "Info", "Starting over: forgot 3 files recorded by earlier scans"), Times.Once);
    }

    [Test]
    public async Task Starting_Over_With_A_Mistyped_Folder_Forgets_Nothing(CancellationToken ct)
    {
        Write("a.jpg", "picture a");
        await ScanAsync(ct);
        var quiet = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, parallelism: 1);

        var missing = Path.Combine(_root.FullName, "no-such-folder");
        await Assert.That(await quiet.RunAsync(new ScanRequest(missing, null, true, StartOver: true), "typo", ct)).IsEqualTo(new ScanSummary(0, 0, 0, 0, 0));
        await Assert.That(await _repo.GetAllAsync(ct)).HasSingleItem();
        await Assert.That(_thumbnails.Saved).HasSingleItem();

        // The same service, with nowhere to log, starts over all the same once the folder is right.
        var summary = await quiet.RunAsync(new ScanRequest(_root.FullName, null, true, StartOver: true), "fresh", ct);
        await Assert.That((summary.Analyzed, summary.Unchanged)).IsEqualTo((1, 0));
    }

    [Test]
    public async Task A_File_That_Cannot_Be_Decoded_Is_Still_Recorded_By_Its_Content(CancellationToken ct)
    {
        Write("broken.heic", FakeAnalyzer.Undecodable);

        var summary = await ScanAsync(ct);

        await Assert.That((summary.Analyzed, summary.Unreadable)).IsEqualTo((0, 1));
        var photo = (await _repo.GetAllAsync(ct)).Single();
        await Assert.That(photo.ContentHash).IsNotNull();
        await Assert.That(photo.PerceptualHash).IsNull();
        await Assert.That(photo.Width).IsEqualTo(0);
        _log.Verify(l => l.Log("scan", "Warn", It.Is<string>(m => m.Contains("broken.heic"))), Times.Once);

        // It is not attempted again while it stays unchanged.
        await Assert.That((await ScanAsync(ct, instance: "again")).Unchanged).IsEqualTo(1);
        await Assert.That(_analyzer.Calls).IsEqualTo(1);
    }

    [Test]
    public async Task A_File_That_Cannot_Be_Opened_Keeps_Its_Earlier_Record(CancellationToken ct)
    {
        var path = Write("locked.jpg", "picture");
        await ScanAsync(ct);
        File.WriteAllText(path, "changed, so it has to be read again");
        _disk.Fail("read", path);

        var summary = await ScanAsync(ct, instance: "again");

        await Assert.That((summary.Unreadable, summary.Pruned)).IsEqualTo((1, 0));
        await Assert.That(await _repo.GetAllAsync(ct)).HasSingleItem();
    }

    [Test]
    public async Task Secondary_Folder_Is_Scanned_As_The_Secondary_Set(CancellationToken ct)
    {
        Write("a.jpg", "picture a");
        var backup = Directory.CreateTempSubdirectory("trovolve-backup-");
        try
        {
            File.WriteAllText(Path.Combine(backup.FullName, "a copy.jpg"), "picture a");
            var summary = await ScanAsync(ct, secondary: backup.FullName);

            await Assert.That(summary.Total).IsEqualTo(2);
            var photos = await _repo.GetAllAsync(ct);
            await Assert.That(photos.Single(p => p.FileName == "a copy.jpg").Set).IsEqualTo(PhotoSet.Secondary);
            await Assert.That(photos.Single(p => p.FileName == "a copy.jpg").ScanRoot).IsEqualTo(backup.FullName);
            var progress = _progress.Get("scan");
            await Assert.That((progress.PrimaryTotal, progress.PrimaryProcessed, progress.SecondaryTotal, progress.SecondaryProcessed)).IsEqualTo((1, 1, 1, 1));
            var group = DuplicateAnalysisService.Analyze(photos, ct: ct).Duplicates.Single();
            await Assert.That(group.Keeper.FileName).IsEqualTo("a.jpg");
        }
        finally { backup.Delete(true); }
    }

    [Test]
    public async Task A_File_Reachable_From_Both_Folders_Is_Scanned_Once_As_Primary(CancellationToken ct)
    {
        Write(Path.Combine("sub", "a.jpg"), "picture a");
        var summary = await ScanAsync(ct, secondary: Path.Combine(_root.FullName, "sub"));

        await Assert.That(summary.Total).IsEqualTo(1);
        await Assert.That((await _repo.GetAllAsync(ct)).Single().Set).IsEqualTo(PhotoSet.Primary);
    }

    [Test]
    public async Task Moving_A_Folder_Between_Sets_Updates_The_Record_Without_Reading_The_File_Again(CancellationToken ct)
    {
        Write(Path.Combine("sub", "a.jpg"), "picture a");
        await ScanAsync(ct);
        var sub = Path.Combine(_root.FullName, "sub");
        var other = Directory.CreateTempSubdirectory("trovolve-other-");
        try
        {
            var summary = await _service.RunAsync(new ScanRequest(other.FullName, sub, true), "swap", ct);
            await Assert.That(summary.Unchanged).IsEqualTo(1);
            var photo = (await _repo.GetAllAsync(ct)).Single();
            await Assert.That((photo.Set, photo.ScanRoot)).IsEqualTo((PhotoSet.Secondary, sub));
            await Assert.That(_analyzer.Calls).IsEqualTo(1);
        }
        finally { other.Delete(true); }
    }

    [Test]
    public async Task Top_Level_Scan_Leaves_Subfolders_Out_And_Removed_Files_Are_Never_Scanned(CancellationToken ct)
    {
        Write("a.jpg", "picture a");
        Write(Path.Combine("sub", "b.jpg"), "picture b");
        Write(Path.Combine(PhotoStorageOptions.RemovedFolderName, "a (1).jpg"), "picture a");

        await Assert.That((await ScanAsync(ct)).Total).IsEqualTo(2);
        var topOnly = await ScanAsync(ct, recursive: false, instance: "top");
        await Assert.That((topOnly.Total, topOnly.Pruned)).IsEqualTo((1, 1));
    }

    [Test]
    public async Task Stops_Without_Forgetting_Anything_When_Cancelled(CancellationToken ct)
    {
        Write("a.jpg", "picture a");
        await ScanAsync(ct);
        Write("b.jpg", "picture b");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _service.RunAsync(new ScanRequest(_root.FullName, null, true), "cancelled", cts.Token));

        await Assert.That(await _repo.GetAllAsync(ct)).HasSingleItem();
        await Assert.That(_progress.Get("cancelled").CompletedUtc).IsNotNull();
    }

    [Test]
    public async Task A_Video_Is_Read_In_Full_Only_When_Another_Video_Has_Its_Size(CancellationToken ct)
    {
        Write("clip.mov", "1234567890");
        Write("a.mp4", "same size AAAA");
        Write(Path.Combine("backup", "a.mp4"), "same size AAAA");
        Write("b.mp4", "same size BBBB");
        Write("picture.jpg", "1234567890"); // a picture's size says nothing about a video

        var summary = await ScanAsync(ct);

        await Assert.That(summary).IsEqualTo(new ScanSummary(Total: 5, Analyzed: 5, Unchanged: 0, Unreadable: 0, Pruned: 0));
        var photos = (await _repo.GetAllAsync(ct)).ToDictionary(p => Path.GetRelativePath(_root.FullName, p.SourcePath));
        var clip = photos["clip.mov"];
        await Assert.That(clip.IsVideo).IsTrue();
        await Assert.That(clip.ContentHash).IsNull(); // nothing else is its size, so nothing can be identical to it
        await Assert.That((clip.Format, clip.PerceptualHash, clip.Width, clip.AnalysisVersion)).IsEqualTo(("MOV", (string?)null, 0, ScanExecutionService.AnalysisVersion));
        await Assert.That(photos[Path.Combine("backup", "a.mp4")].ContentHash).IsEqualTo(photos["a.mp4"].ContentHash);
        await Assert.That(photos["a.mp4"].ContentHash).IsNotNull();
        await Assert.That(photos["b.mp4"].ContentHash).IsNotEqualTo(photos["a.mp4"].ContentHash);
        await Assert.That(_analyzer.Calls).IsEqualTo(1);        // only the picture is decoded
        _thumbnails.Saved.Single();

        var group = DuplicateAnalysisService.Analyze(photos.Values.ToList(), ct: ct).Duplicates.Single();
        await Assert.That((group.Keeper.FileName, group.Members.Single().Photo.FileName)).IsEqualTo(("a.mp4", "a.mp4"));

        await Assert.That((await ScanAsync(ct, instance: "again")).Unchanged).IsEqualTo(5);

        // A second copy of the lone clip turns up: now both must be read to see whether they match.
        Write("clip copy.mov", "1234567890");
        var third = await ScanAsync(ct, instance: "third");
        await Assert.That((third.Analyzed, third.Unchanged)).IsEqualTo((2, 4));
        await Assert.That(DuplicateAnalysisService.Analyze(await _repo.GetAllAsync(ct), ct: ct).Duplicates.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Empty_Files_Are_Recorded_But_Never_Matched_With_One_Another(CancellationToken ct)
    {
        // Three zero-byte videos sat side by side in the sample library: transfers that never completed.
        Write("IMG_1501.MOV", "");
        Write("IMG_1502.MOV", "");
        Write("IMG_1503.JPG", "");
        Write("IMG_1504.JPG", "");

        var summary = await ScanAsync(ct);

        await Assert.That(summary.Total).IsEqualTo(4);
        var photos = await _repo.GetAllAsync(ct);
        foreach (var p in photos) await Assert.That(p.ContentHash).IsNull();
        await Assert.That(DuplicateAnalysisService.Analyze(photos, ct: ct).Duplicates).IsEmpty();
        await Assert.That((await ScanAsync(ct, instance: "again")).Unchanged).IsEqualTo(4);
    }

    // ---- pictures this device cannot read yet

    [Test]
    public async Task Photos_The_Device_Cannot_Read_Yet_Wait_Told_Apart_From_Damaged_Ones(CancellationToken ct)
    {
        _analyzer.Missing = SystemPart.HevcVideoExtensions;
        Write("IMG_1.HEIC", FakeAnalyzer.Heic + "one");
        Write(Path.Combine("copy", "IMG_1.HEIC"), FakeAnalyzer.Heic + "one");
        Write("IMG_2.HEIC", FakeAnalyzer.Heic + "two");
        var damaged = Write("IMG_3.HEIC", FakeAnalyzer.Undecodable);
        Write("a.jpg", "picture a");

        await Assert.That(await ScanAsync(ct)).IsEqualTo(new ScanSummary(Total: 5, Analyzed: 1, Unchanged: 0, Unreadable: 1, Pruned: 0, Waiting: 3));

        var photos = (await _repo.GetAllAsync(ct)).ToDictionary(p => Path.GetRelativePath(_root.FullName, p.SourcePath));
        var waiting = photos["IMG_1.HEIC"];
        await Assert.That((waiting.Waiting, waiting.Format, waiting.ReadBy, waiting.PerceptualHash, waiting.Signature, waiting.Sharpness))
            .IsEqualTo(((WaitingReason?)WaitingReason.Hevc, "HEIC", (string?)null, (string?)null, (byte[]?)null, (double?)null));
        await Assert.That((photos["IMG_3.HEIC"].Waiting, photos["a.jpg"].Waiting)).IsEqualTo(((WaitingReason?)null, (WaitingReason?)null));
        await Assert.That(_thumbnails.Saved.Keys).IsEquivalentTo([photos["a.jpg"].ContentHash!]);

        // One line for all that wait, and one for each damaged file.
        _log.Verify(l => l.Log("scan", "Warn", "3 iPhone photos wait for HEVC Video Extensions. Exact copies of them are still found."), Times.Once);
        _log.Verify(l => l.Log("scan", "Warn", $"Could not decode {damaged}: no decode delegate"), Times.Once);
        _log.Verify(l => l.Log("scan", "Warn", It.IsAny<string>()), Times.Exactly(2));
        _log.Verify(l => l.Log("scan", "Info", "Scan complete: 1 analyzed, 0 unchanged, 3 waiting, 1 unreadable, 0 no longer present"), Times.Once);

        // Copies of one that waits are duplicates of each other, and nothing else is.
        var found = DuplicateAnalysisService.Analyze([.. photos.Values], ct: ct);
        await Assert.That(found.Similar).IsEmpty();
        await Assert.That(found.Duplicates.Single().Members.Append(new(found.Duplicates.Single().Keeper, MatchKind.Identical, 0, 0)).Select(m => m.Photo.FileName)).IsEquivalentTo(["IMG_1.HEIC", "IMG_1.HEIC"]);
    }

    [Test]
    public async Task A_Photo_That_Waits_Is_Read_By_The_First_Scan_Once_It_Can_Be(CancellationToken ct)
    {
        var history = new History();
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, _log.Object, history: history);
        Task<ScanSummary> Scan(string instance) => service.RunAsync(new ScanRequest(_root.FullName, null, true), instance, ct);
        _analyzer.Missing = SystemPart.MediaFeaturePack;
        Write("IMG_1.HEIC", FakeAnalyzer.Heic + "one");
        await Scan("first");
        await Assert.That((history.Scans[0].Read, history.Scans[0].Unchanged)).IsEqualTo((1, 0));
        var waiting = (await _repo.GetAllAsync(ct)).Single();
        waiting.IsKept = true;
        await _repo.AddOrUpdateAsync(waiting, ct);

        // Nothing has changed: it is not gone through again, and still waits.
        await Assert.That(ScanExecutionService.IsOutOfDate(waiting, _analyzer)).IsFalse();
        await Assert.That(await Scan("again")).IsEqualTo(new ScanSummary(Total: 1, Analyzed: 0, Unchanged: 1, Unreadable: 0, Pruned: 0, Waiting: 1));
        await Assert.That((_analyzer.Calls, history.Scans[0].Read, history.Scans[0].Unchanged)).IsEqualTo((1, 0, 1));
        _log.Verify(l => l.Log("again", "Warn", "1 iPhone photo waits for HEVC Video Extensions. Exact copies of it are still found."), Times.Once);

        _analyzer.Missing = null;
        await Assert.That(ScanExecutionService.IsOutOfDate(waiting, _analyzer)).IsTrue();
        await Assert.That(await Scan("ready")).IsEqualTo(new ScanSummary(Total: 1, Analyzed: 1, Unchanged: 0, Unreadable: 0, Pruned: 0));
        var read = (await _repo.GetAllAsync(ct)).Single();
        await Assert.That((read.Id, read.IsKept, read.Waiting, read.ReadBy)).IsEqualTo((waiting.Id, true, (WaitingReason?)null, (string?)"Stand-in"));
        _log.Verify(l => l.Log("ready", "Warn", It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task Pictures_Nothing_On_The_Phone_Reads_Wait_For_Good_Each_Kind_Said_On_A_Line_Of_Its_Own(CancellationToken ct)
    {
        Write("scan.tif", FakeAnalyzer.ForGood(WaitingReason.Tiff) + "one");
        Write("DSC1.HIF", FakeAnalyzer.ForGood(WaitingReason.Camera) + "one");
        Write("DSC2.HIF", FakeAnalyzer.ForGood(WaitingReason.Camera) + "two");
        Write("DSC3.HIF", FakeAnalyzer.ForGood(WaitingReason.Hdr) + "one");
        Write("a.jpg", "picture a");
        await Assert.That(await ScanAsync(ct)).IsEqualTo(new ScanSummary(Total: 5, Analyzed: 1, Unchanged: 0, Unreadable: 0, Pruned: 0, Waiting: 4));

        var photos = (await _repo.GetAllAsync(ct)).ToDictionary(p => p.FileName);
        await Assert.That((photos["scan.tif"].Waiting, photos["scan.tif"].Format, photos["scan.tif"].IsHdr)).IsEqualTo(((WaitingReason?)WaitingReason.Tiff, "TIFF", false));
        await Assert.That((photos["DSC1.HIF"].Waiting, photos["DSC1.HIF"].Format, photos["DSC1.HIF"].IsHdr)).IsEqualTo(((WaitingReason?)WaitingReason.Camera, "HEIC", false));
        await Assert.That((photos["DSC3.HIF"].Waiting, photos["DSC3.HIF"].Format, photos["DSC3.HIF"].IsHdr)).IsEqualTo(((WaitingReason?)WaitingReason.Hdr, "HEIC", true));

        var said = _log.Invocations.Where(i => i.Arguments[1] is "Warn").Select(i => (string)i.Arguments[2]!);
        string[] lines =
        [
            "2 photos from a camera can't be read on this device. Exact copies of them are still found.",
            "1 HDR photo can't be read on this device. Exact copies of it are still found.",
            "1 TIFF picture can't be read on this device. Exact copies of it are still found.",
        ];
        await Assert.That(said).IsEquivalentTo(lines, CollectionOrdering.Matching);

        // No scan takes them up again until their files change, but each says they are there; nor does Read them now.
        await Assert.That(await ScanAsync(ct, instance: "again")).IsEqualTo(new ScanSummary(Total: 5, Analyzed: 0, Unchanged: 5, Unreadable: 0, Pruned: 0, Waiting: 4));
        foreach (var line in lines) _log.Verify(l => l.Log("again", "Warn", line), Times.Once);
        await _service.ReadWaitingAsync("read", ct);
        await Assert.That(_analyzer.Calls).IsEqualTo(5);
        _log.Verify(l => l.Log("read", "Info", "Finished: 0 read, 0 still waiting, 0 unreadable, 0 passed over"), Times.Once);
    }

    [Test]
    public async Task A_Picture_That_Waits_For_Good_Is_Tried_Again_Once_The_App_Reads_In_Another_Way(CancellationToken ct)
    {
        Write("DSC1.HIF", FakeAnalyzer.ForGood(WaitingReason.Hdr) + "one");
        Write("DSC2.HIF", FakeAnalyzer.ForGood(WaitingReason.Camera) + "two");
        await ScanAsync(ct);
        var kept = (await _repo.GetAllAsync(ct)).Single(p => p.FileName == "DSC1.HIF");
        kept.IsKept = true;
        await _repo.AddOrUpdateAsync(kept, ct);

        // An update that reads HDR photos, and has a new name for one of its ways.
        _analyzer.Names.Add("Another");
        _analyzer.Reads = WaitingReason.Hdr;
        await Assert.That(await ScanAsync(ct, instance: "updated")).IsEqualTo(new ScanSummary(Total: 2, Analyzed: 1, Unchanged: 0, Unreadable: 0, Pruned: 0, Waiting: 1));
        var read = (await _repo.GetAllAsync(ct)).Single(p => p.FileName == "DSC1.HIF");
        await Assert.That((read.Id, read.IsKept, read.Waiting, read.TriedBy, read.ReadBy)).IsEqualTo((kept.Id, true, (WaitingReason?)null, (string?)null, (string?)"Stand-in"));

        // The one refused again is left alone from then on. One on record from before the ways were noted is tried once more.
        await Assert.That((await ScanAsync(ct, instance: "after")).Unchanged).IsEqualTo(2);
        var before = (await _repo.GetAllAsync(ct)).Single(p => p.FileName == "DSC2.HIF");
        before.TriedBy = null;
        await _repo.AddOrUpdateAsync(before, ct);
        await Assert.That(await ScanAsync(ct, instance: "noted")).IsEqualTo(new ScanSummary(Total: 2, Analyzed: 0, Unchanged: 1, Unreadable: 0, Pruned: 0, Waiting: 1));
        await Assert.That(_analyzer.Calls).IsEqualTo(5);
    }

    // Photos scanned while nothing could read them, by name, now that it can be: the first in the base folder, the rest in a second.
    private async Task<Dictionary<string, Photo>> WaitedForAsync(CancellationToken ct, params string[] names)
    {
        _analyzer.Missing = SystemPart.HevcVideoExtensions;
        foreach (var name in names) Write(Path.Combine(name == names[0] ? "phone" : "backup", name), FakeAnalyzer.Heic + name);
        await _service.RunAsync(new ScanRequest(Path.Combine(_root.FullName, "phone"), names.Length > 1 ? Path.Combine(_root.FullName, "backup") : null, true), "before", ct);
        _analyzer.Missing = null;
        return (await _repo.GetAllAsync(ct)).ToDictionary(p => p.FileName);
    }

    [Test]
    public async Task Reading_Those_That_Waited_Reads_Them_And_No_Other_File(CancellationToken ct)
    {
        Write(Path.Combine("phone", "a.jpg"), "picture a");
        Write(Path.Combine("backup", "copy of IMG_1.HEIC"), FakeAnalyzer.Heic + "IMG_1.HEIC");
        var before = await WaitedForAsync(ct, "IMG_1.HEIC", "IMG_2.HEIC");
        before["IMG_2.HEIC"].IsKept = true;
        await _repo.AddOrUpdateAsync(before["IMG_2.HEIC"], ct);
        // Changed and new since the scan: the next scan's to find.
        Write(Path.Combine("phone", "a.jpg"), "picture a, edited");
        Write(Path.Combine("phone", "new.jpg"), "picture b");
        var decoded = _analyzer.Calls;

        await _service.ReadWaitingAsync("read", ct);

        var after = (await _repo.GetAllAsync(ct)).ToDictionary(p => p.FileName);
        await Assert.That(after.Keys).IsEquivalentTo(["a.jpg", "IMG_1.HEIC", "copy of IMG_1.HEIC", "IMG_2.HEIC"]);
        // The two that are the same file are decoded once.
        await Assert.That(_analyzer.Calls - decoded).IsEqualTo(2);
        await Assert.That(after["a.jpg"].ContentHash).IsEqualTo(before["a.jpg"].ContentHash);
        foreach (var name in new[] { "IMG_1.HEIC", "copy of IMG_1.HEIC", "IMG_2.HEIC" })
            await Assert.That((after[name].Id, after[name].Waiting, after[name].ReadBy, after[name].Set, after[name].ScanRoot, after[name].IsKept))
                .IsEqualTo((before[name].Id, (WaitingReason?)null, (string?)"Stand-in", before[name].Set, before[name].ScanRoot, name == "IMG_2.HEIC"));

        var progress = _progress.Get("read");
        await Assert.That((progress.OnlyWaiting, progress.PrimaryTotal, progress.PrimaryProcessed, progress.SecondaryTotal, progress.SecondaryProcessed, progress.PicturesRead, progress.CompletedUtc is not null))
            .IsEqualTo((true, 1, 1, 2, 2, 3, true));
        _log.Verify(l => l.Log("read", "Info", "Reading 3 iPhone photos that waited"), Times.Once);
        _log.Verify(l => l.Log("read", "Info", "Finished: 3 read, 0 still waiting, 0 unreadable, 0 passed over"), Times.Once);
        _log.Verify(l => l.Log("read", "Warn", It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task One_That_Waited_And_Has_Moved_Or_Gone_Is_Passed_Over(CancellationToken ct)
    {
        var before = await WaitedForAsync(ct, "gone.HEIC", "moved.HEIC", "moving.HEIC", "locked.HEIC", "damaged.HEIC", "IMG_1.HEIC");
        File.Delete(before["gone.HEIC"].SourcePath);
        // Organize moves a file and its record together: one while the list is gone through, another while it is being read.
        async Task Move(string name) => await _repo.AddOrUpdateAsync(before[name].MovedTo(Path.Combine(_root.FullName, "Butte", name)), ct);
        _disk.Fail("read", before["locked.HEIC"].SourcePath);
        File.WriteAllText(before["damaged.HEIC"].SourcePath, FakeAnalyzer.Undecodable);
        var service = new ScanExecutionService(new MovedMeanwhile(_repo, before["moved.HEIC"].SourcePath, () => Move("moved.HEIC")), new Sha256ImageHashingService(), _analyzer,
            Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, _log.Object, parallelism: 1);
        _analyzer.Meanwhile = content => content == FakeAnalyzer.Heic + "moving.HEIC" ? Move("moving.HEIC") : Task.CompletedTask;

        await service.ReadWaitingAsync("read", ct);

        var after = (await _repo.GetAllAsync(ct)).ToDictionary(p => p.FileName);
        await Assert.That(after.Count).IsEqualTo(6);
        // Left as they were, for the next scan to settle.
        foreach (var name in new[] { "gone.HEIC", "moved.HEIC", "moving.HEIC", "locked.HEIC" }) await Assert.That(after[name].Waiting).IsEqualTo(WaitingReason.Hevc);
        await Assert.That((Path.GetFileName(Path.GetDirectoryName(after["moved.HEIC"].SourcePath)), Path.GetFileName(Path.GetDirectoryName(after["moving.HEIC"].SourcePath)))).IsEqualTo(("Butte", "Butte"));
        await Assert.That((after["damaged.HEIC"].Waiting, after["damaged.HEIC"].ReadBy)).IsEqualTo(((WaitingReason?)null, (string?)null));
        await Assert.That(after["IMG_1.HEIC"].ReadBy).IsEqualTo("Stand-in");
        await Assert.That((_progress.Get("read").PicturesRead, _progress.Get("read").OverallPercent)).IsEqualTo((1, 100d));
        _log.Verify(l => l.Log("read", "Warn", "3 iPhone photos passed over: moved or gone since the last scan. Scan again to find any that moved."), Times.Once);
        _log.Verify(l => l.Log("read", "Info", "Finished: 1 read, 0 still waiting, 2 unreadable, 3 passed over"), Times.Once);
    }

    [Test]
    public async Task Stopped_Part_Way_What_Was_Read_Of_Those_That_Waited_Is_Kept(CancellationToken ct)
    {
        await WaitedForAsync(ct, "IMG_1.HEIC", "IMG_2.HEIC", "IMG_3.HEIC");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, parallelism: 1);
        var stopAt = _analyzer.Calls + 2;
        _analyzer.Meanwhile = _ => _analyzer.Calls == stopAt ? stop.CancelAsync() : Task.CompletedTask;

        await Assert.ThrowsAsync<OperationCanceledException>(() => service.ReadWaitingAsync("read", stop.Token));

        await Assert.That((await _repo.GetAllAsync(ct)).Count(p => p.Waiting is null)).IsEqualTo(1);
        await Assert.That((_progress.Get("read").PicturesRead, _progress.Get("read").CompletedUtc is not null)).IsEqualTo((1, true));
    }

    [Test]
    public async Task One_That_Still_Cannot_Be_Read_Goes_On_Waiting(CancellationToken ct)
    {
        await WaitedForAsync(ct, "IMG_1.HEIC");
        _analyzer.Missing = SystemPart.HevcVideoExtensions;

        await _service.ReadWaitingAsync("read", ct);

        await Assert.That((await _repo.GetAllAsync(ct)).Single().Waiting).IsEqualTo(WaitingReason.Hevc);
        await Assert.That(_progress.Get("read").PicturesRead).IsEqualTo(0);
        _log.Verify(l => l.Log("read", "Info", "Reading 1 iPhone photo that waited"), Times.Once);
        _log.Verify(l => l.Log("read", "Info", "Finished: 0 read, 1 still waiting, 0 unreadable, 0 passed over"), Times.Once);
    }

    [Test]
    public async Task Reading_Those_That_Waited_Says_How_Long_It_Will_Take_And_Is_No_Scan_Of_The_Folders(CancellationToken ct)
    {
        var before = await WaitedForAsync(ct, "IMG_1.HEIC", "IMG_2.HEIC");
        File.Delete(before["IMG_2.HEIC"].SourcePath);
        var history = new History();
        history.Scans.Add(new ScanRecord { Seconds = 200, Read = 100, Total = 100 });
        // Nowhere to write what it does, as a scan may have none.
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, history: history);

        await service.ReadWaitingAsync("read", ct);

        await Assert.That((_progress.Get("read").ExpectedSeconds, history.Scans.Count, (await _repo.GetAllAsync(ct)).Count)).IsEqualTo(((double?)4, 1, 2));
    }

    [Test]
    public async Task A_Photo_An_Earlier_Version_Had_Read_Waits_Too_Where_It_Can_No_Longer_Be(CancellationToken ct)
    {
        _analyzer.Missing = SystemPart.HevcVideoExtensions;
        var path = Write("IMG_1.HEIC", FakeAnalyzer.Heic + "one");
        var before = TestPhotos.Make("IMG_1.HEIC", folder: _root.FullName, version: ScanExecutionService.AnalysisVersion - 1);
        before.Sharpness = 12;
        await _repo.AddOrUpdateAsync(before, ct);

        await Assert.That((await ScanAsync(ct)).Waiting).IsEqualTo(1);

        var waiting = (await _repo.GetAllAsync(ct)).Single();
        await Assert.That((waiting.SourcePath, waiting.Waiting, waiting.Signature, waiting.Sharpness)).IsEqualTo((path, (WaitingReason?)WaitingReason.Hevc, (byte[]?)null, (double?)null));
    }

    [Test]
    public async Task A_Record_Written_By_An_Earlier_Version_Of_The_Scan_Is_Read_Again(CancellationToken ct)
    {
        var path = Write("a.jpg", "picture a");
        var info = new FileInfo(path);
        await _repo.AddOrUpdateAsync(new Photo
        {
            SourcePath = path, FileName = "a.jpg", FileSizeBytes = info.Length, FileModifiedUtc = info.LastWriteTimeUtc,
            ContentHash = "RECORDED-BEFORE", AnalysisVersion = ScanExecutionService.AnalysisVersion - 1, IsKept = true
        }, ct);

        var summary = await ScanAsync(ct);

        await Assert.That((summary.Analyzed, summary.Unchanged)).IsEqualTo((1, 0));
        var photo = (await _repo.GetAllAsync(ct)).Single();
        await Assert.That(photo.AnalysisVersion).IsEqualTo(ScanExecutionService.AnalysisVersion);
        await Assert.That(photo.ContentHash).IsNotEqualTo("RECORDED-BEFORE");
        await Assert.That(photo.IsKept).IsTrue();
    }

    [Test]
    public async Task A_Record_Names_How_Its_Picture_Was_Read_And_One_Read_Another_Way_Is_Read_Again(CancellationToken ct)
    {
        _analyzer.Names.Add("Stand-in's fallback");
        Write("a.jpg", "picture a");
        Write("b.heic", FakeAnalyzer.ByFallback + "picture b");
        Write("broken.heic", FakeAnalyzer.Undecodable);
        Write("clip.mov", "a video");
        await ScanAsync(ct);
        var photos = (await _repo.GetAllAsync(ct)).ToDictionary(p => p.FileName);
        await Assert.That((photos["a.jpg"].ReadBy, photos["b.heic"].ReadBy, photos["broken.heic"].ReadBy, photos["clip.mov"].ReadBy))
            .IsEqualTo(("Stand-in", "Stand-in's fallback", null, null));
        photos["a.jpg"].IsKept = true;
        await _repo.AddOrUpdateAsync(photos["a.jpg"], ct);

        // Each name the decoder still reads by stands, its fallback's too.
        await Assert.That((await ScanAsync(ct, instance: "again")).Unchanged).IsEqualTo(4);

        // The same library on another chip, whose decoder reads by a name of its own: what was decoded is read again.
        _analyzer.Names[0] = "Another";
        var summary = await ScanAsync(ct, instance: "moved");
        await Assert.That((summary.Analyzed, summary.Unchanged)).IsEqualTo((1, 3));
        var a = (await _repo.GetAllAsync(ct)).Single(p => p.FileName == "a.jpg");
        await Assert.That((a.ReadBy, a.IsKept, a.Id)).IsEqualTo(("Another", true, photos["a.jpg"].Id));
    }

    [Test]
    public async Task Once_A_Decoder_Is_Found_To_Have_Changed_The_Next_Scan_Reads_Every_Picture_Again_And_Those_It_Refused(CancellationToken ct)
    {
        var readings = new MemoryDecoderReadingStore();
        // The program as it starts, on the same records.
        ScanExecutionService Started() => new(_repo, new Sha256ImageHashingService(), new NoticingAnalyzer(_analyzer, [new CheckPicture("JPEG", "check"u8.ToArray())], readings, NullLogger<NoticingAnalyzer>.Instance),
            Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, _log.Object);
        Write("a.jpg", "picture a");
        Write("DSC1.HIF", FakeAnalyzer.ForGood(WaitingReason.Camera) + "one");
        var request = new ScanRequest(_root.FullName, null, true);
        await Started().RunAsync(request, "first", ct);
        await Assert.That((await Started().RunAsync(request, "second", ct)).Unchanged).IsEqualTo(2);

        // The system's update: the scan waits for the check, so that every record it writes goes by one name.
        _analyzer.Signature = TestPhotos.Signature(0.2);
        var updated = Started();
        await Assert.That(await updated.RunAsync(request, "third", ct)).IsEqualTo(new ScanSummary(Total: 2, Analyzed: 1, Unchanged: 0, Unreadable: 0, Pruned: 0, Waiting: 1));
        await Assert.That((await _repo.GetAllAsync(ct)).Single(p => p.FileName == "a.jpg").ReadBy).IsEqualTo("Stand-in, change 1");
        await Assert.That((await Started().RunAsync(request, "fourth", ct)).Unchanged).IsEqualTo(2);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_Scan_Waits_Until_The_Decoder_Has_Been_Checked(bool onlyWaiting, CancellationToken ct)
    {
        Write("a.jpg", "picture a");
        var hold = new TaskCompletionSource();
        _analyzer.Checked = hold.Task;
        Task scan = onlyWaiting ? _service.ReadWaitingAsync("read", ct) : ScanAsync(ct);
        await Assert.That(await Task.WhenAny(scan, Task.Delay(200, ct)) == scan).IsFalse();
        hold.SetResult();
        await scan;
    }

    [Test]
    public async Task Of_Several_Identical_Files_Read_At_The_Same_Time_One_Is_Decoded_And_All_Have_Its_Measures_And_Preview(CancellationToken ct)
    {
        // Held in the decoder until the other files have had time to get there too, should nothing stop them.
        _analyzer.Takes = TimeSpan.FromMilliseconds(200);
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, parallelism: 4);
        foreach (var name in new[] { "a.jpg", "b.jpg", "c.jpg", "d.jpg" }) Write(name, "one picture");
        Write("other.jpg", "another picture");

        var summary = await service.RunAsync(new ScanRequest(_root.FullName, null, true), "scan", ct);

        await Assert.That(summary).IsEqualTo(new ScanSummary(Total: 5, Analyzed: 5, Unchanged: 0, Unreadable: 0, Pruned: 0));
        await Assert.That(_analyzer.Calls).IsEqualTo(2);
        var copies = (await _repo.GetAllAsync(ct)).Where(p => p.FileName != "other.jpg").ToList();
        await Assert.That(copies.Count).IsEqualTo(4);
        foreach (var copy in copies)
        {
            await Assert.That((copy.Width, copy.Height, copy.Format, copy.EncodedQuality, copy.ReadBy, copy.Sharpness)).IsEqualTo((640, 480, "JPEG", 90, "Stand-in", 250.5));
            await Assert.That(copy.PerceptualHash).IsEqualTo(FakeAnalyzer.HashOf("one picture").ToString("X16"));
            await Assert.That(copy.Signature!.Length).IsEqualTo(TestPhotos.SignatureLength);
            await Assert.That(await _thumbnails.GetAsync(copy.ContentHash!, ct)).IsNotNull();
        }
        // Each is a file of its own all the same: one to keep, and three copies of it.
        await Assert.That(copies.Select(p => p.Id).Distinct().Count()).IsEqualTo(4);
        await Assert.That(DuplicateAnalysisService.Analyze(copies, ct: ct).Duplicates.Single().Members.Count).IsEqualTo(3);
    }

    [Test]
    public async Task An_Hdr_Photo_Is_Recorded_As_One_And_So_Is_Its_Identical_Copy(CancellationToken ct)
    {
        Write("a.heic", FakeAnalyzer.Hdr + "photo");
        Write("b.heic", FakeAnalyzer.Hdr + "photo");
        Write("c.jpg", "an ordinary one");

        await ScanAsync(ct);

        await Assert.That(_analyzer.Calls).IsEqualTo(2);
        await Assert.That((await _repo.GetAllAsync(ct)).Where(p => p.IsHdr).Select(p => p.FileName)).IsEquivalentTo(["a.heic", "b.heic"]);
    }

    [Test]
    public async Task A_Copy_Found_In_A_Later_Scan_Takes_The_Measures_On_Record_And_Keeps_What_Is_Its_Own(CancellationToken ct)
    {
        Write("a.jpg", "one picture");
        await ScanAsync(ct);
        var a = (await _repo.GetAllAsync(ct)).Single();
        a.IsKept = true;
        await _repo.AddOrUpdateAsync(a, ct);
        Write("Screenshots/copy.jpg", "one picture");

        var summary = await ScanAsync(ct, instance: "later");

        await Assert.That((summary.Analyzed, summary.Unchanged, _analyzer.Calls)).IsEqualTo((1, 1, 1));
        var copy = (await _repo.GetAllAsync(ct)).Single(p => p.FileName == "copy.jpg");
        await Assert.That((copy.PerceptualHash, copy.Width, copy.Sharpness, copy.ReadBy)).IsEqualTo((a.PerceptualHash, 640, 250.5, "Stand-in"));
        await Assert.That((copy.IsKept, copy.IsScreenshot, copy.Id == a.Id)).IsEqualTo((false, true, false));
    }

    [Test]
    public async Task A_Copy_Does_Not_Take_The_Measures_Of_A_Record_Read_Another_Way(CancellationToken ct)
    {
        // Two records whose files this scan cannot open, and so leaves as they were: one by a decoder of another name, one of an earlier version.
        var renamed = Write("renamed.jpg", "one picture");
        var earlier = Write("earlier.jpg", "another picture");
        await ScanAsync(ct);
        foreach (var photo in await _repo.GetAllAsync(ct))
            await _repo.AddOrUpdateAsync(TestPhotos.Make(photo.FileName, folder: _root.FullName, contentHash: photo.ContentHash, hash: 0xFF,
                readBy: photo.FileName == "renamed.jpg" ? "Another" : "Stand-in",
                version: ScanExecutionService.AnalysisVersion - (photo.FileName == "earlier.jpg" ? 1 : 0)), ct);
        _disk.Fail("read", renamed);
        _disk.Fail("read", earlier);
        Write("copy of renamed.jpg", "one picture");
        Write("copy of earlier.jpg", "another picture");

        await ScanAsync(ct, instance: "again");

        await Assert.That(_analyzer.Calls).IsEqualTo(4);
        var photos = (await _repo.GetAllAsync(ct)).ToDictionary(p => p.FileName);
        await Assert.That(photos["copy of renamed.jpg"].PerceptualHash).IsEqualTo(FakeAnalyzer.HashOf("one picture").ToString("X16"));
        await Assert.That(photos["copy of earlier.jpg"].PerceptualHash).IsEqualTo(FakeAnalyzer.HashOf("another picture").ToString("X16"));
    }

    [Test]
    public async Task When_The_First_Of_Identical_Files_Could_Not_Be_Read_The_Next_Is_Read_Itself(CancellationToken ct)
    {
        // A decoder that failed once, as one does short of memory, then reads the same bytes; and bytes none can read.
        _analyzer.FailsFirst = 1;
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, parallelism: 1);
        foreach (var name in new[] { "a.jpg", "b.jpg", "c.jpg" }) Write(name, "one picture");
        foreach (var name in new[] { "x.heic", "y.heic" }) Write(name, FakeAnalyzer.Undecodable);

        var summary = await service.RunAsync(new ScanRequest(_root.FullName, null, true), "scan", ct);

        await Assert.That((summary.Analyzed, summary.Unreadable)).IsEqualTo((2, 3));
        // Failed, read, then taken from the second; and each of the two that cannot be read tried.
        await Assert.That(_analyzer.Calls).IsEqualTo(4);
        var photos = await _repo.GetAllAsync(ct);
        await Assert.That(photos.Count(p => p.FileName.EndsWith(".jpg") && p.PerceptualHash is not null)).IsEqualTo(2);
        await Assert.That(photos.Where(p => p.FileName.EndsWith(".heic")).All(p => p.PerceptualHash is null && p.ReadBy is null)).IsTrue();
    }

    [Test]
    public async Task A_Copy_Whose_Preview_Is_Gone_Is_Decoded_So_That_It_Has_One(CancellationToken ct)
    {
        Write("a.jpg", "one picture");
        await ScanAsync(ct);
        _thumbnails.Saved.Clear();
        Write("copy.jpg", "one picture");

        await ScanAsync(ct, instance: "again");

        await Assert.That(_analyzer.Calls).IsEqualTo(2);
        await Assert.That(_thumbnails.Saved.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_Copy_Whose_Preview_Cannot_Be_Opened_Is_Decoded_And_Recorded_All_The_Same(CancellationToken ct)
    {
        Write("a.jpg", "one picture");
        await ScanAsync(ct);
        _thumbnails.CannotBeRead = true;
        Write("copy.jpg", "one picture");

        var summary = await ScanAsync(ct, instance: "again");

        await Assert.That((summary.Analyzed, summary.Unreadable, _analyzer.Calls)).IsEqualTo((1, 0, 2));
        await Assert.That((await _repo.GetAllAsync(ct)).Count(p => p.PerceptualHash is not null)).IsEqualTo(2);
    }

    [Test]
    public async Task A_Phone_Does_Not_Take_The_Measures_Of_A_Picture_It_Has_Not_Labelled_Yet(CancellationToken ct)
    {
        // The phone is still fetching what it labels with, then has it.
        _analyzer.LabelsPictures = true;
        Write("a.jpg", "one picture");
        await ScanAsync(ct);
        _analyzer.Labels = ["dog"];
        Write("copy.jpg", "one picture");

        await ScanAsync(ct, instance: "again");

        await Assert.That(_analyzer.Calls).IsEqualTo(2);
        foreach (var photo in await _repo.GetAllAsync(ct))
            await Assert.That(photo.Labels).IsEquivalentTo(["dog"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task While_A_Phone_Cannot_Label_Yet_Identical_Files_In_One_Scan_Are_Still_Decoded_Once(CancellationToken ct)
    {
        _analyzer.LabelsPictures = true;
        foreach (var name in new[] { "a.jpg", "b.jpg", "c.jpg" }) Write(name, "one picture");

        await ScanAsync(ct);

        await Assert.That(_analyzer.Calls).IsEqualTo(1);
        // Left with no labels, so that the next scan reads them once the phone can.
        await Assert.That((await _repo.GetAllAsync(ct)).Count(p => p.PerceptualHash is not null && p.Labels is null)).IsEqualTo(3);
    }

    [Test]
    public async Task Files_Whose_Records_Are_Out_Of_Date_Count_In_The_Time_A_Scan_Is_Expected_To_Take(CancellationToken ct)
    {
        var history = new History();
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk,
            parallelism: 2, history: history, time: new SteppingClock());
        foreach (var name in new[] { "a.jpg", "b.jpg", "c.jpg" }) Write(name, name);
        await service.RunAsync(new ScanRequest(_root.FullName, null, true), "first", ct);
        await _repo.AddOrUpdateAsync(TestPhotos.Make("a.jpg", folder: _root.FullName, version: ScanExecutionService.AnalysisVersion - 1), ct);
        history.Scans.Insert(0, new ScanRecord { Seconds = 200, Read = 100, Total = 100 });

        // One of an earlier version, at two seconds a file.
        await service.RunAsync(new ScanRequest(_root.FullName, null, true), "second", ct);
        await Assert.That(_progress.Get("second").ExpectedSeconds).IsEqualTo(2);

        // Every one of them, once the decoder reads by another name.
        _analyzer.Names[0] = "Another";
        history.Scans.Insert(0, new ScanRecord { Seconds = 200, Read = 100, Total = 100 });
        await service.RunAsync(new ScanRequest(_root.FullName, null, true), "third", ct);
        await Assert.That(_progress.Get("third").ExpectedSeconds).IsEqualTo(6);
    }

    [Test]
    public async Task Names_The_Latest_Pictures_Read_That_Have_A_Preview_Read_Again_Or_Not(CancellationToken ct)
    {
        Write("a.jpg", "picture a");
        Write("broken.heic", FakeAnalyzer.Undecodable);
        Write("clip.mov", "a video");

        await ScanAsync(ct);
        var a = (await _repo.GetAllAsync(ct)).Single(p => p.FileName == "a.jpg").Id.ToString();
        await Assert.That(_progress.Get("scan").Recent).IsEquivalentTo([a]);

        // A picture skipped as unchanged has its preview already.
        await ScanAsync(ct, instance: "again");
        await Assert.That(_progress.Get("again").Recent).IsEquivalentTo([a]);
    }

    [Test]
    public async Task Reports_Progress_As_It_Goes(CancellationToken ct)
    {
        for (int i = 0; i < 100; i++) Write($"{i}.jpg", $"picture {i}");
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, _log.Object);
        await service.RunAsync(new ScanRequest(_root.FullName, null, true), "many", ct);
        _log.Verify(l => l.Log("many", "Info", "Processed 100/100 files"), Times.Once);
        await Assert.That(_progress.Get("many").OverallPercent).IsEqualTo(100);
    }


    [Test]
    public async Task A_File_Touched_Without_Changing_Size_Is_Read_Again(CancellationToken ct)
    {
        var path = Write("a.jpg", "picture a");
        await ScanAsync(ct);
        File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddMinutes(5));

        var summary = await ScanAsync(ct, instance: "again");

        await Assert.That((summary.Analyzed, summary.Unchanged)).IsEqualTo((1, 0));
        await Assert.That((await _repo.GetAllAsync(ct)).Single().FileModifiedUtc).IsEqualTo(File.GetLastWriteTimeUtc(path));
    }

    [Test]
    public async Task A_Record_Without_A_Modified_Time_Is_Read_Again(CancellationToken ct)
    {
        var path = Write("a.jpg", "picture a");
        await _repo.AddOrUpdateAsync(new Photo
        {
            SourcePath = path, FileName = "a.jpg", FileSizeBytes = new FileInfo(path).Length,
            ContentHash = "RECORDED-BEFORE", AnalysisVersion = ScanExecutionService.AnalysisVersion
        }, ct);

        var summary = await ScanAsync(ct);

        await Assert.That((summary.Analyzed, summary.Unchanged)).IsEqualTo((1, 0));
        var photo = (await _repo.GetAllAsync(ct)).Single();
        await Assert.That(photo.FileModifiedUtc).IsEqualTo(new FileInfo(path).LastWriteTimeUtc);
        await Assert.That(photo.ContentHash).IsNotEqualTo("RECORDED-BEFORE");
    }

    [Test]
    public async Task A_Video_That_Vanishes_As_The_Scan_Starts_Is_Counted_Unreadable(CancellationToken ct)
    {
        var gone = Write("a.mov", "same size AAAA");
        Write("b.mov", "same size BBBB");
        // The folder has been listed by the time the totals are reported; the file goes just after.
        var progress = new Mock<IScanProgressStore>();
        progress.Setup(p => p.SetTotals(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>())).Callback(() => File.Delete(gone));
        var service = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, progress.Object, _disk, _log.Object, parallelism: 1);

        var summary = await service.RunAsync(new ScanRequest(_root.FullName, null, true), "scan", ct);

        await Assert.That(summary).IsEqualTo(new ScanSummary(Total: 2, Analyzed: 1, Unchanged: 0, Unreadable: 1, Pruned: 0));
        var remaining = (await _repo.GetAllAsync(ct)).Single();
        await Assert.That(remaining.FileName).IsEqualTo("b.mov");
        await Assert.That(remaining.ContentHash).IsNull(); // with the other gone, nothing shares its size
    }

    [Test]
    public async Task Scans_The_Same_With_Nowhere_To_Log(CancellationToken ct)
    {
        var quiet = new ScanExecutionService(_repo, new Sha256ImageHashingService(), _analyzer, Mock.Of<IPhotoMetadataExtractor>(), _thumbnails, _progress, _disk, parallelism: 1);
        var missing = Path.Combine(_root.FullName, "no-such-folder");
        await Assert.That(await quiet.RunAsync(new ScanRequest(missing, null, true), "typo", ct)).IsEqualTo(new ScanSummary(0, 0, 0, 0, 0));

        for (int i = 0; i < 97; i++) Write($"{i}.jpg", $"picture {i}");
        _analyzer.Missing = SystemPart.HevcVideoExtensions;
        Write("waits.heic", FakeAnalyzer.Heic);
        Write("broken.heic", FakeAnalyzer.Undecodable);
        _disk.Fail("read", Write("locked.jpg", "another picture"));
        var summary = await quiet.RunAsync(new ScanRequest(_root.FullName, null, true), "quiet", ct);

        await Assert.That(summary).IsEqualTo(new ScanSummary(Total: 100, Analyzed: 97, Unchanged: 0, Unreadable: 2, Pruned: 0, Waiting: 1));
        await Assert.That(_progress.Get("quiet").OverallPercent).IsEqualTo(100);
        _log.VerifyNoOtherCalls();
    }

    private sealed class FakeAnalyzer : IImageAnalyzer
    {
        /// <summary>What a file holds that the analyzer cannot decode.</summary>
        public const string Undecodable = "not an image";
        private int _calls, _decodable;
        /// <summary>How long it takes over each picture.</summary>
        public TimeSpan Takes { get; set; }
        /// <summary>How many pictures it could decode it fails to, before it decodes any.</summary>
        public int FailsFirst { get; set; }
        /// <inheritdoc />
        public bool LabelsPictures { get; set; }
        /// <summary>What it names in every picture; null while it labels none.</summary>
        public IReadOnlyList<string>? Labels { get; set; }
        /// <summary>The names its readings go by, its main one first.</summary>
        public List<string> Names { get; } = ["Stand-in"];
        /// <summary>What a photo starts with that waits while <see cref="Missing"/> says something is.</summary>
        public const string Heic = "heic ";
        /// <inheritdoc />
        public SystemPart? Missing { get; set; }
        /// <summary>What a picture starts with that nothing here reads, for this reason.</summary>
        public static string ForGood(WaitingReason reason) => $"never {reason} ";
        /// <summary>The kind of picture nothing read before that is read now; null for none.</summary>
        public WaitingReason? Reads { get; set; }
        /// <summary>What an HDR photo starts with.</summary>
        public const string Hdr = "hdr ";
        /// <summary>What a file read by the decoder's fallback starts with.</summary>
        public const string ByFallback = "fallback ";
        /// <inheritdoc />
        public IReadOnlyCollection<string> DecoderNames => Names;
        /// <summary>What it measures of every picture's pixels.</summary>
        public byte[] Signature { get; set; } = new byte[TestPhotos.SignatureLength];
        /// <summary>Done once it is known whether it has changed.</summary>
        public Task Checked { get; set; } = Task.CompletedTask;
        /// <inheritdoc />
        public Task CheckedAsync(CancellationToken ct) => Checked.WaitAsync(ct);
        /// <summary>What happens elsewhere while a picture is decoded, given what its file holds.</summary>
        public Func<string, Task>? Meanwhile { get; set; }
        /// <summary>How many pictures were decoded.</summary>
        public int Calls => _calls;

        /// <inheritdoc />
        public async Task<ImageAnalysis> AnalyzeAsync(Stream imageStream, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            await Task.Delay(Takes, ct);
            using var reader = new StreamReader(imageStream, leaveOpen: true);
            var content = await reader.ReadToEndAsync(ct);
            if (Meanwhile is not null) await Meanwhile(content);
            ct.ThrowIfCancellationRequested();
            if (content.StartsWith(Heic) && Missing is { } missing) throw new WaitingPictureException(missing);
            foreach (var reason in Enum.GetValues<WaitingReason>())
                if (reason != Reads && content.StartsWith(ForGood(reason))) throw new WaitingPictureException(reason, new UnreadableImageException("not read here")) { IsHdr = reason == WaitingReason.Hdr };
            // Those it never decodes are not counted, as they may come first: each system lists a folder in its own order.
            if (content == Undecodable || Interlocked.Increment(ref _decodable) <= FailsFirst) throw new UnreadableImageException("no decode delegate");
            return new ImageAnalysis(640, 480, "JPEG", 90, HashOf(content), Signature, [1, 2, 3], content.StartsWith(ByFallback) ? Names[^1] : Names[0], Sharpness: 250.5, Labels, IsHdr: content.StartsWith(Hdr));
        }

        // Different content gives an unrelated hash, as different pictures do.
        /// <summary>A hash of some content: different content gives an unrelated hash, as different pictures do.</summary>
        public static ulong HashOf(string content)
            => BitConverter.ToUInt64(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(content)));

        /// <inheritdoc />
        public Task<byte[]> PreviewAsync(Stream imageStream, CancellationToken ct) => throw new NotSupportedException();

        /// <inheritdoc />
        public Task<byte[]> RenderJpegAsync(Stream imageStream, int maxEdge, CancellationToken ct) => throw new NotSupportedException();
    }

    /// <summary>Records in which one is moved elsewhere just before it is first asked for by its path.</summary>
    private sealed class MovedMeanwhile(IPhotoRepository records, string path, Func<Task> move) : IPhotoRepository
    {
        private bool _moved;
        /// <inheritdoc />
        public long Version => records.Version;
        /// <inheritdoc />
        public async Task<Photo?> GetByPathAsync(string asked, CancellationToken ct)
        {
            if (asked == path && !_moved) { _moved = true; await move(); }
            return await records.GetByPathAsync(asked, ct);
        }
        /// <inheritdoc />
        public Task AddOrUpdateAsync(Photo photo, CancellationToken ct) => records.AddOrUpdateAsync(photo, ct);
        /// <inheritdoc />
        public Task SaveAllAsync(IReadOnlyList<Photo> photos, CancellationToken ct) => records.SaveAllAsync(photos, ct);
        /// <inheritdoc />
        public Task<Photo?> GetAsync(PhotoId id, CancellationToken ct) => records.GetAsync(id, ct);
        /// <inheritdoc />
        public Task<IReadOnlyList<Photo>> GetByHashAsync(string hash, CancellationToken ct) => records.GetByHashAsync(hash, ct);
        /// <inheritdoc />
        public Task<IReadOnlyList<Photo>> GetAllAsync(CancellationToken ct) => records.GetAllAsync(ct);
        /// <inheritdoc />
        public Task DeleteAsync(PhotoId id, CancellationToken ct) => records.DeleteAsync(id, ct);
        /// <inheritdoc />
        public Task DeleteAllAsync(IReadOnlyList<PhotoId> ids, CancellationToken ct) => records.DeleteAllAsync(ids, ct);
        /// <inheritdoc />
        public Task<int> ClearAsync(CancellationToken ct) => records.ClearAsync(ct);
    }

    /// <summary>Previews in memory.</summary>
    private sealed class FakeThumbnails : IThumbnailStore
    {
        /// <summary>The previews kept, by hash.</summary>
        public System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Saved { get; } = new();
        /// <inheritdoc />
        public Task SaveAsync(string contentHash, byte[] jpeg, CancellationToken ct) { Saved[contentHash] = jpeg; return Task.CompletedTask; }
        /// <inheritdoc />
        public Task<byte[]?> GetAsync(string contentHash, CancellationToken ct)
            => CannotBeRead ? throw new UnauthorizedAccessException("Access to the preview is denied.") : Task.FromResult(Saved.GetValueOrDefault(contentHash));
        /// <summary>Whether the previews are there but cannot be opened, as another program or the disk may have it.</summary>
        public bool CannotBeRead { get; set; }
        /// <inheritdoc />
        public Task ClearAsync(CancellationToken ct) { Saved.Clear(); return Task.CompletedTask; }
        /// <inheritdoc />
        public Task RemoveAsync(IReadOnlyCollection<string> contentHashes, CancellationToken ct) { foreach (var hash in contentHashes) Saved.TryRemove(hash, out _); return Task.CompletedTask; }
    }
}
