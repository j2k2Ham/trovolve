using System.Text;
using Trovolve.Domain.Services;

namespace Trovolve.Tests;

/// <summary>
/// A HEIC written box by box, its photo cut into tiles as an iPhone cuts one, or whole as some cameras keep it. What it holds in place of HEVC is
/// <see cref="StandInHevc"/>'s to read. Everything a test may want otherwise is a property to set.
/// </summary>
internal sealed class TestHeif
{
    private const int Primary = 1, FirstTile = 10, Extra = 900;

    /// <summary>The photo's size, before it is turned.</summary>
    public (int Width, int Height) Size { get; set; } = (6, 4);
    /// <summary>The size of each tile.</summary>
    public (int Width, int Height) Tile { get; set; } = (4, 4);
    /// <summary>How many tiles across and down.</summary>
    public (int Across, int Down) Grid { get; set; } = (2, 1);
    /// <summary>What the primary picture is: a grid, or "hvc1" for one coded whole, of which <see cref="Tile"/> and <see cref="Grid"/> then say nothing.</summary>
    public string Kind { get; set; } = "grid";
    /// <summary>What each tile is.</summary>
    public string TileKind { get; set; } = "hvc1";
    /// <summary>The boxes of the photo's own, after its size: its colours, and how it is turned.</summary>
    public List<byte[]> Boxes { get; set; } = [];
    /// <summary>The boxes of each tile's own, after its size and settings.</summary>
    public List<byte[]> TileBoxes { get; set; } = [];
    /// <summary>How the samples are coded: 1 for 4:2:0, 2 for 4:2:2 and 3 for 4:4:4, and the bits of brightness and of colour.</summary>
    public (int Chroma, int Luma, int Colour) Coding { get; set; } = (1, 8, 8);
    /// <summary>How many bytes each part's length takes in the coded pictures.</summary>
    public int LengthSize { get; set; } = 4;
    /// <summary>The second of the two parts a decoder is told before each picture, where the picture says its own colours (as TestSequence writes them); one of nonsense says none.</summary>
    public byte[] Told { get; set; } = [8];
    /// <summary>Another picture beside the photo, tied to it as an iPhone ties an HDR gain map, by what it says it is; null for none.</summary>
    public string? Beside { get; set; }
    /// <summary>Whether what that picture says it is ends in a nought, as it should.</summary>
    public bool BesideEnds { get; set; } = true;
    /// <summary>Whether the file is written with the wide numbers a very large one needs.</summary>
    public bool Wide { get; set; }
    /// <summary>What stands in place of the grid's own description, where a test damages it.</summary>
    public byte[]? Description { get; set; }
    /// <summary>How many tiles the file ties to the photo; as many as it has places for when null.</summary>
    public int? Tied { get; set; }
    /// <summary>How the file says where its items are: 0 for a place in the file, 2 for one within another item.</summary>
    public int Method { get; set; }
    /// <summary>Whether the grid's description is kept inside the file's own description, as an iPhone keeps it.</summary>
    public bool Inside { get; set; }
    /// <summary>Whether each item is kept in two pieces, from a place the file names once for both.</summary>
    public bool InPieces { get; set; }
    /// <summary>Whether the last property of the photo and of its tiles must be understood.</summary>
    public bool Essential { get; set; } = true;
    /// <summary>The coded picture of a tile, by its number from nought: never a nought alone, which no coded picture is.</summary>
    public Func<int, byte[]> Coded { get; set; } = tile => [(byte)(tile + 1)];

    /// <summary>A box with this name and content.</summary>
    public static byte[] Box(string name, params byte[][] content)
    {
        byte[] inside = [.. content.SelectMany(c => c)];
        return [.. Long(8 + inside.Length), .. Encoding.ASCII.GetBytes(name), .. inside];
    }

    /// <summary>The colour box that names colours by numbers.</summary>
    public static byte[] Nclx(int primaries, int transfer, int matrix, bool full = true)
        => Box("colr", "nclx"u8.ToArray(), Short(primaries), Short(transfer), Short(matrix), [(byte)(full ? 0x80 : 0)]);

    /// <summary>The colour box that holds a profile.</summary>
    public static byte[] Profile(byte[] profile) => Box("colr", "prof"u8.ToArray(), profile);

    /// <summary>A turn of so many quarters, against the clock.</summary>
    public static byte[] Turned(int quarters) => Box("irot", [(byte)quarters]);

