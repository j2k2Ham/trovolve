using LiteDB;
using Trovolve.Domain.Repositories;

namespace Trovolve.Infrastructure.Persistence;

/// <summary>What each decoder made of the check pictures, kept in the database with the records of the photos it read.</summary>
/// <remarks>Each method answers at once; its token is checked first, as nothing it does takes long enough to stop part way.</remarks>
internal sealed class LiteDbDecoderReadingStore : IDecoderReadingStore
{
    private readonly ILiteCollection<DecoderDocument> _decoders;

    /// <summary>Uses a database that other stores share; the caller disposes it.</summary>
    /// <param name="db">The shared database.</param>
    public LiteDbDecoderReadingStore(LiteDatabase db)
    {
        LiteDbMapping.Prepare<DecoderDocument>();
        LiteDbMapping.Prepare<ReadingDocument>();
        _decoders = db.GetCollection<DecoderDocument>("decoder_readings");
    }

    /// <inheritdoc />
    public Task<DecoderReadings> GetAsync(string decoder, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_decoders.FindById(decoder) is { } d
            ? new DecoderReadings(d.Readings.ToDictionary(r => r.Picture, r => r.Signature), d.Changes, d.TenBitsShut)
            : DecoderReadings.None);
    }

    /// <inheritdoc />
    public Task SaveAsync(string decoder, DecoderReadings readings, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _decoders.Upsert(new DecoderDocument
        {
            Id = decoder, Changes = readings.Changes, TenBitsShut = readings.TenBitsShut,
            Readings = [.. readings.Signatures.Select(s => new ReadingDocument { Picture = s.Key, Signature = s.Value })],
        });
        return Task.CompletedTask;
    }

    private sealed class DecoderDocument
    {
        /// <summary>The scan's version and the decoder's name: "6 Windows".</summary>
        [BsonId] public string Id { get; set; } = string.Empty;
        /// <summary>How many times it has changed.</summary>
        public int Changes { get; set; }
        /// <summary>Whether photos in ten bits are kept from it.</summary>
        public bool TenBitsShut { get; set; }
        /// <summary>What it made of each picture.</summary>
        public List<ReadingDocument> Readings { get; set; } = [];
    }

    private sealed class ReadingDocument
    {
        /// <summary>The check picture's checksum.</summary>
        public string Picture { get; set; } = string.Empty;
        /// <summary>What was made of it.</summary>
        public byte[] Signature { get; set; } = [];
    }
}
