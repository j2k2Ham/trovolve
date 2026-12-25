using System.Buffers.Binary;
using System.Text;

namespace Trovolve.Tests.LastingCheck;

/// <summary>
/// The colour box of a HEIC's primary picture, read and replaced for the tests: how the yardstick knows a picture's
/// colours where libheif does not say, and how the stand-in set's nclx twins are made (issue 65). It reads files of the
/// tests' own and trusts them; the program's reader, which trusts nothing, comes with issue 176.
/// </summary>
internal static class HeicColour
{
    /// <summary>The colour primaries an nclx box names Display P3 by.</summary>
    public const int DisplayP3Primaries = 12;

    // Where a box starts, where what it holds starts, and where it ends.
    private readonly record struct Box(string Type, int Start, int Body, int End);

    /// <summary>The primaries the primary picture's nclx box names; null when it has none.</summary>
    public static int? Primaries(byte[] heic)
        => PrimaryBoxes(heic).Where(b => Kind(heic, b) == "nclx").Select(b => (int?)BinaryPrimitives.ReadUInt16BigEndian(heic.AsSpan(b.Body + 4))).FirstOrDefault();

    /// <summary>The colour profile the primary picture carries; null when it has none.</summary>
    public static byte[]? Profile(byte[] heic)
        => PrimaryBoxes(heic).Where(b => IsProfile(heic, b)).Select(b => heic[(b.Body + 4)..b.End]).FirstOrDefault();

    /// <summary>
    /// The same file with the primary picture's profile replaced by an nclx box, its coded picture untouched: only the
    /// boxes around the colour box shrink, and what lies after it is found that much earlier.
    /// </summary>
    /// <param name="heic">A HEIC whose primary picture has one colour profile.</param>
    /// <param name="primaries">The primaries to name.</param>
    /// <param name="transfer">The transfer to name.</param>
    /// <param name="matrix">The matrix to name.</param>
    public static byte[] WithNclx(byte[] heic, int primaries, int transfer, int matrix)
    {
        var file = heic.ToArray();
        var profile = PrimaryBoxes(file).Single(b => IsProfile(file, b));
        byte[] nclx = [0, 0, 0, 19, .. "colrnclx"u8, 0, (byte)primaries, 0, (byte)transfer, 0, (byte)matrix, 0x80];
        var shorter = profile.End - profile.Start - nclx.Length;

        var meta = One(file, 0, file.Length, "meta");
        var properties = One(file, meta.Body + 4, meta.End, "iprp");
        // Every box is found before any is said to be shorter: what comes after a shortened one is no longer where it says.
        var places = One(file, meta.Body + 4, meta.End, "iloc");
        foreach (var around in new[] { meta, properties, One(file, properties.Body, properties.End, "ipco") })
            BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(around.Start), around.End - around.Start - shorter);
        MoveItems(file, places.Body, after: profile.Start, back: shorter);
        return [.. file[..profile.Start], .. nclx, .. file[profile.End..]];
    }

    private static bool IsProfile(byte[] file, Box colour) => Kind(file, colour) is "prof" or "rICC";

    private static string Kind(byte[] file, Box colour) => Encoding.ASCII.GetString(file, colour.Body, 4);

    // The colour boxes tied to the primary picture, among all the file's pictures share.
    private static IEnumerable<Box> PrimaryBoxes(byte[] file)
    {
        var meta = One(file, 0, file.Length, "meta");
        var pitm = One(file, meta.Body + 4, meta.End, "pitm");
        var at = pitm.Body + 4;
        var primary = Next(file, ref at, file[pitm.Body] == 0 ? 2 : 4);
        var iprp = One(file, meta.Body + 4, meta.End, "iprp");
        var ipco = One(file, iprp.Body, iprp.End, "ipco");
        var shared = Boxes(file, ipco.Body, ipco.End).ToList();
        return Properties(file, One(file, iprp.Body, iprp.End, "ipma").Body, primary).Select(n => shared[n - 1]).Where(b => b.Type == "colr");
    }

    // The numbers, from one, of the properties an item has.
    private static List<int> Properties(byte[] file, int body, long item)
    {
        bool wideItems = file[body] > 0, wideNumbers = (file[body + 3] & 1) != 0;
        var at = body + 4;
        for (var left = Next(file, ref at, 4); left > 0; left--)
        {
            var id = Next(file, ref at, wideItems ? 4 : 2);
            var numbers = new List<int>();
            for (var more = Next(file, ref at, 1); more > 0; more--)
                // The top bit says whether the property is essential.
                numbers.Add(wideNumbers ? (int)Next(file, ref at, 2) & 0x7FFF : (int)Next(file, ref at, 1) & 0x7F);
            if (id == item) return numbers.FindAll(n => n > 0);
        }
        return [];
    }

    // Every item kept in the file after a place, said to be so many bytes earlier.
    private static void MoveItems(byte[] file, int body, int after, int back)
    {
        int version = file[body], at = body + 4;
        int sizes = (int)Next(file, ref at, 2);
        int offsetSize = sizes >> 12, lengthSize = sizes >> 8 & 15, baseSize = sizes >> 4 & 15, indexSize = version > 0 ? sizes & 15 : 0;
        for (var items = Next(file, ref at, version < 2 ? 2 : 4); items > 0; items--)
        {
            at += version < 2 ? 2 : 4;
            // Only method 0 counts from the start of the file.
            var inFile = version == 0 || (Next(file, ref at, 2) & 15) == 0;
            at += 2;
            var from = Next(file, ref at, baseSize);
            if (from > 0) throw new NotSupportedException("The stand-in set's HEIC give each item's place outright.");
            for (var extents = Next(file, ref at, 2); extents > 0; extents--)
            {
                at += indexSize;
                var place = at;
                var offset = Next(file, ref at, offsetSize);
                at += lengthSize;
                if (inFile && offset > after) BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(place, offsetSize), (uint)(offset - back));
            }
        }
    }

    private static long Next(byte[] file, ref int at, int bytes)
    {
        long value = 0;
        for (var i = 0; i < bytes; i++) value = value << 8 | file[at++];
        return value;
    }

    private static Box One(byte[] file, int from, int to, string type) => Boxes(file, from, to).First(b => b.Type == type);

    private static IEnumerable<Box> Boxes(byte[] file, int from, int to)
    {
        while (from + 8 <= to)
        {
            var at = from;
            var size = Next(file, ref at, 4);
            var type = Encoding.ASCII.GetString(file, at, 4);
            at += 4;
            // One says the size follows, in eight bytes; nothing, that the box is the last.
            if (size == 1) size = Next(file, ref at, 8);
            else if (size == 0) size = to - from;
            yield return new Box(type, from, at, (int)(from + size));
            from += (int)size;
        }
    }
}
