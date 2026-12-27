using ImageMagick;
using Trovolve.Domain.Imaging;

namespace Trovolve.Tests.Domain;

/// <summary>
/// Colours turned to standard ones by Trovolve, held to Magick.NET's own conversion (Little CMS), on every system: only
/// Windows uses it, but nothing in it is Windows' own.
/// </summary>
public class ColourConversionTests
{
    // Every level of grey, the corners of the cube, and colours from all over it, in every order of red, green and blue.
    private static byte[] Colours()
    {
        var colours = new List<byte>();
        for (var level = 0; level < 256; level++) colours.AddRange([(byte)level, (byte)level, (byte)level]);
        for (var corner = 0; corner < 8; corner++) colours.AddRange([(byte)((corner & 1) * 255), (byte)((corner >> 1 & 1) * 255), (byte)((corner >> 2) * 255)]);
        var random = new byte[12_000 - colours.Count];
        new Random(175).NextBytes(random);
        return [.. colours, .. random];
    }

    // The same colours as Magick.NET turns them to standard ones, worked out in full: its quick way goes through a coarse
    // grid of its own, which is up to 20 levels off at the edge of what standard colours can show.
    private static byte[] ThroughMagick(byte[] rgb, byte[] profile, bool grey = false)
    {
        using var image = new MagickImage(rgb, new PixelReadSettings((uint)rgb.Length / 3, 1, StorageType.Char, PixelMapping.RGB));
        if (grey) image.ColorSpace = ColorSpace.Gray;
        image.SetProfile(new ColorProfile(profile));
        image.TransformColorSpace(ColorProfiles.SRGB, ColorTransformMode.HighRes);
        using var pixels = image.GetPixels();
        return pixels.ToByteArray(PixelMapping.RGB)!;
    }

    private static async Task ReadsAsMagickDoes(byte[] colours, byte[] profile, CancellationToken ct, bool grey = false)
    {
        ct.ThrowIfCancellationRequested();
        var expected = ThroughMagick(colours, profile, grey);
        var converted = new byte[colours.Length];
        await Assert.That(ColourConversion.From(profile)!.TryConvert(colours, converted)).IsTrue();
        var apart = converted.Zip(expected, (a, b) => Math.Abs(a - b)).ToList();
        await Assert.That(apart.Max()).IsLessThanOrEqualTo(1);
        await Assert.That(apart.Average()).IsLessThan(0.05);
        // The conversion did something, so that agreeing means something.
        await Assert.That(expected.AsSpan().SequenceEqual(colours)).IsFalse();
    }

    /// <summary>A profile to convert from, named in the test's title.</summary>
    /// <param name="Name">Whose colours it is of.</param>
    /// <param name="Bytes">The profile.</param>
    public sealed record ProfileCase(string Name, byte[] Bytes)
    {
        /// <inheritdoc />
        public override string ToString() => Name;
    }

    /// <summary>Colour profiles made of primaries and curves, as cameras and screens have.</summary>
    public static IEnumerable<Func<ProfileCase>> MatrixProfiles()
    {
        yield return () => new("Adobe RGB (1998)", ColorProfiles.AdobeRGB1998.ToByteArray()!);
        yield return () => new("Apple RGB", ColorProfiles.AppleRGB.ToByteArray()!);
        yield return () => new("ColorMatch RGB", ColorProfiles.ColorMatchRGB.ToByteArray()!);
    }

    [Test]
    [MethodDataSource(nameof(MatrixProfiles))]
    public async Task Colours_In_A_Profile_Of_Primaries_Are_Turned_To_Standard_Ones_As_Magick_Does(ProfileCase profile, CancellationToken ct)
        => await ReadsAsMagickDoes(Colours(), profile.Bytes, ct);

    // A picture's numbers as light, through made-up primaries, as a table holds light: 1 is just under 2.
    private static double[] InLight(double[] rgb)
        => [.. new[] { (0.61, 0.21, 0.149), (0.311, 0.63, 0.063), (0.02, 0.06, 0.745) }.Select(p => (p.Item1 * rgb[0] + p.Item2 * rgb[1] + p.Item3 * rgb[2]) * 32768 / 65535)];

