using System.Buffers.Binary;
using System.Text;

namespace Trovolve.Domain.Imaging;

/// <summary>What a HEIF file says of its photo's colours.</summary>
/// <param name="Primaries">Which red, green and blue its numbers are of, as video numbers them (ISO/IEC 23091-2): 1 for standard ones, 12 for Display P3, 2 when it does not say.</param>
/// <param name="Transfer">The curve they follow, numbered likewise.</param>
/// <param name="Matrix">How they were turned into a brightness and two numbers of colour, numbered likewise.</param>
/// <param name="IsFullRange">Whether they use every level, or video's narrower range.</param>
/// <param name="Profile">The colour profile (ICC) it carries, which says more than the numbers; null for none.</param>
public sealed record HeifColour(int Primaries, int Transfer, int Matrix, bool IsFullRange, byte[]? Profile)
{
    /// <summary>What <see cref="Primaries"/> says of an iPhone's own colours, Display P3.</summary>
    public const int DisplayP3 = 12;

    /// <summary>A file that names nothing: an iPhone's numbers, which its profile then explains, use every level.</summary>
    internal static HeifColour Unnamed { get; } = new(2, 2, 2, IsFullRange: true, Profile: null);
}

/// <summary>One coded picture of a photo cut into tiles: where its bytes are, and what the decoder is told before it.</summary>
/// <param name="Pieces">Its bytes, in one piece or several.</param>
/// <param name="Settings">How it is coded.</param>
internal sealed record HeifTile(IReadOnlyList<ReadOnlyMemory<byte>> Pieces, HevcSettings Settings);

/// <summary>What a file says of how its pictures are coded in HEVC.</summary>
/// <param name="ParameterSets">What the decoder is told first, each part after a start code.</param>
/// <param name="LengthSize">How many bytes give the length of each part of a coded picture.</param>
internal sealed record HevcSettings(byte[] ParameterSets, int LengthSize);

/// <summary>A photo cut into tiles.</summary>
/// <param name="Width">The photo's width, before it is turned.</param>
/// <param name="Height">Its height.</param>
/// <param name="Across">How many tiles there are side by side.</param>
/// <param name="TileWidth">The width of each.</param>
/// <param name="TileHeight">The height of each.</param>
/// <param name="Tiles">The tiles, row by row.</param>
/// <param name="Turns">How the photo is turned and mirrored, in the order it is to be done.</param>
internal sealed record HeifGrid(int Width, int Height, int Across, int TileWidth, int TileHeight, IReadOnlyList<HeifTile> Tiles, IReadOnlyList<HeifTurn> Turns);

/// <summary>One turn or mirror of a photo.</summary>
internal enum HeifTurn
{
    /// <summary>A quarter turn against the clock.</summary>
    QuarterLeft,
    /// <summary>Top and bottom swapped.</summary>
    TopToBottom,
    /// <summary>Left and right swapped.</summary>
    LeftToRight,
}

/// <summary>
/// What a HEIF file (ISO/IEC 23008-12), as iPhones save photos in, says of its photo: where its coded pictures are, and how
/// they are put together. A photo comes from anywhere, so every place, length and count is checked: one that points outside
/// the file is an <see cref="InvalidDataException"/>, and a file that asks for something not read here a
/// <see cref="NotSupportedException"/>. A list ends where the box that holds it does, and what is named many times over
/// is read once, so that a small file cannot ask for much time or memory.
/// </summary>
public sealed class HeifFile
{
    // What a HEIF file is made of: a name, and what it holds, other boxes among it.
    private readonly record struct Box(string Name, long Start, long End);

    // What is read, or can be passed over even when the file says it must be understood: none of these changes the pixels.
    private static readonly HashSet<string> Understood = ["ispe", "pixi", "colr", "hvcC", "irot", "imir", "pasp", "clli", "mdcv", "auxC"];
    private static readonly HashSet<string> Transparency = ["urn:mpeg:hevc:2015:auxid:1", "urn:mpeg:mpegB:cicp:systems:auxiliary:alpha"];

    // What describes a photo takes a few thousand bytes, and what a decoder is told a few hundred: far above any real one.
    private const int MostDescribed = 16 << 20, MostTold = 0xFFFF;
    // Longer than the name of any picture beside a photo that is looked for.
    private const int LongestName = 64;

