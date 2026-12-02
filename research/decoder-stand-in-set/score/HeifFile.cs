// Issue #69: a HEIF reader of the kind Trovolve would need around the system's HEVC decoder. It finds the primary item,
// and for a grid its tiles in order with the grid's size, or for a single image the item itself; each coded item's bytes
// (from iloc, in the file or in idat) and its HEVC parameter sets (hvcC); and the primary item's rotation (irot), mirror
// (imir) and crop (clap, read but not applied by this prototype: the reader says when one is present).
using System.Buffers.Binary;
using System.Text;

namespace StandInProbe;

sealed class HeifFile
{
    public sealed record Coded(int Id, byte[] ParameterSets, byte[] Data, int LengthSize, int Width, int Height);

    public required int Width { get; init; }
    public required int Height { get; init; }
    public required int Columns { get; init; }
    public required int Rows { get; init; }
    public required List<Coded> Tiles { get; init; }
    public required int Quarters { get; init; }
    public required int? Mirror { get; init; }
    public required bool Cropped { get; init; }

    readonly record struct Box(string Type, int Body, int End);

    static Box At(byte[] f, int at)
    {
        long size = BinaryPrimitives.ReadUInt32BigEndian(f.AsSpan(at));
        var type = Encoding.ASCII.GetString(f, at + 4, 4);
        var body = at + 8;
        if (size == 1) { size = (long)BinaryPrimitives.ReadUInt64BigEndian(f.AsSpan(at + 8)); body += 8; }
        else if (size == 0) size = f.Length - at;
        return new Box(type, body, (int)(at + size));
    }

    static IEnumerable<Box> Children(byte[] f, int from, int to)
    {
        for (var at = from; at + 8 <= to;) { var b = At(f, at); yield return b; if (b.End <= at) yield break; at = b.End; }
    }

    static Box One(byte[] f, int from, int to, string type) => Children(f, from, to).First(b => b.Type == type);

    static ulong Read(byte[] f, ref int at, int bytes)
    {
        ulong v = 0;
        for (var i = 0; i < bytes; i++) v = (v << 8) | f[at++];
        return v;
    }

    public static HeifFile Read(byte[] f)
    {
        var meta = One(f, 0, f.Length, "meta");
        int start = meta.Body + 4, end = meta.End;
        var pitm = One(f, start, end, "pitm");
        var primary = f[pitm.Body] == 0 ? BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(pitm.Body + 4)) : (int)BinaryPrimitives.ReadUInt32BigEndian(f.AsSpan(pitm.Body + 4));

        // Item types.
        var types = new Dictionary<int, string>();
        var iinf = One(f, start, end, "iinf");
        var iinfBody = iinf.Body + 4 + (f[iinf.Body] == 0 ? 2 : 4);
        foreach (var infe in Children(f, iinfBody, iinf.End).Where(b => b.Type == "infe"))
        {
            var v = f[infe.Body]; var p = infe.Body + 4;
            var id = v >= 3 ? (int)Read(f, ref p, 4) : (int)Read(f, ref p, 2);
            p += 2;
            types[id] = Encoding.ASCII.GetString(f, p, 4);
        }

        // Where each item's bytes are.
        var locations = new Dictionary<int, byte[]>();
        var iloc = One(f, start, end, "iloc");
        var idat = Children(f, start, end).FirstOrDefault(b => b.Type == "idat");
        {
            var v = f[iloc.Body]; var p = iloc.Body + 4;
            int offsetSize = f[p] >> 4, lengthSize = f[p] & 15, baseSize = f[p + 1] >> 4, indexSize = v >= 1 ? f[p + 1] & 15 : 0;
            p += 2;
            var count = v < 2 ? (int)Read(f, ref p, 2) : (int)Read(f, ref p, 4);
            for (var i = 0; i < count; i++)
            {
                var id = v < 2 ? (int)Read(f, ref p, 2) : (int)Read(f, ref p, 4);
                var method = v >= 1 ? (int)(Read(f, ref p, 2) & 15) : 0;
                p += 2;
                var baseOffset = (long)Read(f, ref p, baseSize);
                var extents = (int)Read(f, ref p, 2);
                var bytes = new List<byte>();
                for (var e = 0; e < extents; e++)
                {
                    if (indexSize > 0) Read(f, ref p, indexSize);
                    var offset = (long)Read(f, ref p, offsetSize); var length = (long)Read(f, ref p, lengthSize);
                    var from = (method == 1 ? idat.Body : 0) + baseOffset + offset;
                    if (length == 0) length = (method == 1 ? idat.End : f.Length) - from;
                    bytes.AddRange(f.AsSpan((int)from, (int)length).ToArray());
                }
                locations[id] = [.. bytes];
            }
        }