    // As lightness and two hues, as the newer tables hold them: a hue of none is 128 of 255.
    private static double[] InHues(double[] rgb)
        => [0.3 * rgb[0] + 0.6 * rgb[1] + 0.1 * rgb[2], (128 + 60 * (rgb[0] - rgb[1])) / 255, (128 + 60 * (0.5 * rgb[0] + 0.5 * rgb[1] - rgb[2])) / 255];

    // The same in the oldest two-byte way, where 65280 is what 65535 is in the newer.
    private static double[] InOldHues(double[] rgb) => [.. InHues(rgb).Select(v => v * 65280 / 65535)];

    private static double Same(double x) => x;

    private static double Darker(double x) => Math.Pow(x, 1.8);

    private static byte[] Tabled(byte[] table, string through) => TestProfiles.Holding([("A2B0", table)], through: through, kind: "prtr");

    /// <summary>Colour profiles that tell their colours by tables, in each of the forms there are.</summary>
    public static IEnumerable<Func<ProfileCase>> TableProfiles()
    {
        yield return () => new("one-byte table of light", Tabled(TestProfiles.OldTable(false, 3, 9, InLight, Darker, Same), "XYZ "));
        yield return () => new("one-byte table of hues", Tabled(TestProfiles.OldTable(false, 3, 9, InHues, Same, Same), "Lab "));
        yield return () => new("two-byte table of light", Tabled(TestProfiles.OldTable(true, 3, 9, InLight, Same, Darker), "XYZ "));
        yield return () => new("two-byte table of hues", Tabled(TestProfiles.OldTable(true, 3, 9, InOldHues, Darker, Same), "Lab "));
        yield return () => new("newer table of hues", Tabled(TestProfiles.NewTable([TestProfiles.Curve(), TestProfiles.Curve(), TestProfiles.Curve()],
            points: TestProfiles.Table(true, [7, 9, 5], InHues), first: [TestProfiles.Power(1.2), TestProfiles.Curve(0, 0.4, 1), TestProfiles.Curve()]), "Lab "));
        // As Apple's sharing profiles are: a table, the standard curve, then primaries.
        yield return () => new("newer table with every part", Tabled(TestProfiles.NewTable([TestProfiles.Curve(), TestProfiles.Curve(), TestProfiles.Curve()],
            [0.305, 0.155, 0.01, 0.105, 0.315, 0.03, 0.007, 0.03, 0.37, 0, 0, 0],
            [.. Enumerable.Repeat(TestProfiles.Formula(3, 2.4, 1 / 1.055, 0.055 / 1.055, 1 / 12.92, 0.04045), 3)],
            TestProfiles.Table(false, [17, 17, 17], c => [c[0] * 0.9 + c[1] * 0.1, c[1], c[2] * 0.8 + c[0] * 0.2]),
            [TestProfiles.Curve(), TestProfiles.Curve(), TestProfiles.Curve()]), "XYZ "));
        yield return () => new("newer form with no table", Tabled(TestProfiles.NewTable([TestProfiles.Curve(), TestProfiles.Curve(), TestProfiles.Curve()],
            [0.305, 0.155, 0.01, 0.105, 0.315, 0.03, 0.007, 0.03, 0.37, 0, 0, 0], [.. Enumerable.Repeat(TestProfiles.Power(2.2), 3)]), "XYZ "));
    }

    [Test]
    [MethodDataSource(nameof(TableProfiles))]
    public async Task Colours_In_A_Profile_Of_Tables_Are_Turned_To_Standard_Ones_As_Magick_Does(ProfileCase profile, CancellationToken ct)
        => await ReadsAsMagickDoes(Colours(), profile.Bytes, ct);

    private static byte[] Greys() => Colours()[..(256 * 3)];