    private readonly byte[] _file;
    private readonly long _primary;
    private readonly List<Box> _shared;
    private readonly Dictionary<long, string> _kinds = [];
    // Where each item's properties are listed, and in how many bytes each.
    private readonly Dictionary<long, (long At, int Size)> _properties = [];
    private readonly Dictionary<long, long> _places = [];
    private readonly List<(string Name, long From, long[] To)> _ties = [];
    private readonly (int Offset, int Length, int Base, int Index, int Version) _sizes;
    private readonly Box? _inside;

    private HeifFile(byte[] file)
    {
        _file = file;
        var whole = new Box("", 0, file.Length);
        if (Find(whole, "meta") is not { } meta) throw Find(whole, "moov") is null ? new InvalidDataException("The file has no meta.") : new NotSupportedException("The file holds pictures that follow one another, and no photo.");
        if (meta.End - meta.Start > MostDescribed) throw new NotSupportedException("The file says more of its photo than is read here.");
        meta = meta with { Start = meta.Start + 4 };
        var pitm = Required(meta, "pitm");
        var at = pitm.Start + 4;
        _primary = Number(ref at, Byte(pitm.Start) == 0 ? 2 : 4);

        var iinf = Required(meta, "iinf");
        at = iinf.Start + 4;
        for (var left = Number(ref at, Byte(iinf.Start) == 0 ? 2 : 4); left > 0; left--)
        {
            var infe = BoxAt(at, iinf.End);
            at = infe.Start + 4;
            // The two versions before these name no kind, and hold no pictures.
            var id = Number(ref at, Byte(infe.Start) == 2 ? 2 : 4);
            _kinds[id] = Name(at + 2);
            at = infe.End;
        }

        if (Find(meta, "iref") is { } iref)
            foreach (var tie in Boxes(iref with { Start = iref.Start + 4 }))
            {
                var wide = Byte(iref.Start) == 0 ? 2 : 4;
                at = tie.Start;
                var from = Number(ref at, wide);
                var count = Number(ref at, 2);
                if (count * wide > tie.End - at) throw new InvalidDataException("The file ties a picture to more than it names.");
                var to = new long[count];
                for (var i = 0; i < to.Length; i++) to[i] = Number(ref at, wide);
                _ties.Add((tie.Name, from, to));
            }

        var iprp = Required(meta, "iprp");
        _shared = [.. Boxes(Required(iprp, "ipco"))];
        foreach (var ipma in Boxes(iprp).Where(b => b.Name == "ipma")) PlaceProperties(ipma);

        _inside = Find(meta, "idat");
        var iloc = Required(meta, "iloc");
        at = iloc.Start + 4;
        var sizes = (int)Number(ref at, 2);
        _sizes = (sizes >> 12, sizes >> 8 & 15, sizes >> 4 & 15, Byte(iloc.Start) == 0 ? 0 : sizes & 15, Byte(iloc.Start));
        if (new[] { _sizes.Offset, _sizes.Length, _sizes.Base, _sizes.Index }.Any(s => s is not (0 or 4 or 8))) throw new InvalidDataException("The file gives places in numbers of an unknown size.");
        for (var left = Number(ref at, _sizes.Version < 2 ? 2 : 4); left > 0; left--)
        {
            _places[Number(ref at, _sizes.Version < 2 ? 2 : 4)] = at;
            // Only passed over here, as most items are never read: how it is given, where its places start, and the places.
            at += (_sizes.Version == 0 ? 0 : 2) + 2 + _sizes.Base;
            var pieces = Number(ref at, 2);
            at += pieces * (_sizes.Index + _sizes.Offset + _sizes.Length);
        }

        Colour = ReadColour();
    }

    /// <summary>What the file says of its photo's colours, or of its photo's tiles where it says nothing of the photo itself.</summary>
    public HeifColour Colour { get; }

    /// <summary>Reads what a file says of itself.</summary>
    /// <param name="file">The whole file.</param>
    /// <exception cref="InvalidDataException">It is damaged.</exception>
    public static HeifFile Read(byte[] file) => new(file);

