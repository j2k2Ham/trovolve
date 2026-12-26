using LiteDB;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Infrastructure.Persistence;

/// <summary>Scans' records of each file, kept in the database, one record per file, and in memory for reading.</summary>
/// <remarks>
/// Nearly every screen asks for all the records, some every few seconds, and making 48,000 of them afresh from the database
/// took two seconds and half a gigabyte each time (#191). They are read once, as the store is made; every change goes to
/// the database first and then to those in memory, and whoever asks is given copies, to change as they like.
/// Each method answers at once; its token is checked first, as nothing it does takes long enough to stop part way.
/// </remarks>
internal sealed class LiteDbPhotoRepository : IPhotoRepository
{
    private readonly LiteDatabase _db;
    private readonly ILiteCollection<PhotoDocument> _col;
    // The same records as the database holds them, so that what is written is turned into its form once and kept in memory from it.
    private readonly ILiteCollection<BsonDocument> _stored;
    // One writer at a time, for as long as the database takes; whoever reads waits only for what is in memory to change.
    private readonly object _writeLock = new();
    // The records as the database gives them back, in the order of their ids as it lists them; and by path and by
    // checksum. Changed and read under a lock on the first; a record in them is never itself changed, only replaced.
    private readonly SortedDictionary<Guid, Photo> _records = [];
    private readonly Dictionary<string, Photo> _byPath = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Photo>> _byHash = new(StringComparer.Ordinal);
    private long _version;

    /// <summary>Uses the database the other stores share, which its owner disposes.</summary>
    public LiteDbPhotoRepository(LiteDatabase db)
    {
        _db = db;
        LiteDbMapping.Prepare<CaptureDocument>();
        LiteDbMapping.Prepare<PhotoDocument>();
        _col = _db.GetCollection<PhotoDocument>("photos");
        _stored = _db.GetCollection("photos");
        _col.EnsureIndex(x => x.ContentHash);
        _col.EnsureIndex(x => x.PathKey);
        ReadAll();
    }

    /// <inheritdoc />
    public long Version => Interlocked.Read(ref _version);

    /// <inheritdoc />
    public Task AddOrUpdateAsync(Photo photo, CancellationToken ct) => SaveAllAsync([photo], ct);

    /// <inheritdoc />
    public Task SaveAllAsync(IReadOnlyList<Photo> photos, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var docs = photos.Select(PhotoDocument.From).Select(d => (d.Id, d.PathKey, Stored: _db.Mapper.ToDocument(d))).ToList();
        lock (_writeLock)
        {
            // The record a file had is taken away and its new one kept together, so that a crash between leaves neither gone.
            _db.Together(() =>
            {
                foreach (var doc in docs)
                {
                    // A file has one record: a different record for the same path is replaced, not joined.
                    foreach (var other in _col.Find(x => x.PathKey == doc.PathKey).Where(x => x.Id != doc.Id).ToList())
                        _col.Delete(other.Id);
                    _stored.Upsert(doc.Stored);
                }
            });
            lock (_records) foreach (var doc in docs) Hold(AsRead(doc.Stored));
        }
        Interlocked.Increment(ref _version);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(PhotoId id, CancellationToken ct) => DeleteAllAsync([id], ct);

    /// <inheritdoc />
    public Task DeleteAllAsync(IReadOnlyList<PhotoId> ids, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_writeLock)
        {
            _db.Together(() => { foreach (var id in ids) _col.Delete(id.Value); });
            lock (_records) foreach (var id in ids) LetGo(id.Value);
        }
        Interlocked.Increment(ref _version);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<int> ClearAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        int removed;
        lock (_writeLock)
        {
            removed = _col.DeleteAll();
            lock (_records)
            {
                _records.Clear();
                _byPath.Clear();
                _byHash.Clear();
            }
        }
        Interlocked.Increment(ref _version);
        return Task.FromResult(removed);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Photo>> GetAllAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Photo[] all;
        lock (_records) all = [.. _records.Values];
        return Task.FromResult<IReadOnlyList<Photo>>(Array.ConvertAll(all, p => p.Copy()));
    }

    /// <inheritdoc />
    public Task<Photo?> GetAsync(PhotoId id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_records) return Task.FromResult(_records.GetValueOrDefault(id.Value)?.Copy());
    }

    /// <inheritdoc />
    public Task<Photo?> GetByPathAsync(string path, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var key = PhotoPath.Key(path);
        lock (_records) return Task.FromResult(_byPath.GetValueOrDefault(key)?.Copy());
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Photo>> GetByHashAsync(string hash, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_records) return Task.FromResult<IReadOnlyList<Photo>>([.. _byHash.GetValueOrDefault(hash, []).Select(p => p.Copy())]);
    }

    // Reads every record into memory. Databases written before records were keyed by path can hold several records for
    // one file, which would make a file look like a duplicate of itself: one record is kept per path.
    private void ReadAll()
    {
        foreach (var doc in _col.FindAll().ToList())
        {
            var key = PhotoPath.Key(doc.SourcePath);
            if (_byPath.ContainsKey(key)) { _col.Delete(doc.Id); continue; }
            Hold(doc.ToEntity());
            if (doc.PathKey == key) continue;
            doc.PathKey = key;
            _col.Update(doc);
        }
    }

    // The record as reading it from the database gives it: LiteDB trims text and keeps none that is empty.
    private Photo AsRead(BsonDocument stored) => _db.Mapper.ToObject<PhotoDocument>(stored).ToEntity();

    // Puts a record among those in memory, in place of the one it had and of any other of the same file.
    private void Hold(Photo photo)
    {
        var pathKey = PhotoPath.Key(photo.SourcePath);
        LetGo(photo.Id.Value);
        if (_byPath.TryGetValue(pathKey, out var other)) LetGo(other.Id.Value);
        _records[photo.Id.Value] = photo;
        _byPath[pathKey] = photo;
        if (photo.ContentHash is not { } hash) return;
        if (!_byHash.TryGetValue(hash, out var same)) _byHash[hash] = same = [];
        same.Add(photo);
    }

    // Takes a record from those in memory, if it is among them.
    private void LetGo(Guid id)
    {
        if (!_records.Remove(id, out var photo)) return;
        _byPath.Remove(PhotoPath.Key(photo.SourcePath));
        if (photo.ContentHash is not { } hash) return;
        var same = _byHash[hash];
        same.Remove(photo);
        if (same.Count == 0) _byHash.Remove(hash);
    }
}
