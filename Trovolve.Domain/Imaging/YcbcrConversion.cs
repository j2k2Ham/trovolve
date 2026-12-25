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
    // What is black, in the numbers' own levels.
    private readonly int _black;

    private YcbcrConversion(double red, double blue, bool isFullRange)
    {
        // Video leaves room at both ends: brightness goes from 16 to 235, and colour 112 either way of its middle.
        double luma = isFullRange ? 1 : 255 / 219.0, colour = isFullRange ? 1 : 255 / 224.0, green = 1 - red - blue;
        _black = isFullRange ? 0 : 16;
        _luma = Whole(luma);
        _crInRed = Whole(colour * 2 * (1 - red));
        _cbInBlue = Whole(colour * 2 * (1 - blue));
        _cbInGreen = Whole(colour * -2 * (1 - blue) * blue / green);
        _crInGreen = Whole(colour * -2 * (1 - red) * red / green);

        static int Whole(double part) => (int)Math.Round(part * (1 << Fraction));
    }

    /// <summary>The conversion a file names.</summary>
    /// <param name="matrix">The standard that says how colours were turned into these numbers, as video numbers them (ISO/IEC 23091-2); 2 when the file names none, which is read as BT.601.</param>
    /// <param name="isFullRange">Whether the numbers use every level from 0 to 255, or video's narrower range.</param>
    /// <returns>Nothing for a standard it does not know.</returns>
    public static YcbcrConversion? For(int matrix, bool isFullRange) => matrix switch
    {
        // BT.709.
        1 => new(0.2126, 0.0722, isFullRange),
        // BT.601, by both its numbers.
        2 or 5 or 6 => new(0.299, 0.114, isFullRange),
        // BT.2020.
        9 => new(0.2627, 0.0593, isFullRange),
        _ => null,
    };

    /// <summary>Converts a row of pixels.</summary>
    /// <param name="luma">The brightness of each pixel.</param>
    /// <param name="cb">How blue each two pixels are.</param>
    /// <param name="cr">How red each two pixels are.</param>
    /// <param name="red">Where the red of each pixel goes.</param>
    /// <param name="green">Where the green goes.</param>
    /// <param name="blue">Where the blue goes.</param>
    public void Convert(ReadOnlySpan<byte> luma, ReadOnlySpan<byte> cb, ReadOnlySpan<byte> cr, Span<byte> red, Span<byte> green, Span<byte> blue)
        => Convert(luma, cb, cr, red, green, blue, Vector128.IsHardwareAccelerated);

    /// <summary>The same, sixteen pixels at a time or one by one. Both give the same bytes.</summary>
    /// <param name="luma">The brightness of each pixel.</param>
    /// <param name="cb">How blue each two pixels are.</param>
    /// <param name="cr">How red each two pixels are.</param>
    /// <param name="red">Where the red of each pixel goes.</param>
    /// <param name="green">Where the green goes.</param>
    /// <param name="blue">Where the blue goes.</param>
    /// <param name="fast">Whether to work on sixteen at a time (SIMD), which is slower than one by one on a processor that cannot.</param>
    public void Convert(ReadOnlySpan<byte> luma, ReadOnlySpan<byte> cb, ReadOnlySpan<byte> cr, Span<byte> red, Span<byte> green, Span<byte> blue, bool fast)
    {
        for (var x = fast ? ConvertFast(luma, cb, cr, red, green, blue) : 0; x < luma.Length; x++)
        {
            int light = (luma[x] - _black) * _luma + Half, b = cb[x / 2] - 128, r = cr[x / 2] - 128;
            red[x] = Level(light + r * _crInRed);
            green[x] = Level(light + b * _cbInGreen + r * _crInGreen);
            blue[x] = Level(light + b * _cbInBlue);
        }
    }

    private static byte Level(int sum) => (byte)Math.Clamp(sum >> Fraction, 0, 255);

    // As many whole sixteens as there are; it returns how many pixels that was.
    private int ConvertFast(ReadOnlySpan<byte> luma, ReadOnlySpan<byte> cb, ReadOnlySpan<byte> cr, Span<byte> red, Span<byte> green, Span<byte> blue)
    {
        var whole = luma.Length & ~15;
        // The lengths are checked here, once, as a check at every number would take longer than the sums.
        ref var lights = ref MemoryMarshal.GetReference(luma);
        ref var blues = ref MemoryMarshal.GetReference(cb[..(whole / 2)]);
        ref var reds = ref MemoryMarshal.GetReference(cr[..(whole / 2)]);
        ref var toRed = ref MemoryMarshal.GetReference(red[..whole]);
        ref var toGreen = ref MemoryMarshal.GetReference(green[..whole]);
        ref var toBlue = ref MemoryMarshal.GetReference(blue[..whole]);
        Vector128<int> black = Vector128.Create(_black), half = Vector128.Create(Half), middle = Vector128.Create(128);
        for (var x = 0; x < whole; x += 16)
        {
            var (low, high) = Vector128.Widen(Vector128.LoadUnsafe(ref lights, (nuint)x));
            var (a, b) = Vector128.Widen(low);
            var (c, d) = Vector128.Widen(high);
            Vector128<int> l0 = Light(a), l1 = Light(b), l2 = Light(c), l3 = Light(d);
            var (b0, b1) = Vector128.Widen(Eight(ref blues, x / 2));
            var (r0, r1) = Vector128.Widen(Eight(ref reds, x / 2));
            Vector128<int> cb0 = b0.AsInt32() - middle, cb1 = b1.AsInt32() - middle, cr0 = r0.AsInt32() - middle, cr1 = r1.AsInt32() - middle;
            Sixteen(cr0 * _crInRed, cr1 * _crInRed).StoreUnsafe(ref toRed, (nuint)x);
            Sixteen(cb0 * _cbInGreen + cr0 * _crInGreen, cb1 * _cbInGreen + cr1 * _crInGreen).StoreUnsafe(ref toGreen, (nuint)x);
            Sixteen(cb0 * _cbInBlue, cb1 * _cbInBlue).StoreUnsafe(ref toBlue, (nuint)x);

            // Sixteen pixels of one colour: what the eight shared numbers add to it, each to two pixels side by side.
            Vector128<byte> Sixteen(Vector128<int> first, Vector128<int> second)
                => Vector128.Narrow(
                    Vector128.Narrow(Levels(l0 + Vector128.Shuffle(first, Vector128.Create(0, 0, 1, 1))), Levels(l1 + Vector128.Shuffle(first, Vector128.Create(2, 2, 3, 3)))),
                    Vector128.Narrow(Levels(l2 + Vector128.Shuffle(second, Vector128.Create(0, 0, 1, 1))), Levels(l3 + Vector128.Shuffle(second, Vector128.Create(2, 2, 3, 3)))));
        }
        return whole;

        Vector128<int> Light(Vector128<uint> levels) => (levels.AsInt32() - black) * _luma + half;

        static Vector128<ushort> Eight(ref byte from, int at)
            => Vector128.WidenLower(Vector128.CreateScalarUnsafe(Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref from, at))).AsByte());

        static Vector128<uint> Levels(Vector128<int> sums)
            => Vector128.Min(Vector128.Max(Vector128.ShiftRightArithmetic(sums, Fraction), Vector128<int>.Zero), Vector128.Create(255)).AsUInt32();
    }
}
