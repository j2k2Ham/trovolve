using System.Runtime.Intrinsics;

namespace Trovolve.Domain.Imaging;

/// <summary>
/// Turns a picture's colours from the profile (ICC) it carries to standard ones (sRGB), where the system would do it
/// unlike every other decoder, as Windows does (docs/adr/0003).
/// </summary>
public sealed class ColourConversion
{
    // The standard red, green and blue in each of the three parts of light (XYZ, as profiles tell it, under D50).
    private static readonly Vector128<float> FromX = Vector128.Create(3.1338561f, -0.9787684f, 0.0719453f, 0);
    private static readonly Vector128<float> FromY = Vector128.Create(-1.6168667f, 1.9161415f, -0.2289914f, 0);
    private static readonly Vector128<float> FromZ = Vector128.Create(-0.4906146f, 0.0334540f, 1.4052427f, 0);

    // The byte each amount of light is written as.
    private static readonly byte[] Written = [.. Enumerable.Range(0, ToneCurve.Steps).Select(i => (byte)Math.Round(255 * StandardCurve(i / (ToneCurve.Steps - 1.0))))];

    // How many levels apart white and black are at least, in a profile that is not damaged: a faded print's are further.
    private const int LeastRange = 64;

    /// <summary>Whether the profile is of a grey picture, and so says nothing of colours.</summary>
    public bool IsGrey { get; }
    private readonly ToneCurve[] _curves = [];
    private readonly Vector128<float>[] _primaries = [];
    private readonly ColourTable? _table;

    /// <summary>
    /// The conversion from Display P3, an iPhone's colours, for a picture that names them without carrying their profile.
    /// Its numbers are those of the profile Apple writes, so that both kinds of picture come out alike.
    /// </summary>
    public static ColourConversion DisplayP3 { get; } = new(
        ToneCurve.Formula(3, [2.4, 1 / 1.055, 0.055 / 1.055, 1 / 12.92, 0.04045]),
        [Vector128.Create(0.515121f, 0.241196f, -0.001053f, 0), Vector128.Create(0.291977f, 0.692245f, 0.041885f, 0), Vector128.Create(0.157104f, 0.066574f, 0.784073f, 0)]);

    private ColourConversion(ToneCurve curve, Vector128<float>[] primaries)
    {
        _curves = [curve, curve, curve];
        _primaries = [.. primaries.Select(Standard)];
    }

    private ColourConversion(ColourProfile profile)
    {
        IsGrey = profile.IsGrey;
        // A profile may have both; its tables say more, and every other reader takes them first.
        if (profile.Has("A2B0"))
        {
            _table = new ColourTable(profile);
        }
        else if (IsGrey)
        {
            var curve = profile.Curve(profile.Find("kTRC"), out _);
            _curves = [profile.IsLab ? ToneCurve.Lightness(curve) : curve];
            _primaries = [Vector128.Create(1f, 1, 1, 0)];
        }
        else
        {
            string[] colours = ["r", "g", "b"];
            _curves = [.. colours.Select(c => profile.Curve(profile.Find(c + "TRC"), out _))];
            _primaries = [.. colours.Select(c => Primary(profile, profile.Find(c + "XYZ")))];
        }
        // A damaged profile can still read as one that makes every colour black, and then every picture carrying it
        // would look like the others.
        Span<byte> ends = stackalloc byte[6];
        Convert([0, 0, 0, 255, 255, 255], ends);
        if (Math.Min(ends[3], Math.Min(ends[4], ends[5])) - Math.Max(ends[0], Math.Max(ends[1], ends[2])) < LeastRange)
            throw new InvalidDataException("The profile's white is hardly brighter than its black.");
    }