    /// <summary>The photo's tiles, and how they are put together.</summary>
    /// <param name="largestEdge">The widest and tallest a photo and its tiles may be.</param>
    /// <exception cref="InvalidDataException">The file is damaged, or its photo larger than that.</exception>
    /// <exception cref="NotSupportedException">The photo is not made of tiles, or something about it is not read here.</exception>
    internal HeifGrid Grid(int largestEdge)
    {
        if (Kind(_primary) != "grid") throw new NotSupportedException("The photo is not made of tiles.");
        var beside = _ties.Where(t => t.Name == "auxl" && t.To.Contains(_primary)).Select(t => t.From).Distinct();
        if (beside.SelectMany(Properties).Any(p => p.Name == "auxC" && Transparency.Contains(Words(p))))
            throw new NotSupportedException("The photo is transparent in places.");
        var turns = Properties(_primary).SelectMany(Turns).ToList();

        var grid = Pieces(_primary).SelectMany(p => p.ToArray()).ToArray();
        if (grid.Length > 0 && grid[0] != 0) throw new NotSupportedException("The photo's tiles are described in a newer way.");
        var wide = grid.Length > 1 && (grid[1] & 1) != 0;
        if (grid.Length < (wide ? 12 : 8)) throw new InvalidDataException("The description of the photo's tiles is cut short.");
        int down = grid[2] + 1, across = grid[3] + 1;
        var (width, height) = wide
            ? (BinaryPrimitives.ReadUInt32BigEndian(grid.AsSpan(4)), BinaryPrimitives.ReadUInt32BigEndian(grid.AsSpan(8)))
            : (BinaryPrimitives.ReadUInt16BigEndian(grid.AsSpan(4)), (uint)BinaryPrimitives.ReadUInt16BigEndian(grid.AsSpan(6)));
        CheckSize(width, height, largestEdge);

        var ids = _ties.FirstOrDefault(t => t.Name == "dimg" && t.From == _primary).To ?? [];
        if (ids.Length != across * down) throw new InvalidDataException($"The photo has {ids.Length} tiles where it says {across * down}.");
        (long Width, long Height)? size = null;
        long coded = 0;
        var settings = new Dictionary<Box, HevcSettings>();
        var read = new Dictionary<long, HeifTile>();
        var tiles = new List<HeifTile>(ids.Length);
        foreach (var id in ids)
        {
            if (!read.TryGetValue(id, out var one)) read[id] = one = Tile(id);
            coded += one.Pieces.Sum(p => (long)p.Length);
            if (coded > _file.Length) throw new InvalidDataException("The photo's tiles are more than the file holds.");
            tiles.Add(one);
        }
        var tile = size!.Value;
        CheckSize(tile.Width, tile.Height, largestEdge);
        if (tile.Width * across < width || tile.Height * down < height) throw new InvalidDataException("The photo's tiles do not cover it.");
        return new HeifGrid((int)width, (int)height, across, (int)tile.Width, (int)tile.Height, tiles, turns);

        HeifTile Tile(long id)
        {
            if (Kind(id) != "hvc1") throw new NotSupportedException("The photo's tiles are not in HEVC.");
            var has = Properties(id);
            if (has.SelectMany(Turns).Any()) throw new NotSupportedException("The photo's tiles are turned one by one.");
            var at = Property(has, "ispe").Start + 4;
            var its = (Number(ref at, 4), Number(ref at, 4));
            if (its != (size ??= its)) throw new InvalidDataException("The photo's tiles are not all of one size.");
            var hvcC = Property(has, "hvcC");
            if (!settings.TryGetValue(hvcC, out var how)) settings[hvcC] = how = Settings(hvcC);
            return new HeifTile(Pieces(id), how);
        }
    }

    /// <summary>A coded picture as a decoder takes it: each of its parts after a start code, in place of its length.</summary>
    /// <exception cref="InvalidDataException">A part is longer than what is left of the picture.</exception>
    internal static byte[] WithStartCodes(HeifTile tile)
    {
        var coded = tile.Pieces.Count == 1 ? tile.Pieces[0].Span : tile.Pieces.SelectMany(p => p.ToArray()).ToArray();
        var length = tile.Settings.LengthSize;
        using var parts = new MemoryStream(coded.Length + 16);
        while (coded.Length > 0)
        {
            long size = 0;
            for (var i = 0; i < length; i++) size = size << 8 | (i < coded.Length ? coded[i] : 0L);
            if (length + size > coded.Length) throw new InvalidDataException("A part of the photo is cut short.");
            parts.Write([0, 0, 0, 1]);
            parts.Write(coded.Slice(length, (int)size));
            coded = coded[(length + (int)size)..];
        }
        return parts.ToArray();
    }