    /// <summary>A mirror: 0 swaps top and bottom, 1 left and right, as ImageIO and libheif read it.</summary>
    public static byte[] Mirrored(int axis) => Box("imir", [(byte)axis]);

    /// <summary>A crop: its size, and how far its middle is from the photo's, each in so many parts of a pixel.</summary>
    public static byte[] Cropped(int width, int height, int across = 0, int down = 0, int parts = 1)
        => Box("clap", Long(width), Long(parts), Long(height), Long(parts), Long(across), Long(parts), Long(down), Long(parts));

    /// <summary>The file.</summary>
    public byte[] Write()
    {
        var whole = Kind == "hvc1";
        var count = whole ? 0 : Tied ?? Grid.Across * Grid.Down;
        var tiles = Enumerable.Range(0, count).ToList();
        List<byte[]> properties = [Box("ispe", new byte[4], Long(Size.Width), Long(Size.Height)), .. whole ? [Settings()] : Array.Empty<byte[]>(), .. Boxes];
        var own = Enumerable.Range(1, properties.Count).ToList();
        properties.AddRange([Box("ispe", new byte[4], Long(Tile.Width), Long(Tile.Height)), Settings(), .. TileBoxes]);
        var tiled = Enumerable.Range(own.Count + 1, properties.Count - own.Count).ToList();
        List<(int Id, string Kind, byte[] Content, List<int> Has)> items = [(Primary, Kind, whole ? Lengthened(Coded(0)) : Description ?? Describe(), own),
            .. tiles.Select(t => (FirstTile + t, TileKind, Lengthened(Coded(t)), tiled))];
        if (Beside is not null)
        {
            properties.Add(Box("auxC", new byte[4], Encoding.ASCII.GetBytes(Beside), BesideEnds ? [0] : []));
            items.Add((Extra, "hvc1", [1, 2, 3], [properties.Count]));
        }

        var references = new List<byte[]>();
        if (!whole) references.Add(Box("dimg", Id(Primary), Short(count), [.. tiles.SelectMany(t => Id(FirstTile + t))]));
        if (Beside is not null) references.Insert(0, Box("auxl", Id(Extra), Short(1), Id(Primary)));
        var version = (byte)(Wide ? 1 : 0);
        byte[] Whole(int start)
        {
            var at = start;
            var places = items.SelectMany(i =>
            {
                var inside = Inside && i.Id == Primary;
                var from = inside ? 0 : at;
                int all = i.Content.Length, first = all / 2;
                // With two pieces the base says where the item starts, and each piece how far on it is.
                byte[] pieces = InPieces ? [.. Long(from), 0, 2, .. Offset(0), .. Offset(first), .. Offset(first), .. Offset(all - first)]
                    : [.. Wide ? new byte[8] : [], 0, 1, .. Offset(from), .. Offset(all)];
                at += inside ? 0 : all;
                return (byte[])[.. Id(i.Id), .. version > 0 || Method > 0 || Inside ? Short(inside ? 1 : Method) : [], 0, 0, .. pieces];
            }).ToArray();
            byte[] sizes = [(byte)(Wide ? 0x88 : 0x44), (byte)(Wide ? 0x80 : InPieces ? 0x40 : 0)];
            return Box("meta", new byte[4],
                Box("hdlr", new byte[25]),
                Box("pitm", [version, 0, 0, 0], Id(Primary)),
                Box("iinf", [version, 0, 0, 0], Id(items.Count), [.. items.SelectMany(i => Box("infe", [(byte)(Wide ? 3 : 2), 0, 0, 0], Id(i.Id), [0, 0], Encoding.ASCII.GetBytes(i.Kind), [0]))]),
                Box("iref", [version, 0, 0, 0], [.. references.SelectMany(r => r)]),
                Box("iprp", Box("ipco", [.. properties.SelectMany(p => p)]),
                    Box("ipma", [version, 0, 0, version], Long(items.Count), [.. items.SelectMany(i => (byte[])[.. Id(i.Id), (byte)i.Has.Count, .. i.Has.SelectMany((p, n) => Number(p, Essential && n == i.Has.Count - 1))])])),
                Box("iloc", [(byte)(Wide ? 2 : Method > 0 || Inside ? 1 : 0), 0, 0, 0], sizes, Id(items.Count), places),
                Inside ? Box("idat", items[0].Content) : []);
        }
        var head = Box("ftyp", "heic"u8.ToArray(), new byte[4], "mif1heic"u8.ToArray());
        var before = head.Length + Whole(0).Length + 8;
        return [.. head, .. Whole(before), .. Box("mdat", [.. items.Where(i => !Inside || i.Id != Primary).SelectMany(i => i.Content)])];

        byte[] Id(int id) => Wide ? Long(id) : Short(id);
        byte[] Offset(int n) => Wide ? [0, 0, 0, 0, .. Long(n)] : Long(n);
        byte[] Number(int property, bool essential) => Wide ? Short(property | (essential ? 0x8000 : 0)) : [(byte)(property | (essential ? 0x80 : 0))];
    }