    /// <summary>The conversion from a profile's colours.</summary>
    /// <param name="profile">The profile, as the picture carries it.</param>
    /// <returns>
    /// Nothing for a profile it cannot use: one that is damaged, or that is not of red, green and blue or of grey (CMYK,
    /// a link between two devices, a list of named colours).
    /// </returns>
    public static ColourConversion? From(byte[] profile)
    {
        try
        {
            return new ColourConversion(new ColourProfile(profile));
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>
    /// What is left to convert of a HEIC the system decoded, as Android does, without reading the box that names its colours:
    /// it takes the numbers for standard ones, and they are Display P3's.
    /// </summary>
    /// <param name="heic">The whole file.</param>
    /// <param name="takenForStandard">Whether the system took the file's colours for standard ones. Where it did not, they are converted from what it says they are.</param>
    /// <returns>Nothing when there is nothing left to do, or the file says too little here to know.</returns>
    public static ColourConversion? LeftBySystem(byte[] heic, bool takenForStandard)
    {
        if (!takenForStandard) return null;
        try { return HeifFile.Read(heic).Colour is { Profile: null, Primaries: HeifColour.DisplayP3 } ? DisplayP3 : null; }
        catch (Exception ex) when (ex is InvalidDataException or NotSupportedException) { return null; }
    }

    /// <summary>
    /// Converts a picture's pixels, as the numbers the profile gives them and no more: relative to its own white, and
    /// whatever standard colours cannot show clipped, whichever way the profile asks for.
    /// </summary>
    /// <param name="from">Its own numbers: red, green and blue, a byte each.</param>
    /// <param name="to">The standard ones, as many; it may be the same memory.</param>
    /// <returns>False, with nothing written, when the profile is of a grey picture and this one has colours.</returns>
    public bool TryConvert(ReadOnlySpan<byte> from, Span<byte> to)
    {
        if (!Suits(from)) return false;
        Convert(from, to);
        return true;
    }

    /// <summary>Converts a whole picture's pixels where they are, shared out over the processor's cores: the same bytes, sooner.</summary>
    /// <param name="rgb">Its own numbers, which become the standard ones: red, green and blue, a byte each.</param>
    /// <param name="ct">Stops it part way, the picture then being of no use.</param>
    /// <returns>False, with nothing changed, when the profile is of a grey picture and this one has colours.</returns>
    public bool TryConvert(byte[] rgb, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!Suits(rgb)) return false;
        var convert = Prepared();
        Parallel.For(0, (rgb.Length + Share - 1) / Share, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount, CancellationToken = ct }, share =>
        {
            var pixels = rgb.AsSpan(share * Share, Math.Min(Share, rgb.Length - share * Share));
            convert(pixels, pixels);
        });
        return true;
    }

    // How much of a picture a core converts at a time, in bytes: whole pixels, and enough that handing it out costs nothing.
    private const int Share = 3 << 17;

    private bool Suits(ReadOnlySpan<byte> rgb)
    {
        if (IsGrey)
            for (var i = 0; i < rgb.Length; i += 3)
                if (rgb[i] != rgb[i + 1] || rgb[i] != rgb[i + 2]) return false;
        return true;
    }

    private delegate void Conversion(ReadOnlySpan<byte> from, Span<byte> to);

    private void Convert(ReadOnlySpan<byte> from, Span<byte> to) => Prepared()(from, to);

    // The conversion with what each level gives already looked up, for as many parts of a picture as there are.
    private Conversion Prepared()
    {
        if (_table is not null)
        {
            // Of a grey picture the table takes the first number alone.
            ColourTable.Place[] reds = _table.Places(0), greens = _table.Places(1), blues = _table.Places(2);
            return (from, to) =>
            {
                for (var i = 0; i < from.Length; i += 3)
                    Write(Standard(_table.At(reds[from[i]], greens[from[i + 1]], blues[from[i + 2]])), to.Slice(i, 3));
            };
        }
        if (IsGrey)
        {
            var grey = Light(0);
            return (from, to) =>
            {
                for (var i = 0; i < from.Length; i += 3) Write(grey[from[i]], to.Slice(i, 3));
            };
        }
        // The light each level of each primary gives, so that a pixel is three look-ups and two sums.
        Vector128<float>[] red = Light(0), green = Light(1), blue = Light(2);
        return (from, to) =>
        {
            for (var i = 0; i < from.Length; i += 3) Write(red[from[i]] + green[from[i + 1]] + blue[from[i + 2]], to.Slice(i, 3));
        };
    }

    private Vector128<float>[] Light(int channel)
        => [.. Enumerable.Range(0, 256).Select(level => _primaries[channel] * (float)_curves[channel].At(level / 255.0))];

    /// <summary>Writes a standard colour's light as its three bytes, clipped: one that cannot be shown becomes the nearest edge of each of the three.</summary>
    internal static void Write(Vector128<float> light, Span<byte> to)
    {
        var step = ToneCurve.Step(light);
        to[2] = Written[step.GetElement(2)];
        to[1] = Written[step.GetElement(1)];
        to[0] = Written[step.GetElement(0)];
    }

    private static Vector128<float> Primary(ColourProfile profile, long at)
        => profile.Text(at) == "XYZ "
            ? Standard(Vector128.Create((float)profile.Fraction(at + 8), (float)profile.Fraction(at + 12), (float)profile.Fraction(at + 16), 0))
            : throw new InvalidDataException("The profile has no colour where it says one is.");

    private static Vector128<float> Standard(Vector128<float> light)
        => FromX * light.GetElement(0) + FromY * light.GetElement(1) + FromZ * light.GetElement(2);

    private static double StandardCurve(double light) => light <= 0.0031308 ? 12.92 * light : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055;
}