    private static void CheckSize(long width, long height, int largestEdge)
    {
        if (width == 0 || height == 0 || width > largestEdge || height > largestEdge)
            throw new InvalidDataException($"The picture says it is {width:N0} × {height:N0} pixels, which is none Trovolve reads.");
    }

    // The colours of the photo itself, or of its first tile where the photo says nothing, as cameras write them.
    private HeifColour ReadColour()
    {
        var first = _ties.Where(t => t.Name == "dimg" && t.From == _primary).SelectMany(t => t.To).Take(1);
        foreach (var id in first.Prepend(_primary))
        {
            var colours = Properties(id).Where(p => p.Name == "colr").ToList();
            if (colours.Count == 0) continue;
            var colour = HeifColour.Unnamed;
            foreach (var box in colours)
            {
                var at = box.Start + 4;
                colour = Name(box.Start) switch
                {
                    "nclx" => colour with { Primaries = (int)Number(ref at, 2), Transfer = (int)Number(ref at, 2), Matrix = (int)Number(ref at, 2), IsFullRange = Byte(at) >= 0x80 },
                    "prof" or "rICC" => colour with { Profile = Rest(box, at).ToArray() },
                    _ => colour,
                };
            }
            return colour;
        }
        return HeifColour.Unnamed;
    }

    private IEnumerable<HeifTurn> Turns(Box property) => property.Name switch
    {
        "irot" => Enumerable.Repeat(HeifTurn.QuarterLeft, Byte(property.Start) & 3),
        // The standard's words can be read either way; this is how ImageIO and libheif read them.
        "imir" => [(Byte(property.Start) & 1) == 0 ? HeifTurn.TopToBottom : HeifTurn.LeftToRight],
        _ => [],
    };

    private HevcSettings Settings(Box hvcC)
    {
        if ((Byte(hvcC.Start + 16) & 3) != 1 || (Byte(hvcC.Start + 17) & 7) != 0 || (Byte(hvcC.Start + 18) & 7) != 0)
            throw new NotSupportedException("The photo's samples are not of eight bits with a colour for each four pixels.");
        var at = hvcC.Start + 23;
        using var sets = new MemoryStream();
        for (var kinds = Byte(hvcC.Start + 22); kinds > 0; kinds--)
        {
            at++;
            for (var left = Number(ref at, 2); left > 0; left--)
            {
                var length = Number(ref at, 2);
                sets.Write([0, 0, 0, 1]);
                sets.Write(Part(at, length));
                at += length;
                if (sets.Length > MostTold) throw new InvalidDataException("A decoder is to be told more than any photo needs.");
            }
        }
        if (at > hvcC.End) throw new InvalidDataException("What a decoder is to be told is longer than what holds it.");
        return new HevcSettings(sets.ToArray(), (Byte(hvcC.Start + 21) & 3) + 1);
    }

    // Only passed over here, as most items' are never read.
    private void PlaceProperties(Box ipma)
    {
        var at = ipma.Start + 4;
        int id = Byte(ipma.Start) == 0 ? 2 : 4, size = (Byte(ipma.Start + 3) & 1) == 0 ? 1 : 2;
        for (var left = Number(ref at, 4); left > 0; left--)
        {
            _properties[Number(ref at, id)] = (at, size);
            at += 1 + Byte(at) * size;
            if (at > ipma.End) throw new InvalidDataException("The file lists properties of more pictures than it names.");
        }
    }

    private List<Box> Properties(long item)
    {
        var has = new List<Box>();
        if (!_properties.TryGetValue(item, out var listed)) return has;
        var at = listed.At;
        // The top bit of each number says whether the property must be understood.
        var must = listed.Size == 1 ? 0x80 : 0x8000;
        for (var left = Number(ref at, 1); left > 0; left--)
        {
            var which = (int)Number(ref at, listed.Size);
            var index = which & (must - 1);
            // Nought is none.
            if (index == 0) continue;
            if (index > _shared.Count) throw new InvalidDataException("A picture has a property the file does not hold.");
            var property = _shared[index - 1];
            has.Add((which & must) != 0 && !Understood.Contains(property.Name) ? property with { Name = Unknown } : property);
        }
        return has;
    }

