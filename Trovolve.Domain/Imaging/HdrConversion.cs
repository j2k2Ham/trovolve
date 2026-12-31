using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Trovolve.Domain.Imaging;

/// <summary>
/// Brings an HDR photo's light (PQ or HLG) down to what an ordinary screen shows, in standard colours, by BT.2446-1's
/// Method A: of all the ways tried it is nearest Apple's own, and keeps such a photo beside its ordinary copies
/// (docs/adr/0003). Each system does it its own way, so Windows and Android are not asked to.
/// </summary>
public sealed class HdrConversion
{
    // The brightest light it tells apart, in nits; and the standard white it is brought to, by the method's own numbers.
    private const double Brightest = 1000, StandardWhite = 100;
    // The curve the method works on light in, and how finely what each colour comes to on it is kept: a sixteenth of a byte's level.
    private const double Gamma = 2.4;
    private const int ColourSteps = 4096;
    // How finely the method's own curve is kept, for each brightness.
    private const int LightSteps = 16384;

    // The faintest light told from black, and how light finds its place in the two tables below: by its own bits as a number,
    // which are as fine for faint light as for bright, 2,048 steps for each doubling.
    private const float Faintest = 1f / (1 << 24);
    private const int Finer = 12;
    private static readonly int First = BitConverter.SingleToInt32Bits(Faintest);
    // Light on the curve the method works in; and how much brighter HLG's is made by how bright the whole pixel is (BT.2100's OOTF, for a display of a thousand nits).
    private static readonly float[] Roots = ByLight(1 / Gamma), Lifts = ByLight(0.2);

    // How much each of BT.2020's colours counts for in brightness.
    private static readonly double[] Brightness = [0.2627, 0.6780, 0.0593];
    private static readonly Vector128<float> Weights = Vector128.Create(0.2627f, 0.6780f, 0.0593f, 0);