    private byte[] Describe()
        => Wide ? [0, 1, (byte)(Grid.Down - 1), (byte)(Grid.Across - 1), .. Long(Size.Width), .. Long(Size.Height)]
            : [0, 0, (byte)(Grid.Down - 1), (byte)(Grid.Across - 1), .. Short(Size.Width), .. Short(Size.Height)];

    // What a decoder is told first: two parts here, 7 and 8, where a real file has three long ones.
    private byte[] Settings()
    {
        var box = new byte[23];
        (box[0], box[16], box[17], box[18], box[21], box[22]) = (1, (byte)(0xFC | Coding.Chroma), (byte)(0xF8 | (Coding.Luma - 8)), (byte)(0xF8 | (Coding.Colour - 8)), (byte)(0xFC | (LengthSize - 1)), 2);
        return Box("hvcC", box, [0xA0, 0, 1, 0, 1, 7], [0xA1, 0, 1, .. Short(Told.Length), .. Told]);
    }

    private byte[] Lengthened(byte[] part) => [.. Long(part.Length)[(4 - LengthSize)..], .. part];

    private static byte[] Long(int n) => [(byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n];

    private static byte[] Short(int n) => [(byte)(n >> 8), (byte)n];
}

/// <summary>
/// Stands in for a system's HEVC decoder: hands back known samples for each picture it is given, whatever system the tests
/// run on, and notes what it was asked.
/// </summary>
/// <param name="picture">What each coded picture decodes to, by its place in the file.</param>
internal sealed class StandInHevc(Func<HevcImage, int, HevcPicture> picture) : IHevcDecoder
{
    /// <summary>What it was given, in order.</summary>
    public List<HevcImage> Asked { get; } = [];

    /// <inheritdoc />
    public SystemPart? Missing { get; set; }

    /// <summary>The only kind it takes; every kind when null.</summary>
    public HevcSamples? Only { get; set; }

    /// <summary>The widest and highest picture it takes; any when null.</summary>
    public (int Width, int Height)? Largest { get; set; }

    /// <inheritdoc />
    public bool Takes(HevcSamples samples, int width, int height)
        => (Only is null || Only == samples) && (Largest is not { } largest || (width <= largest.Width && height <= largest.Height));

    /// <summary>One whose every picture is of one brightness and colour, in numbers of the kind the file says.</summary>
    public static StandInHevc Of(int luma, int cb, int cr) => new((image, _) => Even(image.Width, image.Height, luma, cb, cr, image.Samples));

    /// <summary>A picture of one brightness and colour.</summary>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="luma">How bright.</param>
    /// <param name="cb">How blue.</param>
    /// <param name="cr">How red.</param>
    /// <param name="samples">The kind of its numbers; an iPhone's when null.</param>
    public static HevcPicture Even(int width, int height, int luma, int cb, int cr, HevcSamples? samples = null)
    {
        var kind = samples ?? HevcSamples.Usual;
        var colours = kind.Across(width) * kind.Down(height);
        return new(width, height, Filled(width * height, luma), Filled(colours, cb), Filled(colours, cr), kind);

        byte[] Filled(int length, int value) => Plane(kind, Enumerable.Repeat(value, length));
    }

    /// <summary>Numbers as a picture of that kind holds them: a byte each, or two with the lower first.</summary>
    public static byte[] Plane(HevcSamples kind, IEnumerable<int> numbers)
        => [.. numbers.SelectMany(n => kind.Bytes == 1 ? (byte[])[(byte)n] : [(byte)n, (byte)(n >> 8)])];

    /// <inheritdoc />
    public IEnumerable<HevcPicture> Decode(IEnumerable<HevcImage> images, CancellationToken ct)
    {
        foreach (var image in images)
        {
            ct.ThrowIfCancellationRequested();
            Asked.Add(image);
            yield return picture(image, Asked.Count - 1);
        }
    }
}