    /// <summary>Grey pictures' profiles: one curve, or a table, told as light or as lightness.</summary>
    public static IEnumerable<Func<ProfileCase>> GreyProfiles()
    {
        yield return () => new("a curve of light", TestProfiles.Holding([("kTRC", TestProfiles.Power(1.8))], colours: "GRAY"));
        yield return () => new("a curve of lightness", TestProfiles.Holding([("kTRC", TestProfiles.Curve(0, 0.3, 0.7, 1))], colours: "GRAY", through: "Lab "));
        yield return () => new("an old table", TestProfiles.Holding([("A2B0", TestProfiles.OldTable(true, 1, 17, g => [0.4821 * g[0], 0.5 * g[0], 0.41245 * g[0]], Darker, Same))], colours: "GRAY"));
        yield return () => new("a newer table", TestProfiles.Holding([("A2B0", TestProfiles.NewTable([TestProfiles.Curve(), TestProfiles.Curve(), TestProfiles.Curve()],
            points: TestProfiles.Table(true, [9], g => InHues([g[0], g[0], g[0]])), inputs: 1))], colours: "GRAY", through: "Lab "));
    }

    [Test]
    [MethodDataSource(nameof(GreyProfiles))]
    public async Task A_Grey_Picture_Is_Turned_To_Standard_Greys_As_Magick_Does(ProfileCase profile, CancellationToken ct)
        => await ReadsAsMagickDoes(Greys(), profile.Bytes, ct, grey: true);

    [Test]
    public async Task A_Coloured_Picture_With_A_Grey_Profile_Is_Not_Converted_And_Not_Changed(CancellationToken ct)
    {
        byte[] picture = [10, 10, 10, 20, 21, 20];
        var before = picture.ToArray();
        await Assert.That(ColourConversion.From(GreyProfiles().First()().Bytes)!.TryConvert(picture, picture)).IsFalse();
        await Assert.That(picture).IsEquivalentTo(before);
        await Assert.That(ColourConversion.From(GreyProfiles().First()().Bytes)!.TryConvert([10, 10, 11], picture)).IsFalse();
    }

    [Test]
    public async Task A_Picture_Can_Be_Converted_Where_It_Is(CancellationToken ct)
    {
        var conversion = ColourConversion.From(MatrixProfiles().First()().Bytes)!;
        var colours = Colours();
        var apart = new byte[colours.Length];
        await Assert.That(conversion.TryConvert(colours, apart)).IsTrue();
        await Assert.That(conversion.TryConvert(colours, colours)).IsTrue();
        await Assert.That(colours.AsSpan().SequenceEqual(apart)).IsTrue();
    }

    [Test]
    public async Task A_Picture_Shared_Out_Over_The_Cores_Comes_Out_As_On_One(CancellationToken ct)
    {
        foreach (var profile in new[] { MatrixProfiles().First()().Bytes, TableProfiles().First()().Bytes })
        {
            var conversion = ColourConversion.From(profile)!;
            // Enough for several shares, and one that is not full.
            var picture = Enumerable.Range(0, 3 * 400_001).Select(i => (byte)(i * 31 % 251)).ToArray();
            var plain = new byte[picture.Length];
            await Assert.That(conversion.TryConvert(picture, plain)).IsTrue();
            await Assert.That(conversion.TryConvert(picture, ct)).IsTrue();
            await Assert.That(picture.AsSpan().SequenceEqual(plain)).IsTrue();
        }
        // A picture with colours, some way in, is left whole where the profile is a grey one's.
        var coloured = new byte[3 * 300_000];
        coloured[^1] = 1;
        await Assert.That(ColourConversion.From(GreyProfiles().First()().Bytes)!.TryConvert(coloured, ct)).IsFalse();
        await Assert.That(coloured.Count(b => b != 0)).IsEqualTo(1);
    }

    [Test]
    public async Task A_Conversion_Told_To_Stop_Stops()
        => await Assert.That(() => ColourConversion.DisplayP3.TryConvert(new byte[3 * 300_000], new CancellationToken(true))).Throws<OperationCanceledException>();

    private static (string, byte[])[] Primaries(byte[]? curve = null, byte[]? red = null) =>
    [
        ("rTRC", curve ?? TestProfiles.Power(2.2)), ("gTRC", TestProfiles.Power(2.2)), ("bTRC", TestProfiles.Power(2.2)),
        ("rXYZ", red ?? TestProfiles.Xyz(0.4361, 0.2225, 0.0139)), ("gXYZ", TestProfiles.Xyz(0.3851, 0.7169, 0.0971)), ("bXYZ", TestProfiles.Xyz(0.1431, 0.0606, 0.7141)),
    ];

