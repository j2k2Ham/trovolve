using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Trovolve.Domain.Imaging;

/// <summary>
/// Makes red, green and blue of a brightness and two numbers of colour (YCbCr), as a video decoder hands a picture back.
/// Each result goes to the nearest level, and each two pixels side by side take the one colour they share as it is, as
/// libheif does: Windows' own way rounds down and blends the colours, which set a HEIC apart from its JPEG (docs/adr/0003).
/// </summary>
public sealed class YcbcrConversion
{
    // The sums are of whole numbers, this many bits of them the fraction, so that every processor gives the same bytes.
    private const int Fraction = 16;
    private const int Half = 1 << (Fraction - 1);

    // How much each number counts for: the brightness in every colour, and the two of colour in red, green and blue.
    private readonly int _luma, _crInRed, _cbInGreen, _crInGreen, _cbInBlue;
    // What is black, and what is no colour at all, in the numbers' own levels.
    private readonly int _black, _middle;

    private YcbcrConversion(double red, double blue, bool isFullRange, int bits)
    {
        // Video leaves room at both ends: in eight bits brightness goes from 16 to 235, and colour 112 either way of its
        // middle; in ten, from four times to four times that.
        double most = (1 << bits) - 1, step = 1 << (bits - 8), green = 1 - red - blue;
        double luma = isFullRange ? 255 / most : 255 / (219 * step), colour = isFullRange ? 255 / most : 255 / (224 * step);
        _black = isFullRange ? 0 : 16 << (bits - 8);
        _middle = 128 << (bits - 8);
        _luma = Whole(luma);
        _crInRed = Whole(colour * 2 * (1 - red));
        _cbInBlue = Whole(colour * 2 * (1 - blue));
        _cbInGreen = Whole(colour * -2 * (1 - blue) * blue / green);
        _crInGreen = Whole(colour * -2 * (1 - red) * red / green);

        static int Whole(double part) => (int)Math.Round(part * (1 << Fraction));
    }

    /// <summary>The conversion a file names.</summary>
    /// <param name="matrix">The standard that says how colours were turned into these numbers, as video numbers them (ISO/IEC 23091-2); 2 when the file names none, which is read as BT.601.</param>
    /// <param name="isFullRange">Whether the numbers use every level there is, or video's narrower range.</param>
    /// <param name="bits">How many bits each number has: 8, or 10.</param>
    /// <returns>Nothing for a standard it does not know.</returns>
    public static YcbcrConversion? For(int matrix, bool isFullRange, int bits = 8) => matrix switch
    {
        // BT.709.
        1 => new(0.2126, 0.0722, isFullRange, bits),
        // BT.601, by both its numbers.
        2 or 5 or 6 => new(0.299, 0.114, isFullRange, bits),
        // BT.2020.
        9 => new(0.2627, 0.0593, isFullRange, bits),
        _ => null,
    };

    /// <summary>Converts a row of pixels.</summary>
    /// <typeparam name="T">What each number is kept in: a byte for eight bits, two for ten.</typeparam>
    /// <param name="luma">The brightness of each pixel.</param>
    /// <param name="cb">How blue each two pixels are, or each one.</param>
    /// <param name="cr">How red each two pixels are, or each one.</param>
    /// <param name="red">Where the red of each pixel goes.</param>
    /// <param name="green">Where the green goes.</param>
    /// <param name="blue">Where the blue goes.</param>
    /// <param name="paired">Whether each two pixels side by side share a colour, or each has its own.</param>
    public void Convert<T>(ReadOnlySpan<T> luma, ReadOnlySpan<T> cb, ReadOnlySpan<T> cr, Span<byte> red, Span<byte> green, Span<byte> blue, bool paired = true)
        where T : unmanaged, IBinaryInteger<T> => Convert(luma, cb, cr, red, green, blue, paired, Vector128.IsHardwareAccelerated);

    /// <summary>The same, sixteen pixels at a time or one by one. Both give the same bytes.</summary>
    /// <typeparam name="T">What each number is kept in: a byte for eight bits, two for ten.</typeparam>
    /// <param name="luma">The brightness of each pixel.</param>
    /// <param name="cb">How blue each two pixels are, or each one.</param>
    /// <param name="cr">How red each two pixels are, or each one.</param>
    /// <param name="red">Where the red of each pixel goes.</param>
    /// <param name="green">Where the green goes.</param>
    /// <param name="blue">Where the blue goes.</param>
    /// <param name="paired">Whether each two pixels side by side share a colour, or each has its own.</param>
    /// <param name="fast">Whether to work on sixteen at a time (SIMD), which is slower than one by one on a processor that cannot.</param>
    public void Convert<T>(ReadOnlySpan<T> luma, ReadOnlySpan<T> cb, ReadOnlySpan<T> cr, Span<byte> red, Span<byte> green, Span<byte> blue, bool paired, bool fast)
        where T : unmanaged, IBinaryInteger<T>
    {
        var halved = paired ? 1 : 0;
        for (var x = fast ? ConvertFast(luma, cb, cr, red, green, blue, paired) : 0; x < luma.Length; x++)
        {
            int light = (int.CreateTruncating(luma[x]) - _black) * _luma + Half, b = int.CreateTruncating(cb[x >> halved]) - _middle, r = int.CreateTruncating(cr[x >> halved]) - _middle;
            red[x] = Level(light + r * _crInRed);
            green[x] = Level(light + b * _cbInGreen + r * _crInGreen);
            blue[x] = Level(light + b * _cbInBlue);
        }
    }

    private static byte Level(int sum) => (byte)Math.Clamp(sum >> Fraction, 0, 255);

