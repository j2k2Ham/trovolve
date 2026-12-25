using System.Buffers.Binary;
using System.Runtime.Intrinsics;
using System.Text;

namespace Trovolve.Domain.Imaging;

/// <summary>
/// The parts of a colour profile (ICC) a conversion is made from. A picture brings its profile from anywhere, so every
/// place and length it gives is checked: one that points outside the profile, or holds what is not read here, is an
/// <see cref="InvalidDataException"/>, which <see cref="ColourConversion.From"/> takes for a profile it cannot use.
/// </summary>
internal sealed class ColourProfile
{
    // More than a JPEG can carry, and hundreds of times a real profile: a larger one is not worth the memory.
    private const int Largest = 16 * 1024 * 1024;

    private const int HeaderLength = 128;
    private const int TagLength = 12;

    private readonly byte[] _bytes;
    private readonly Dictionary<string, long> _tags = [];

    /// <summary>Reads the profile's header, and where each of its parts is.</summary>
    /// <param name="bytes">The whole profile, as a picture carries it.</param>
    /// <exception cref="InvalidDataException">It is no profile of a picture's or a screen's colours, or it is damaged.</exception>
    public ColourProfile(byte[] bytes)
    {
        if (bytes.Length > Largest) throw new InvalidDataException("The colour profile is larger than any real one.");
        _bytes = bytes;
        if (Text(36) != "acsp") throw new InvalidDataException("It is not a colour profile.");
        // The others (a link between two devices, a list of named colours, an effect) say nothing of what a picture's numbers mean.
        if (Text(12) is not ("scnr" or "mntr" or "prtr" or "spac")) throw new InvalidDataException("The profile is not one of a picture's colours.");
        IsGrey = Text(16) switch
        {
            "RGB " => false,
            "GRAY" => true,
            var space => throw new InvalidDataException($"The profile is of {space.Trim()} colours."),
        };
        IsLab = Text(20) switch
        {
            "XYZ " => false,
            "Lab " => true,
            _ => throw new InvalidDataException("The profile leads to colours no conversion starts from."),
        };
        var count = Number(HeaderLength);
        for (var i = 0; i < count; i++)
        {
            var at = HeaderLength + 4 + (long)i * TagLength;
            _tags.TryAdd(Text(at), Number(at + 4));
        }
    }

    /// <summary>Whether it is of a grey picture's one number, not of red, green and blue.</summary>
    public bool IsGrey { get; }

    /// <summary>Whether its colours are told as lightness and two hues (Lab), not as light (XYZ).</summary>
    public bool IsLab { get; }

    /// <summary>Whether it has a part of this name.</summary>
    public bool Has(string tag) => _tags.ContainsKey(tag);

    /// <summary>Where a part of it is.</summary>
    public long Find(string tag) => _tags.TryGetValue(tag, out var at) ? at : throw new InvalidDataException($"The profile has no {tag}.");

    /// <summary>The four letters at a place.</summary>
    public string Text(long at) => Encoding.ASCII.GetString(Part(at, 4));

    /// <summary>The byte at a place.</summary>
    public int Byte(long at) => Part(at, 1)[0];

    /// <summary>The two-byte number at a place.</summary>
    public int Short(long at) => BinaryPrimitives.ReadUInt16BigEndian(Part(at, 2));

    /// <summary>The four-byte number at a place: a length or another place.</summary>
    public long Number(long at) => BinaryPrimitives.ReadUInt32BigEndian(Part(at, 4));

    /// <summary>The fraction at a place, kept in four bytes with a sign.</summary>
    public double Fraction(long at) => BinaryPrimitives.ReadInt32BigEndian(Part(at, 4)) / 65536.0;

    /// <summary>The bytes at a place.</summary>
    /// <exception cref="InvalidDataException">They are not all within the profile.</exception>
    public ReadOnlySpan<byte> Part(long at, long length)
        => at + length <= _bytes.Length ? _bytes.AsSpan((int)at, (int)length) : throw new InvalidDataException("The colour profile is cut short.");

    /// <summary>
    /// Evenly spaced values, as fractions of the largest a byte or two bytes hold.
    /// </summary>
    /// <param name="at">Where the first is.</param>
    /// <param name="count">How many.</param>
    /// <param name="wide">Whether each takes two bytes.</param>
    public float[] Values(long at, long count, bool wide)
    {
        var bytes = Part(at, wide ? count * 2 : count);
        var values = new float[count];
        for (var i = 0; i < values.Length; i++)
            values[i] = wide ? BinaryPrimitives.ReadUInt16BigEndian(bytes[(i * 2)..]) / 65535f : bytes[i] / 255f;
        return values;
    }