    private static byte[][] Curves(byte[]? curve = null) => [.. Enumerable.Repeat(curve ?? TestProfiles.Curve(), 3)];

    /// <summary>Profiles no conversion is made from: of other things than a picture's red, green and blue, or damaged.</summary>
    public static IEnumerable<Func<ProfileCase>> UnusableProfiles()
    {
        yield return () => new("nothing", []);
        yield return () => new("not a profile", new byte[500]);
        yield return () => new("CMYK", ColorProfiles.CoatedFOGRA39.ToByteArray()!);
        yield return () => new("Lab pictures", TestProfiles.Holding(Primaries(), colours: "Lab "));
        yield return () => new("a link between two devices", TestProfiles.Holding(Primaries(), kind: "link"));
        yield return () => new("a list of named colours", TestProfiles.Holding(Primaries(), kind: "nmcl"));
        yield return () => new("colours through neither light nor hues", TestProfiles.Holding(Primaries(), through: "RGB "));
        yield return () => new("no curves", TestProfiles.Holding([]));
        yield return () => new("a colour that is no colour", TestProfiles.Holding(Primaries(red: TestProfiles.Curve())));
        yield return () => new("a curve that is no curve", TestProfiles.Holding(Primaries(TestProfiles.Xyz(1, 1, 1))));
        yield return () => new("a formula of an unknown kind", TestProfiles.Holding(Primaries(TestProfiles.Formula(5, 1, 1, 1, 1, 1, 1, 1))));
        yield return () => new("larger than any real one", [.. TestProfiles.Holding(Primaries()), .. new byte[16 * 1024 * 1024]]);
        yield return () => new("white as dark as black", TestProfiles.Holding([.. Primaries().Select(p => p.Item1.EndsWith("TRC") ? (p.Item1, TestProfiles.Curve(0, 0)) : p)]));
        yield return () => new("a grey table of light from nothing", TestProfiles.Holding([("A2B0", TestProfiles.NewTable(Curves(), inputs: 1))], colours: "GRAY"));
        yield return () => new("a table of an unknown form", TestProfiles.Holding([("A2B0", TestProfiles.Curve(3, 0.012))]));
        yield return () => new("a table for grey in a colour profile", TestProfiles.Holding([("A2B0", TestProfiles.OldTable(false, 1, 3, g => [g[0], g[0], g[0]], Same, Same))]));
        yield return () => new("an old table with a matrix", TestProfiles.Holding([("A2B0", TestProfiles.OldTable(false, 3, 3, InLight, Same, Same, stretch: 0.9))]));
        yield return () => new("a table of one point", TestProfiles.Holding([("A2B0", TestProfiles.OldTable(false, 3, 1, _ => [0.5, 0.5, 0.5], Same, Same))]));
        yield return () => new("a newer table with no last curves", TestProfiles.Holding([("A2B0", Without(TestProfiles.NewTable(Curves()), 12))]));
        yield return () => new("values of three bytes", TestProfiles.Holding([("A2B0", TestProfiles.NewTable(Curves(), points: Three(TestProfiles.Table(false, [2, 2, 2], InLight))))]));
        yield return () => new("a two-byte table with curves of one value", TestProfiles.Holding([("A2B0", OneValue(TestProfiles.OldTable(true, 3, 3, InLight, Same, Same)))]));

        static byte[] Without(byte[] table, int part) { table.AsSpan(part, 4).Clear(); return table; }
        static byte[] Three(byte[] points) { points[16] = 3; return points; }
        static byte[] OneValue(byte[] table) { (table[48], table[49]) = (0, 1); return table; }
    }

    [Test]
    [MethodDataSource(nameof(UnusableProfiles))]
    public async Task A_Profile_That_Cannot_Be_Used_Gives_No_Conversion(ProfileCase profile, CancellationToken ct)
        => await Assert.That(ColourConversion.From(profile.Bytes)).IsNull();