    // As many whole sixteens as there are; it returns how many pixels that was.
    private int ConvertFast<T>(ReadOnlySpan<T> luma, ReadOnlySpan<T> cb, ReadOnlySpan<T> cr, Span<byte> red, Span<byte> green, Span<byte> blue, bool paired)
        where T : unmanaged
    {
        int whole = luma.Length & ~15, colours = paired ? whole / 2 : whole;
        // The lengths are checked here, once, as a check at every number would take longer than the sums.
        ref var lights = ref MemoryMarshal.GetReference(luma);
        ref var blues = ref MemoryMarshal.GetReference(cb[..colours]);
        ref var reds = ref MemoryMarshal.GetReference(cr[..colours]);
        ref var toRed = ref MemoryMarshal.GetReference(red[..whole]);
        ref var toGreen = ref MemoryMarshal.GetReference(green[..whole]);
        ref var toBlue = ref MemoryMarshal.GetReference(blue[..whole]);
        Vector128<int> black = Vector128.Create(_black), half = Vector128.Create(Half), middle = Vector128.Create(_middle);
        for (var x = 0; x < whole; x += 16)
        {
            Vector128<ushort> first = Eight(ref lights, x), second = Eight(ref lights, x + 8);
            Vector128<int> l0 = Light(Vector128.WidenLower(first)), l1 = Light(Vector128.WidenUpper(first)), l2 = Light(Vector128.WidenLower(second)), l3 = Light(Vector128.WidenUpper(second));
            Vector128<ushort> eightBlues = Eight(ref blues, paired ? x / 2 : x), eightReds = Eight(ref reds, paired ? x / 2 : x);
            Vector128<int> b0 = Colour(Vector128.WidenLower(eightBlues)), b1 = Colour(Vector128.WidenUpper(eightBlues)), r0 = Colour(Vector128.WidenLower(eightReds)), r1 = Colour(Vector128.WidenUpper(eightReds));
            if (paired)
            {
                // The eight numbers are each two pixels' side by side.
                Shared(l0, l1, l2, l3, r0 * _crInRed, r1 * _crInRed).StoreUnsafe(ref toRed, (nuint)x);
                Shared(l0, l1, l2, l3, b0 * _cbInGreen + r0 * _crInGreen, b1 * _cbInGreen + r1 * _crInGreen).StoreUnsafe(ref toGreen, (nuint)x);
                Shared(l0, l1, l2, l3, b0 * _cbInBlue, b1 * _cbInBlue).StoreUnsafe(ref toBlue, (nuint)x);
                continue;
            }
            (eightBlues, eightReds) = (Eight(ref blues, x + 8), Eight(ref reds, x + 8));
            Vector128<int> b2 = Colour(Vector128.WidenLower(eightBlues)), b3 = Colour(Vector128.WidenUpper(eightBlues)), r2 = Colour(Vector128.WidenLower(eightReds)), r3 = Colour(Vector128.WidenUpper(eightReds));
            Sixteen(l0 + r0 * _crInRed, l1 + r1 * _crInRed, l2 + r2 * _crInRed, l3 + r3 * _crInRed).StoreUnsafe(ref toRed, (nuint)x);
            Sixteen(l0 + b0 * _cbInGreen + r0 * _crInGreen, l1 + b1 * _cbInGreen + r1 * _crInGreen, l2 + b2 * _cbInGreen + r2 * _crInGreen, l3 + b3 * _cbInGreen + r3 * _crInGreen).StoreUnsafe(ref toGreen, (nuint)x);
            Sixteen(l0 + b0 * _cbInBlue, l1 + b1 * _cbInBlue, l2 + b2 * _cbInBlue, l3 + b3 * _cbInBlue).StoreUnsafe(ref toBlue, (nuint)x);
        }
        return whole;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        Vector128<int> Light(Vector128<uint> levels) => (levels.AsInt32() - black) * _luma + half;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        Vector128<int> Colour(Vector128<uint> levels) => levels.AsInt32() - middle;

        // Eight numbers, of a byte or of two.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static Vector128<ushort> Eight(ref T from, int at)
        {
            ref var first = ref Unsafe.As<T, byte>(ref Unsafe.Add(ref from, at));
            return Unsafe.SizeOf<T>() == 1 ? Vector128.WidenLower(Vector128.CreateScalarUnsafe(Unsafe.ReadUnaligned<ulong>(ref first)).AsByte()) : Vector128.LoadUnsafe(ref first).AsUInt16();
        }
    }

    // Sixteen pixels of one colour from their brightness and what eight numbers, each two pixels' side by side, add to it.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> Shared(Vector128<int> l0, Vector128<int> l1, Vector128<int> l2, Vector128<int> l3, Vector128<int> first, Vector128<int> second)
        => Sixteen(l0 + Vector128.Shuffle(first, Vector128.Create(0, 0, 1, 1)), l1 + Vector128.Shuffle(first, Vector128.Create(2, 2, 3, 3)),
            l2 + Vector128.Shuffle(second, Vector128.Create(0, 0, 1, 1)), l3 + Vector128.Shuffle(second, Vector128.Create(2, 2, 3, 3)));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> Sixteen(Vector128<int> s0, Vector128<int> s1, Vector128<int> s2, Vector128<int> s3)
        => Vector128.Narrow(Vector128.Narrow(Levels(s0), Levels(s1)), Vector128.Narrow(Levels(s2), Levels(s3)));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<uint> Levels(Vector128<int> sums)
        => Vector128.Min(Vector128.Max(Vector128.ShiftRightArithmetic(sums, Fraction), Vector128<int>.Zero), Vector128.Create(255)).AsUInt32();
}