        // The properties of each item.
        var iprp = One(f, start, end, "iprp");
        var ipco = One(f, iprp.Body, iprp.End, "ipco");
        var props = Children(f, ipco.Body, ipco.End).ToList();
        var associated = new Dictionary<int, List<Box>>();
        var ipma = One(f, iprp.Body, iprp.End, "ipma");
        {
            int v = f[ipma.Body], flags = f[ipma.Body + 3], p = ipma.Body + 4;
            var count = (int)Read(f, ref p, 4);
            for (var e = 0; e < count; e++)
            {
                var id = v < 1 ? (int)Read(f, ref p, 2) : (int)Read(f, ref p, 4);
                int n = f[p++];
                var list = associated[id] = [];
                for (var k = 0; k < n; k++)
                {
                    var index = (flags & 1) != 0 ? (int)(Read(f, ref p, 2) & 0x7fff) : f[p++] & 0x7f;
                    if (index > 0) list.Add(props[index - 1]);
                }
            }
        }

        Coded Item(int id)
        {
            var hvcC = associated[id].First(b => b.Type == "hvcC");
            var ispe = associated[id].First(b => b.Type == "ispe");
            var lengthSize = (f[hvcC.Body + 21] & 3) + 1;
            var sets = new List<byte>();
            var p = hvcC.Body + 22;
            int arrays = f[p++];
            for (var a = 0; a < arrays; a++)
            {
                p++;
                var nalus = (int)Read(f, ref p, 2);
                for (var k = 0; k < nalus; k++)
                {
                    var len = (int)Read(f, ref p, 2);
                    sets.AddRange([0, 0, 0, 1]); sets.AddRange(f.AsSpan(p, len).ToArray()); p += len;
                }
            }
            return new Coded(id, [.. sets], locations[id], lengthSize,
                (int)BinaryPrimitives.ReadUInt32BigEndian(f.AsSpan(ispe.Body + 4)), (int)BinaryPrimitives.ReadUInt32BigEndian(f.AsSpan(ispe.Body + 8)));
        }

        int width, height, columns = 1, rows = 1;
        List<Coded> tiles;
        if (types[primary] == "grid")
        {
            var g = locations[primary];
            rows = g[2] + 1; columns = g[3] + 1;
            var large = (g[1] & 1) != 0;
            width = large ? (int)BinaryPrimitives.ReadUInt32BigEndian(g.AsSpan(4)) : BinaryPrimitives.ReadUInt16BigEndian(g.AsSpan(4));
            height = large ? (int)BinaryPrimitives.ReadUInt32BigEndian(g.AsSpan(8)) : BinaryPrimitives.ReadUInt16BigEndian(g.AsSpan(6));
            var iref = One(f, start, end, "iref");
            var wide = f[iref.Body] != 0;
            var ids = new List<int>();
            foreach (var r in Children(f, iref.Body + 4, iref.End).Where(b => b.Type == "dimg"))
            {
                var p = r.Body;
                var from = wide ? (int)Read(f, ref p, 4) : (int)Read(f, ref p, 2);
                var n = (int)Read(f, ref p, 2);
                if (from != primary) continue;
                for (var k = 0; k < n; k++) ids.Add(wide ? (int)Read(f, ref p, 4) : (int)Read(f, ref p, 2));
            }
            tiles = [.. ids.Select(Item)];
        }
        else
        {
            var one = Item(primary);
            (width, height) = (one.Width, one.Height);
            tiles = [one];
        }
        var mine = associated[primary];
        var irot = mine.FirstOrDefault(b => b.Type == "irot");
        var imir = mine.FirstOrDefault(b => b.Type == "imir");
        return new HeifFile
        {
            Width = width, Height = height, Columns = columns, Rows = rows, Tiles = tiles,
            Quarters = irot.Type is null ? 0 : f[irot.Body] & 3,
            Mirror = imir.Type is null ? null : f[imir.Body] & 1,
            Cropped = mine.Any(b => b.Type == "clap"),
        };
    }

    // A coded item as Annex B: its parameter sets, then each NAL unit with a start code in place of its length.
    public static byte[] AnnexB(Coded c)
    {
        var o = new List<byte>(c.ParameterSets.Length + c.Data.Length + 64);
        o.AddRange(c.ParameterSets);
        for (var p = 0; p + c.LengthSize <= c.Data.Length;)
        {
            var len = 0;
            for (var k = 0; k < c.LengthSize; k++) len = (len << 8) | c.Data[p + k];
            p += c.LengthSize;
            o.AddRange([0, 0, 0, 1]); o.AddRange(c.Data.AsSpan(p, len).ToArray()); p += len;
        }
        return [.. o];
    }
}
