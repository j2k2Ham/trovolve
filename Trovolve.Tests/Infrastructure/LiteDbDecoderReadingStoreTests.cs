using LiteDB;
using Trovolve.Domain.Repositories;

namespace Trovolve.Tests.Infrastructure;

/// <summary>What each decoder made of the check pictures, kept in the database.</summary>
public class LiteDbDecoderReadingStoreTests
{
    [Test]
    public async Task Each_Decoders_Readings_Are_Kept_Apart_And_Those_Kept_Last_Take_The_Place_Of_The_Rest(CancellationToken ct)
    {
        using var db = new LiteDatabase(new MemoryStream());
        var store = db.DecoderReadings();
        await Assert.That(await store.GetAsync("6 Windows", ct)).IsSameReferenceAs(DecoderReadings.None);

        await store.SaveAsync("6 Windows", new DecoderReadings(new Dictionary<string, byte[]> { ["A"] = [1, 2], ["B"] = [3] }), ct);
        await store.SaveAsync("6 Another", new DecoderReadings(new Dictionary<string, byte[]> { ["A"] = [9] }, Changes: 3, TenBitsShut: true), ct);
        await store.SaveAsync("6 Windows", new DecoderReadings(new Dictionary<string, byte[]> { ["A"] = [1, 5] }, Changes: 1), ct);

        var windows = await db.DecoderReadings().GetAsync("6 Windows", ct);
        await Assert.That((windows.Changes, windows.TenBitsShut, string.Join(",", windows.Signatures.Keys), Convert.ToHexString(windows.Signatures["A"]))).IsEqualTo((1, false, "A", "0105"));
        var another = await store.GetAsync("6 Another", ct);
        await Assert.That((another.Changes, another.TenBitsShut, another.Signatures["A"].Single())).IsEqualTo((3, true, (byte)9));
    }
}
