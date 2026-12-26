using System.Buffers.Binary;
using System.Security.Cryptography;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Exif.Makernotes;
using Trovolve.Domain.ValueObjects;
using Directory = MetadataExtractor.Directory;

namespace Trovolve.Infrastructure.Metadata;

/// <summary>
/// Reads what an iPhone or iPad writes of a capture into every picture made from it (<see cref="CaptureDetails"/>). Only
/// Apple's: which of them a conversion keeps and an edit changes was measured on no other files (issues 44 and 180).
/// </summary>
internal static class AppleCapture
{
    // Apple's own tags, which it has never documented.
    private const int PhotoIdentifier = 0x002B, SceneFlags = 0x0025, PictureRecord = 0x0054;

    // What a binary property list ends with: how wide its numbers are, which thing in it holds the rest, and where the list
    // of places is.
    private const int TrailerLength = 32;

    // Far longer than any text Apple writes here, and short enough to keep with every picture.
    private const int LongestText = 100;

    /// <summary>
    /// What the file's directories say of the capture; null when no Apple device made it, or when some of it cannot be read,
    /// as that may be the mark of an edit.
    /// </summary>
    public static CaptureDetails? Read(IReadOnlyList<Directory> directories)
    {
        var main = directories.OfType<ExifIfd0Directory>().FirstOrDefault();
        if (main?.GetString(ExifDirectoryBase.TagMake)?.Trim() != "Apple") return null;
        var picture = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
        var apple = directories.OfType<AppleMakernoteDirectory>().FirstOrDefault();
        var record = apple?.GetByteArray(PictureRecord);
        var editRecord = Fingerprint(record);
        string? identifier = Text(apple, PhotoIdentifier), software = Text(main, ExifDirectoryBase.TagSoftware);
        if ((record is not null && editRecord is null) || identifier?.Length > LongestText || software?.Length > LongestText) return null;
        return new CaptureDetails(
            identifier,
            Number(apple, SceneFlags),
            Number(picture, ExifDirectoryBase.TagCustomRendered),
            editRecord,
            Number(main, ExifDirectoryBase.TagOrientation),
            Number(picture, ExifDirectoryBase.TagExifImageWidth),
            Number(picture, ExifDirectoryBase.TagExifImageHeight),
            software);
    }

    private static string? Text(Directory? directory, int tag) => directory?.GetString(tag)?.Trim() is { Length: > 0 } text ? text : null;

    private static int? Number(Directory? directory, int tag) => directory is not null && directory.TryGetInt32(tag, out var number) ? number : null;

    // Apple's record is a binary property list: a few short names, each with a number or a yes or no. A conversion writes it
    // afresh, its entries in another order and packed another way, so it is what the entries say that is compared, never the
    // bytes. Null when it is anything else, or damaged.
    private static string? Fingerprint(ReadOnlySpan<byte> list)
    {
        if (list.Length < 8 + TrailerLength || !list.StartsWith("bplist00"u8)) return null;
        var trailer = list[^TrailerLength..];
        var body = list[..^TrailerLength];
        // One byte is enough to number the few things in it.
        int placeWidth = trailer[6], numberWidth = trailer[7];
        if (placeWidth is not (1 or 2) || numberWidth != 1) return null;
        var table = BinaryPrimitives.ReadUInt64BigEndian(trailer[24..]);
        if (table > (ulong)body.Length) return null;
        var places = body[(int)table..];

        var entries = ThingAt(body, places, placeWidth, trailer[23]);
        // Under fifteen of them, their count is in the first byte.
        if (entries.IsEmpty || entries[0] >> 4 != 0xD) return null;
        var count = entries[0] & 0xF;
        if (count is 0 or 0xF || entries.Length < 1 + 2 * count) return null;

        var said = new string[count];
        for (int i = 0; i < count; i++)
        {
            var name = NameOrValue(ThingAt(body, places, placeWidth, entries[1 + i]));
            var value = NameOrValue(ThingAt(body, places, placeWidth, entries[1 + count + i]));
            if (name.IsEmpty || value.IsEmpty) return null;
            said[i] = $"{Convert.ToHexString(name)}={Convert.ToHexString(value)}";
        }
        Array.Sort(said, StringComparer.Ordinal);
        // Sixty-four bits of it, as it is only ever compared, and thousands of records keep one.
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(string.Join(';', said))).AsSpan(0, 8));
    }

    // The list from where the thing with this number starts; empty when it has none.
    private static ReadOnlySpan<byte> ThingAt(ReadOnlySpan<byte> body, ReadOnlySpan<byte> places, int placeWidth, int number)
    {
        var at = number * placeWidth;
        if (at + placeWidth > places.Length) return default;
        int start = placeWidth == 1 ? places[at] : BinaryPrimitives.ReadUInt16BigEndian(places[at..]);
        return start < body.Length ? body[start..] : default;
    }

    // A yes or no, a number, or a short text, with the byte that says which; empty for anything else, or one cut short.
    private static ReadOnlySpan<byte> NameOrValue(ReadOnlySpan<byte> thing)
    {
        if (thing.IsEmpty) return default;
        int kind = thing[0] >> 4, size = thing[0] & 0xF;
        var length = kind switch { 0 => 1, 1 or 2 => 1 + (1 << size), 5 when size < 0xF => 1 + size, _ => int.MaxValue };
        return length <= thing.Length ? thing[..length] : default;
    }
}