    // What a property is called that must be understood, and is not.
    private const string Unknown = "?";

    private string Kind(long item) => _kinds.TryGetValue(item, out var kind) ? kind : throw new InvalidDataException("The file names a picture it does not hold.");

    private static Box Property(List<Box> has, string name)
        => has.Any(p => p.Name == name) ? has.First(p => p.Name == name) : throw new InvalidDataException($"A tile of the photo has no {name}.");

    // Where an item's bytes are. No more of them than the file holds: a crafted one can name the same bytes over and over.
    private List<ReadOnlyMemory<byte>> Pieces(long item)
    {
        if (Properties(item).Any(p => p.Name is Unknown or "clap")) throw new NotSupportedException("The photo is changed in a way that is not known here.");
        if (!_places.TryGetValue(item, out var at)) throw new InvalidDataException("The file does not say where a picture is.");
        var method = _sizes.Version == 0 ? 0 : Number(ref at, 2) & 15;
        if (method > 1 || Number(ref at, 2) != 0) throw new NotSupportedException("A picture is kept within another, or in another file.");
        var from = method == 0 ? new Box("", 0, _file.Length) : _inside ?? throw new InvalidDataException("The file does not hold what it says is inside it.");
        var start = Number(ref at, _sizes.Base);
        var pieces = new List<ReadOnlyMemory<byte>>();
        long whole = 0;
        for (var left = Number(ref at, 2); left > 0; left--)
        {
            at += _sizes.Index;
            var offset = Number(ref at, _sizes.Offset);
            var length = Number(ref at, _sizes.Length);
            if (length == 0) throw new NotSupportedException("A picture runs to the end of what holds it.");
            var size = from.End - from.Start;
            whole += length;
            if (start > size || offset > size - start || length > size - start - offset || whole > size) throw new InvalidDataException("A picture lies outside the file.");
            pieces.Add(_file.AsMemory((int)(from.Start + start + offset), (int)length));
        }
        return pieces;
    }

    private Box Required(Box within, string name) => Find(within, name) ?? throw new InvalidDataException($"The file has no {name}.");

    private Box? Find(Box within, string name)
    {
        foreach (var box in Boxes(within))
            if (box.Name == name) return box;
        return null;
    }

    private IEnumerable<Box> Boxes(Box within)
    {
        for (var at = within.Start; at < within.End;)
        {
            var box = BoxAt(at, within.End);
            yield return box;
            at = box.End;
        }
    }

    // The box at a place: its name, and where what it holds starts and ends.
    private Box BoxAt(long start, long end)
    {
        var at = start;
        var size = Number(ref at, 4);
        var name = Name(at);
        at += 4;
        // One says that the size follows, in eight bytes; nought, that the box is the last.
        size = size switch { 0 => end - start, 1 => Number(ref at, 8), _ => size };
        if (size < at - start || size > end - start) throw new InvalidDataException("A part of the file is longer than what holds it.");
        return new Box(name, at, start + size);
    }

    // What a box holds from a place on: nothing when it ends before that.
    private ReadOnlySpan<byte> Rest(Box box, long at) => Part(at, Math.Max(0, box.End - at));

    private int Byte(long at) => Part(at, 1)[0];

    private string Name(long at) => Encoding.ASCII.GetString(Part(at, 4));

    // The words a box holds after its version, up to their end, or as many as are looked for.
    private string Words(Box box)
    {
        var words = Rest(box, box.Start + 4);
        words = words[..Math.Min(words.Length, LongestName)];
        var end = words.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? words : words[..end]);
    }

    // The number at a place, in so many bytes, none for nought. One no file is long enough for is as wrong as one cut short.
    private long Number(ref long at, int bytes)
    {
        ulong value = 0;
        foreach (var part in Part(at, bytes)) value = value << 8 | part;
        at += bytes;
        return value <= long.MaxValue ? (long)value : throw new InvalidDataException("The file gives a place no file reaches.");
    }

    private ReadOnlySpan<byte> Part(long at, long length)
        => at <= _file.Length && length <= _file.Length - at ? _file.AsSpan((int)at, (int)length) : throw new InvalidDataException("The file is cut short.");
}
