namespace Trovolve.Tests;

/// <summary>
/// What an HEVC picture says of itself before it is decoded (a sequence parameter set, ITU-T H.265 7.3.2.2), written bit by
/// bit up to the colours it names. Everything a real one may say before them is a property to set, as each moves them on.
/// </summary>
internal sealed class TestSequence
{
    private readonly List<bool> _bits = [];

    /// <summary>The colours it names, as video numbers them; null for a description with none.</summary>
    public (int Primaries, int Transfer, int Matrix)? Colours { get; set; } = (1, 13, 6);
    /// <summary>Whether its numbers use every level; null when it says nothing of its picture's signal at all.</summary>
    public bool? Full { get; set; } = true;
    /// <summary>Whether it describes how its picture is to be shown at all.</summary>
    public bool Described { get; set; } = true;
    /// <summary>The layers under its first, by whether each has a profile and a level of its own.</summary>
    public (bool Profile, bool Level)[] Layers { get; set; } = [];
    /// <summary>How many layers it says it has under its first, where that is not so many as it has.</summary>
    public int? LayersSaid { get; set; }
    /// <summary>How many pixels share a colour, by HEVC's number.</summary>
    public int Chroma { get; set; } = 1;
    /// <summary>Whether its picture is cropped, and whether each layer is described apart.</summary>
    public bool Cropped { get; set; }
    /// <summary>Whether each of its layers says how many pictures it keeps, or the last for them all.</summary>
    public bool EachLayer { get; set; } = true;
    /// <summary>Its lists of how finely each frequency is kept: null for none, false for the usual ones, true for its own.</summary>
    public bool? OwnScaling { get; set; }
    /// <summary>Whether some of its blocks are not compressed.</summary>
    public bool Uncompressed { get; set; }
    /// <summary>How each picture depends on others, as film does: so many before and after it, or worked out from the set before.</summary>
    public (int Before, int After, bool[]? FromLast)[] Films { get; set; } = [];
    /// <summary>How many such sets it says it has, where that is not so many as it has.</summary>
    public int? FilmsSaid { get; set; }
    /// <summary>How many pictures it keeps for long; null for a film that keeps none.</summary>
    public int? KeptLong { get; set; }
    /// <summary>The shape of its pixels, by HEVC's number: 255 for one given in two numbers; null when it does not say.</summary>
    public int? PixelShape { get; set; }
    /// <summary>Whether it says how much of its edges a television may hide.</summary>
    public bool Edges { get; set; }
    /// <summary>A number longer than any there is, in place of its first.</summary>
    public bool Endless { get; set; }

    /// <summary>The part of a file that says it, with its two bytes of name.</summary>
    public byte[] Write()
    {
        _bits.Clear();
        Bits(0, 4);
        Bits(LayersSaid ?? Layers.Length, 3);
        Bits(1, 1);
        Bits(0, 96);
        if (Layers.Length > 0)
        {
            foreach (var (profile, level) in Layers) { Flag(profile); Flag(level); }
            Bits(0, 2 * (8 - Layers.Length));
            foreach (var (profile, level) in Layers) Bits(0, (profile ? 88 : 0) + (level ? 8 : 0));
        }
        if (Endless) Bits(0, 40);
        Number(0);
        Number(Chroma);
        if (Chroma == 3) Bits(0, 1);
        Numbers(4096, 3072);
        Flag(Cropped);
        if (Cropped) Numbers(0, 3, 0, 2);
        // The bits of a picture's place in a film, less four, last.
        Numbers(2, 2, 4);
        Flag(EachLayer);
        for (var i = EachLayer ? 0 : Layers.Length; i <= Layers.Length; i++) Numbers(5, 2, 3);
        Numbers(0, 3, 0, 3, 1, 2);
        Flag(OwnScaling is not null);
        if (OwnScaling is { } own)
        {
            Flag(own);
            if (own) Scaling();
        }
        Bits(3, 2);
        Flag(Uncompressed);
        if (Uncompressed)
        {
            Bits(0x77, 8);
            Numbers(1, 2);
            Bits(1, 1);
        }
        Number(FilmsSaid ?? Films.Length);
        for (var i = 0; i < Films.Length; i++) Film(Films[i], first: i == 0);
        Flag(KeptLong is not null);
        if (KeptLong is { } kept)
        {
            Number(kept);
            for (var i = 0; i < kept; i++) Bits(0x1FF, 9);
        }
        Bits(1, 2);
        Flag(Described);
        if (Described) Shown();
        // What follows is never read, but keeps the end away.
        Bits(-1, 32);
        return [33 << 1, 1, .. Guarded()];
    }

    private void Shown()
    {
        Flag(PixelShape is not null);
        if (PixelShape is { } shape)
        {
            Bits(shape, 8);
            if (shape == 255) Bits(0x00010001, 32);
        }
        Flag(Edges);
        if (Edges) Bits(1, 1);
        Flag(Full is not null);
        if (Full is null) return;
        Bits(5, 3);
        Flag(Full.Value);
        Flag(Colours is not null);
        if (Colours is not { } colours) return;
        Bits(colours.Primaries, 8);
        Bits(colours.Transfer, 8);
        Bits(colours.Matrix, 8);
    }

    // Four sizes of six lists, but two of the largest: one the same as another, and the next in numbers of its own.
    private void Scaling()
    {
        for (var size = 0; size < 4; size++)
            for (var list = 0; list < (size == 3 ? 2 : 6); list++)
            {
                Flag(list % 2 == 1);
                if (list % 2 == 0) Number(0);
                else Numbers([.. Enumerable.Repeat(3, (size > 1 ? 1 : 0) + Math.Min(64, 16 << (2 * size)))]);
            }
    }

    private void Film((int Before, int After, bool[]? FromLast) film, bool first)
    {
        if (!first) Flag(film.FromLast is not null);
        if (film.FromLast is not null)
        {
            Bits(1, 1);
            Number(0);
            // Each picture of the set before: used as it is, or kept for later, or let go.
            foreach (var kept in film.FromLast)
            {
                Flag(false);
                Flag(kept);
            }
            return;
        }
        Numbers(film.Before, film.After);
        for (var i = 0; i < film.Before + film.After; i++)
        {
            Number(i);
            Bits(1, 1);
        }
    }

    private void Flag(bool set) => _bits.Add(set);

    private void Bits(int value, int count)
    {
        for (var i = count - 1; i >= 0; i--) _bits.Add(i < 32 && (value >> i & 1) != 0);
    }

    private void Numbers(params int[] values)
    {
        foreach (var value in values) Number(value);
    }

    // As many noughts as the number, one added, has bits after its first, and then that number.
    private void Number(int value)
    {
        var length = 32 - int.LeadingZeroCount(value + 1);
        Bits(0, length - 1);
        Bits(value + 1, length);
    }

    // With a three put after each two noughts that a byte under four would follow, so that no start code appears within.
    private List<byte> Guarded()
    {
        var bytes = new List<byte>();
        var noughts = 0;
        foreach (var eight in _bits.Chunk(8))
        {
            var one = 0;
            for (var i = 0; i < 8; i++) one = one << 1 | (i < eight.Length && eight[i] ? 1 : 0);
            if (noughts >= 2 && one <= 3) { bytes.Add(3); noughts = 0; }
            bytes.Add((byte)one);
            noughts = one == 0 ? noughts + 1 : 0;
        }
        return bytes;
    }
}