    /// <summary>Profiles whose curves are formulas, each of the five there are; and for a scanner and a space of colours, not a screen.</summary>
    public static IEnumerable<Func<ProfileCase>> FormulaProfiles()
    {
        yield return () => new("the first three formulas", TestProfiles.Holding(
            Curved(TestProfiles.Formula(0, 1.8), TestProfiles.Formula(1, 2.2, 0.95, 0.05), TestProfiles.Formula(2, 2.2, 1.04, -0.04, 0.01)), kind: "scnr"));
        yield return () => new("the last two formulas", TestProfiles.Holding(
            Curved(TestProfiles.Formula(3, 2.4, 1 / 1.055, 0.055 / 1.055, 1 / 12.92, 0.04045), TestProfiles.Formula(4, 2.4, 0.93, 0.05, 0.08, 0.045, 0.01, 0.002), TestProfiles.Curve()), kind: "spac"));

        static (string, byte[])[] Curved(byte[] red, byte[] green, byte[] blue) => [("rTRC", red), ("gTRC", green), ("bTRC", blue), .. Primaries()[3..]];
    }

    [Test]
    [MethodDataSource(nameof(FormulaProfiles))]
    public async Task Every_Formula_A_Curve_Can_Have_Is_Read_As_Magick_Does(ProfileCase profile, CancellationToken ct) => await ReadsAsMagickDoes(Colours(), profile.Bytes, ct);

    /// <summary>Every kind of profile that is read, for damaging.</summary>
    public static IEnumerable<Func<ProfileCase>> EveryProfile() => MatrixProfiles().Concat(TableProfiles()).Concat(GreyProfiles()).Concat(FormulaProfiles());

    [Test]
    [MethodDataSource(nameof(EveryProfile))]
    public async Task A_Profile_Cut_Short_Or_Changed_Anywhere_Never_Stops_The_Program(ProfileCase profile, CancellationToken ct)
    {
        var picture = Colours()[..3000];
        var to = new byte[picture.Length];
        var random = new Random(175);
        var length = profile.Bytes.Length;
        // Every length through the header and the list of parts, then lengths all through the rest.
        for (var cut = 0; cut < length; cut += cut < 300 ? 1 : Math.Max(length / 30, 1)) Try(profile.Bytes[..cut]);
        for (var i = 0; i < 100; i++)
        {
            var changed = profile.Bytes.ToArray();
            // Mostly among the places and lengths, which come first, where a change does the most.
            for (var change = random.Next(1, 5); change > 0; change--)
                changed[random.Next(random.Next(3) == 0 ? length : Math.Min(length, 400))] = (byte)(random.Next(3) == 0 ? 255 : random.Next(256));
            Try(changed);
        }
        // The profile itself is still good: damaging copies of it proved something.
        await Assert.That(ColourConversion.From(profile.Bytes)).IsNotNull();

        void Try(byte[] damaged)
        {
            ct.ThrowIfCancellationRequested();
            ColourConversion.From(damaged)?.TryConvert(picture, to);
        }
    }

    [Test]
    public async Task A_Heic_Naming_Display_P3_Is_Converted_Only_Where_The_System_Took_It_For_Standard_Colours()
    {
        byte[] named = new TestHeif { Boxes = [TestHeif.Nclx(12, 1, 6)] }.Write();
        await Assert.That(ColourConversion.LeftBySystem(named, takenForStandard: true)).IsSameReferenceAs(ColourConversion.DisplayP3);
        // Converted already: once more would be once too often.
        await Assert.That(ColourConversion.LeftBySystem(named, takenForStandard: false)).IsNull();
        // Standard colours, a profile the system reads for itself, no colours named, and no HEIC at all.
        await Assert.That(ColourConversion.LeftBySystem(new TestHeif { Boxes = [TestHeif.Nclx(1, 13, 6)] }.Write(), takenForStandard: true)).IsNull();
        await Assert.That(ColourConversion.LeftBySystem(new TestHeif { Boxes = [TestHeif.Profile([1, 2, 3])] }.Write(), takenForStandard: true)).IsNull();
        await Assert.That(ColourConversion.LeftBySystem(new TestHeif().Write(), takenForStandard: true)).IsNull();
        await Assert.That(ColourConversion.LeftBySystem([1, 2, 3], takenForStandard: true)).IsNull();
    }
}