    /// <summary>A tone curve.</summary>
    /// <param name="at">Where it is.</param>
    /// <param name="next">Where another would follow it.</param>
    public ToneCurve Curve(long at, out long next)
    {
        switch (Text(at))
        {
            case "curv":
                var count = Number(at + 8);
                next = at + 12 + count * 2;
                return count switch
                {
                    0 => ToneCurve.Straight,
                    1 => ToneCurve.Power(Short(at + 12) / 256.0),
                    _ => ToneCurve.Through(Values(at + 12, count, wide: true)),
                };
            case "para":
                // How many numbers each kind of formula has, by its own number.
                ReadOnlySpan<int> lengths = [1, 3, 4, 5, 7];
                var kind = Short(at + 8);
                if (kind >= lengths.Length) throw new InvalidDataException("The profile has a curve of an unknown kind.");
                var numbers = new double[lengths[kind]];
                for (var i = 0; i < numbers.Length; i++) numbers[i] = Fraction(at + 12 + i * 4);
                next = at + 12 + numbers.Length * 4;
                return ToneCurve.Formula(kind, numbers);
            default:
                throw new InvalidDataException("The profile has no curve where it says one is.");
        }
    }
}

/// <summary>A tone curve of a colour profile: what each value from 0 to 1 becomes, itself from 0 to 1.</summary>
internal sealed class ToneCurve
{
    private readonly Func<double, double> _at;

    private ToneCurve(Func<double, double> at) => _at = at;

    /// <summary>The curve that changes nothing.</summary>
    public static ToneCurve Straight { get; } = new(x => x);

    // Worked out once, as most tables end in three of them.
    private static readonly float[] StraightSampled = Straight.Sample();

    /// <summary>A value raised to a power.</summary>
    public static ToneCurve Power(double gamma) => new(x => Raised(x, gamma));

    /// <summary>A curve through evenly spaced values, straight from each to the next.</summary>
    /// <param name="values">At least two.</param>
    public static ToneCurve Through(float[] values)
        => values.Length < 2 ? throw new InvalidDataException("The profile has a curve of fewer than two values.") : new(x =>
        {
            var place = x * (values.Length - 1);
            var before = Math.Min((int)place, values.Length - 2);
            return values[before] + (values[before + 1] - values[before]) * (place - before);
        });

    /// <summary>One of the five formulas a profile can give (ICC.1, parametricCurveType).</summary>
    /// <param name="kind">Which, from 0 to 4.</param>
    /// <param name="n">Its numbers, in the profile's order.</param>
    public static ToneCurve Formula(int kind, double[] n) => new(kind switch
    {
        0 => x => Raised(x, n[0]),
        1 => x => Raised(n[1] * x + n[2], n[0]),
        2 => x => Raised(n[1] * x + n[2], n[0]) + n[3],
        3 => x => x >= n[4] ? Raised(n[1] * x + n[2], n[0]) : n[3] * x,
        _ => x => x >= n[4] ? Raised(n[1] * x + n[2], n[0]) + n[5] : n[3] * x + n[6],
    });

    /// <summary>A curve of lightness, as the eye judges it, made into one of light.</summary>
    public static ToneCurve Lightness(ToneCurve curve) => new(x => Light((float)(100 * curve.At(x) + 16) / 116));

    /// <summary>The light of a value of Lab's own curve, which is lightness and 16 over 116, moved by the hues.</summary>
    public static float Light(float f) => f > 6 / 29f ? f * f * f : (f - 16 / 116f) * (108 / 841f);

    /// <summary>What a value becomes. Never outside 0 to 1, whatever the profile's numbers.</summary>
    public double At(double x) => Math.Clamp(_at(x), 0, 1);

    /// <summary>
    /// How finely what a curve gives is kept beforehand, so that a pixel looks its values up instead of working them out:
    /// enough that no byte is missed even in the dark, where the standard curve is steepest.
    /// </summary>
    public const int Steps = 65536;

    /// <summary>Which of the <see cref="Steps"/> each of a colour's numbers is nearest, those outside 0 to 1 brought to its ends.</summary>
    public static Vector128<int> Step(Vector128<float> colour)
        => Vector128.ConvertToInt32(Vector128.Min(Vector128.Max(colour, Vector128<float>.Zero), Vector128<float>.One) * (Steps - 1) + Vector128.Create(0.5f));

    /// <summary>What it gives at each of the <see cref="Steps"/>.</summary>
    public float[] Sampled() => this == Straight ? StraightSampled : Sample();

    private float[] Sample()
    {
        var values = new float[Steps];
        for (var i = 0; i < Steps; i++) values[i] = (float)At(i / (Steps - 1.0));
        return values;
    }

    // Nothing under nought is raised: it has no root, and the formulas stay at nought there.
    private static double Raised(double x, double power) => x > 0 ? Math.Pow(x, power) : 0;
}