    // Each red, green and blue in BT.2020's.
    private static readonly double[][] FromBt2020 = [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
    private static readonly double[][] FromStandard = [[0.627404, 0.069097, 0.016391], [0.329283, 0.919540, 0.088013], [0.043313, 0.011362, 0.895595]];
    private static readonly double[][] FromDisplayP3 = [[0.753833, 0.045744, -0.001210], [0.198597, 0.941777, 0.017602], [0.047570, 0.012479, 0.983609]];

    // BT.2020's red, green and blue in standard ones; and the light at every step of the method's curve.
    private static readonly Vector128<float> Red = Vector128.Create(1.6604910f, -0.1245505f, -0.0181508f, 0), Green = Vector128.Create(-0.5876411f, 1.1328999f, -0.1005789f, 0), Blue = Vector128.Create(-0.0728499f, -0.0083494f, 1.1187297f, 0);
    private static readonly float[] Lights = [.. Enumerable.Range(0, ColourSteps).Select(i => (float)Math.Pow(i / (ColourSteps - 1.0), Gamma))];

    // What each brightness comes to, and how much of the colour is kept with it.
    private static readonly (float Light, float Colour)[] Mapped = [.. Enumerable.Range(0, LightSteps).Select(i => Map(Math.Max(i, 0.5) / (LightSteps - 1)))];

    private readonly bool _isHlg;
    // The light each level of each colour gives, as parts of the brightest, and last how bright it is.
    private readonly Vector128<float>[] _red, _green, _blue;

    private HdrConversion(bool isHlg, double[][] primaries)
    {
        _isHlg = isHlg;
        _red = Levels(primaries[0]);
        _green = Levels(primaries[1]);
        _blue = Levels(primaries[2]);

        Vector128<float>[] Levels(double[] primary) => [.. Enumerable.Range(0, 256).Select(level =>
        {
            var light = isHlg ? HlgLight(level / 255.0) : PqLight(level / 255.0);
            return Vector128.Create((float)(primary[0] * light), (float)(primary[1] * light), (float)(primary[2] * light), (float)(primary.Zip(Brightness, (p, b) => p * b).Sum() * light));
        })];
    }

    /// <summary>The conversion for a photo's colours.</summary>
    /// <param name="colour">What its file says of them. A profile beside them says nothing of HDR light, and is not asked.</param>
    /// <returns>Nothing for a photo that is not HDR, or is of a red, green and blue not known here.</returns>
    public static HdrConversion? For(HeifColour colour)
    {
        double[][]? primaries = colour.Primaries switch
        {
            // HDR is defined in BT.2020's colours, so those are meant when none are named.
            9 or HeifColour.Unsaid => FromBt2020,
            1 => FromStandard,
            HeifColour.DisplayP3 => FromDisplayP3,
            _ => null,
        };
        return colour.IsHdr && primaries is not null ? new(colour.Transfer == HeifColour.Hlg, primaries) : null;
    }

    /// <summary>Converts a whole picture's pixels where they are, shared out over the processor's cores: the same bytes, sooner.</summary>
    /// <param name="rgb">The photo's own numbers, red, green and blue, a byte each; then the standard ones.</param>
    /// <param name="ct">Stops it part way, the picture then being of no use.</param>
    public void Convert(byte[] rgb, CancellationToken ct) => PixelShares.Each(rgb, Convert, ct);

    /// <summary>Converts a picture's pixels where they are.</summary>
    /// <param name="rgb">The photo's own numbers, red, green and blue, a byte each; then the standard ones.</param>
    public void Convert(Span<byte> rgb)
    {
        // Each pixel's three numbers are looked up in tables of 256, which a byte never passes.
        ref var reds = ref MemoryMarshal.GetArrayDataReference(_red);
        ref var greens = ref MemoryMarshal.GetArrayDataReference(_green);
        ref var blues = ref MemoryMarshal.GetArrayDataReference(_blue);
        for (var i = 0; i + 2 < rgb.Length; i += 3)
        {
            var to = rgb.Slice(i, 3);
            var light = Unsafe.Add(ref reds, to[0]) + Unsafe.Add(ref greens, to[1]) + Unsafe.Add(ref blues, to[2]);
            if (_isHlg) light *= Lifts[Place(light).GetElement(3)];
            var place = Place(light);
            var colour = Vector128.Create(Roots[place.GetElement(0)], Roots[place.GetElement(1)], Roots[place.GetElement(2)], 0);
            var bright = Vector128.Dot(colour, Weights);
            var (mapped, kept) = Mapped[float.ConvertToIntegerNative<int>(float.MinNative(bright, 1) * (LightSteps - 1) + 0.5f)];
            var moved = (colour - Vector128.Create(bright)) * kept;
            // The method darkens reds a little, which would otherwise look too bright.
            moved += Vector128.Create(mapped - float.MaxNative(0.1f / 1.4746f * moved.GetElement(0), 0));
            var step = Vector128.ConvertToInt32Native(Vector128.MinNative(Vector128.MaxNative(moved, Vector128<float>.Zero), Vector128<float>.One) * (ColourSteps - 1) + Vector128.Create(0.5f));
            ColourConversion.Write(Red * Lights[step.GetElement(0)] + Green * Lights[step.GetElement(1)] + Blue * Lights[step.GetElement(2)], to);
        }
    }

    // Where each light is in the tables, none past their ends. The processor's own ways ("Native") are asked for here and above,
    // as they are quicker and differ only for what is no number, which no light from the tables is.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<int> Place(Vector128<float> light)
        => Vector128.ShiftRightLogical(Vector128.MinNative(Vector128.MaxNative(light, Vector128.Create(Faintest)), Vector128<float>.One).AsInt32() - Vector128.Create(First), Finer);

    // A power of every light told apart, each at the middle of its step, up to the brightest.
    private static float[] ByLight(double power)
        => [.. Enumerable.Range(0, (BitConverter.SingleToInt32Bits(1) - First >> Finer) + 1).Select(i => (float)Math.Pow(Math.Min(BitConverter.Int32BitsToSingle(First + (i << Finer) + (1 << Finer - 1)), 1), power))];

    // BT.2446-1's Method A for one brightness: made even to the eye, brought down, and made light again.
    private static (float Light, float Colour) Map(double bright)
    {
        double hdr = Range(Brightest), standard = Range(StandardWhite);
        var even = Math.Log(1 + (hdr - 1) * bright) / Math.Log(hdr);
        var lower = even switch
        {
            <= 0.7399 => 1.0770 * even,
            < 0.9909 => -1.1510 * even * even + 2.7811 * even - 0.6302,
            _ => 0.5 * even + 0.5,
        };
        var light = (Math.Pow(standard, lower) - 1) / (standard - 1);
        return ((float)light, (float)(light / (1.1 * bright)));

        static double Range(double nits) => 1 + 32 * Math.Pow(nits / 10_000, 1 / Gamma);
    }

    // PQ's own curve (SMPTE ST 2084's EOTF), as parts of the brightest light told apart.
    private static double PqLight(double number)
    {
        var power = Math.Pow(number, 1 / 78.84375);
        return 10_000 / Brightest * Math.Pow(Math.Max(power - 0.8359375, 0) / (18.8515625 - 18.6875 * power), 1 / 0.1593017578125);
    }

    // The light HLG was filmed in (BT.2100's inverse OETF).
    private static double HlgLight(double number)
        => number <= 0.5 ? number * number / 3 : (Math.Exp((number - 0.55991073) / 0.17883277) + 0.28466892) / 12;
}
