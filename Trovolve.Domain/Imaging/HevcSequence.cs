namespace Trovolve.Domain.Imaging;

/// <summary>
/// What a picture coded in HEVC says of its own colours, in what a decoder is told before it (the sequence parameter set,
/// ITU-T H.265 7.3.2.2): a file with no colour box says them nowhere else. They come near its end, so all before them is
/// passed over, each part by its own rules. It comes from anywhere, so a count beyond what the standard allows, or an end
/// too soon, makes it one that says nothing.
/// </summary>
internal static class HevcSequence
{
    /// <summary>The kind of part it is, of those a decoder is told.</summary>
    public const int Kind = 33;

    // The most the standard allows: layers under the first, sets of pictures a film's depend on, pictures in one, and
    // pictures kept for long.
    private const int MostLayers = 6, MostSets = 64, MostInSet = 16, MostKept = 32;
    // The size of a pixel's shape is given in numbers of its own.
    private const int OwnShape = 255;

    /// <summary>The colours it names. The standard has video's narrower range where it says none.</summary>
    /// <param name="part">The whole part, with the two bytes that say what it is.</param>
    /// <returns>Null when it cannot be read to its end.</returns>
    public static HeifColour? ColoursOf(ReadOnlySpan<byte> part)
    {
        var bits = new Reader(Unguarded(part));
        if (!SkipToDescription(ref bits)) return null;
        var colour = HeifColour.Unnamed with { IsFullRange = false };
        // Whether it says how it is to be shown.
        if (bits.Flag())
        {
            if (bits.Flag() && bits.Next(8) == OwnShape) bits.Skip(32);
            // How much of its edges may be hidden.
            if (bits.Flag()) bits.Skip(1);
            if (bits.Flag())
            {
                bits.Skip(3);
                colour = colour with { IsFullRange = bits.Flag() };
                if (bits.Flag()) colour = colour with { Primaries = bits.Next(8), Transfer = bits.Next(8), Matrix = bits.Next(8) };
            }
        }
        return bits.IsSpent ? null : colour;
    }

    // All before it is said how the picture is to be shown; false when a count is more than there can be.
    private static bool SkipToDescription(ref Reader bits)
    {
        bits.Skip(4);
        var layers = bits.Next(3);
        if (layers > MostLayers) return false;
        bits.Skip(1);
        SkipProfiles(ref bits, layers);
        bits.SkipNumbers(1);
        // A picture of 4:4:4 says whether its three are coded apart.
        if (bits.Number() == 3) bits.Skip(1);
        bits.SkipNumbers(2);
        if (bits.Flag()) bits.SkipNumbers(4);
        bits.SkipNumbers(2);
        var placeBits = (int)Math.Min(bits.Number(), 12) + 4;
        // For each layer, or for the last alone.
        for (var i = bits.Flag() ? 0 : layers; i <= layers; i++) bits.SkipNumbers(3);
        bits.SkipNumbers(6);
        if (bits.Flag() && bits.Flag()) SkipScaling(ref bits);
        bits.Skip(2);
        if (bits.Flag())
        {
            bits.Skip(8);
            bits.SkipNumbers(2);
            bits.Skip(1);
        }
        if (!SkipSets(ref bits)) return false;
        if (bits.Flag())
        {
            var kept = bits.Number();
            if (kept > MostKept) return false;
            for (; kept > 0; kept--) bits.Skip(placeBits + 1);
        }
        bits.Skip(2);
        return true;
    }

    private static void SkipProfiles(ref Reader bits, int layers)
    {
        // The picture's own profile and level.
        bits.Skip(96);
        if (layers == 0) return;
        var size = 0;
        for (var i = 0; i < layers; i++) size += (bits.Flag() ? 88 : 0) + (bits.Flag() ? 8 : 0);
        bits.Skip(2 * (8 - layers) + size);
    }

    // How finely each frequency is kept: six lists of each of four sizes, but two of the largest.
    private static void SkipScaling(ref Reader bits)
    {
        for (var size = 0; size < 4; size++)
            for (var list = 0; list < (size == 3 ? 2 : 6); list++)
                // The same as another, which it names, or its own numbers, the larger sizes with one more before them.
                bits.SkipNumbers(!bits.Flag() ? 1 : Math.Min(64, 16 << (2 * size)) + (size > 1 ? 1 : 0));
    }

    // Which pictures of a film each depends on, a set at a time, some worked out from the set before.
    private static bool SkipSets(ref Reader bits)
    {
        var sets = bits.Number();
        if (sets > MostSets) return false;
        uint last = 0;
        for (var i = 0; i < sets; i++)
        {
            uint count = 0;
            if (i > 0 && bits.Flag())
            {
                bits.Skip(1);
                bits.SkipNumbers(1);
                // One is left out only when it is neither used now nor kept for later.
                for (var j = 0; j <= last; j++) count += bits.Flag() || bits.Flag() ? 1u : 0;
            }
            else
            {
                uint before = bits.Number(), after = bits.Number();
                if (before > MostInSet || after > MostInSet) return false;
                count = before + after;
                for (var j = 0; j < count; j++)
                {
                    bits.SkipNumbers(1);
                    bits.Skip(1);
                }
            }
            last = count;
        }
        return true;
    }

    // Without the three put after each two noughts, which keeps a start code from appearing within a part.
    private static byte[] Unguarded(ReadOnlySpan<byte> part)
    {
        var bytes = new List<byte>(part.Length);
        var noughts = 0;
        foreach (var one in part[Math.Min(2, part.Length)..])
        {
            if (noughts >= 2 && one == 3)
            {
                noughts = 0;
                continue;
            }
            bytes.Add(one);
            noughts = one == 0 ? noughts + 1 : 0;
        }
        return [.. bytes];
    }

    /// <summary>Reads bits one after another; past the end every one is a nought, and it says that it is spent.</summary>
    /// <param name="bytes">What holds them.</param>
    private ref struct Reader(ReadOnlySpan<byte> bytes)
    {
        // Longer than any number the standard has.
        private const int LongestNumber = 31;

        private readonly ReadOnlySpan<byte> _bytes = bytes;
        private int _at;

        /// <summary>Whether more was asked for than there is, or for a number there cannot be.</summary>
        public bool IsSpent { get; private set; }

        /// <summary>One bit.</summary>
        public bool Flag() => Next(1) == 1;

        /// <summary>The next bits as a number.</summary>
        public int Next(int count)
        {
            var value = 0;
            for (; count > 0; count--, _at++)
            {
                var spent = _at >= _bytes.Length * 8;
                IsSpent |= spent;
                value = value << 1 | (spent ? 0 : _bytes[_at / 8] >> (7 - _at % 8) & 1);
            }
            return value;
        }

        /// <summary>Passes over so many bits.</summary>
        public void Skip(int count)
        {
            _at += count;
            IsSpent |= _at > _bytes.Length * 8;
        }

        /// <summary>A number written in as many bits as it needs (Exp-Golomb): how many follow its first, in noughts, and then the number and one.</summary>
        public uint Number()
        {
            var length = 0;
            while (!IsSpent && !Flag())
                if (++length > LongestNumber) IsSpent = true;
            return IsSpent ? 0 : (1u << length) - 1 + (uint)Next(length);
        }

        /// <summary>Passes over so many of those numbers.</summary>
        public void SkipNumbers(int count)
        {
            for (; count > 0; count--) Number();
        }
    }
}
