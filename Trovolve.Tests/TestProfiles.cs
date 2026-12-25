using System.Buffers.Binary;
using System.Text;

namespace Trovolve.Tests;

/// <summary>
/// Colour profiles (ICC) written part by part, for the kinds no freely given profile has: colours told by tables, and
/// grey pictures'. Their colours are nobody's: what matters is that every reader takes the same ones from them.
/// </summary>
internal static class TestProfiles
{
    /// <summary>A profile holding these parts.</summary>
    /// <param name="parts">Each part's name and content.</param>
    /// <param name="kind">What it is for: <c>mntr</c> for a screen, <c>link</c> for a link between two devices.</param>
    /// <param name="colours">What its pictures are made of: <c>RGB </c> or <c>GRAY</c>.</param>
    /// <param name="through">How it tells colours: <c>XYZ </c> or <c>Lab </c>.</param>
    /// <param name="version">2 or 4.</param>
    public static byte[] Holding((string Name, byte[] Content)[] parts, string kind = "mntr", string colours = "RGB ", string through = "XYZ ", byte version = 4)
    {
        var header = new byte[128];
        header[8] = version;
        Encoding.ASCII.GetBytes(kind).CopyTo(header, 12);
        Encoding.ASCII.GetBytes(colours).CopyTo(header, 16);
        Encoding.ASCII.GetBytes(through).CopyTo(header, 20);
        Encoding.ASCII.GetBytes("acsp").CopyTo(header, 36);
        Fractions(0.9642, 1, 0.8249).CopyTo(header, 68);
        (string Name, byte[] Content)[] all = [("wtpt", Xyz(0.9642, 1, 0.8249)), .. parts];
        var places = new List<byte>(Long(all.Length));
        var contents = new List<byte>();
        foreach (var (name, content) in all)
        {
            places.AddRange([.. Encoding.ASCII.GetBytes(name), .. Long(128 + 4 + all.Length * 12 + contents.Count), .. Long(content.Length)]);
            contents.AddRange(Whole(content));
        }
        byte[] profile = [.. header, .. places, .. contents];
        Long(profile.Length).CopyTo(profile, 0);
        return profile;
    }

    /// <summary>A colour in light.</summary>
    public static byte[] Xyz(double x, double y, double z) => [.. Name("XYZ "), .. Fractions(x, y, z)];

    /// <summary>A curve through these values, from 0 to 1; none for a straight one.</summary>
    public static byte[] Curve(params double[] values) => [.. Name("curv"), .. Long(values.Length), .. values.SelectMany(v => Short(v * 65535))];

    /// <summary>A curve that raises to a power.</summary>
    public static byte[] Power(double gamma) => [.. Name("curv"), .. Long(1), .. Short(gamma * 256)];

    /// <summary>A curve by one of the profile's formulas.</summary>
    public static byte[] Formula(int kind, params double[] numbers) => [.. Name("para"), .. Short(kind), 0, 0, .. Fractions(numbers)];

    /// <summary>A table in one of the two old forms.</summary>
    /// <param name="wide">Whether its values take two bytes each (<c>mft2</c>) or one (<c>mft1</c>).</param>
    /// <param name="inputs">How many numbers a colour comes in as: 3, or 1 for grey.</param>
    /// <param name="grid">How many points it has along each.</param>
    /// <param name="at">What it gives at a point, each number from 0 to 1.</param>
    /// <param name="before">What each number becomes first.</param>
    /// <param name="after">What each number becomes last.</param>
    /// <param name="stretch">The first number of its matrix, which only means something for colours in light.</param>
    public static byte[] OldTable(bool wide, int inputs, int grid, Func<double[], double[]> at, Func<double, double> before, Func<double, double> after, double stretch = 1)
    {
        var steps = wide ? 1024 : 256;
        var curves = Enumerable.Range(0, steps).Select(i => i / (steps - 1.0)).ToList();
        return
        [
            .. Name(wide ? "mft2" : "mft1"), (byte)inputs, 3, (byte)grid, 0, .. Fractions(stretch, 0, 0, 0, 1, 0, 0, 0, 1),
            .. wide ? [.. Short(steps), .. Short(steps)] : Array.Empty<byte>(),
            .. Enumerable.Range(0, inputs).SelectMany(_ => curves.SelectMany(x => Value(before(x)))),
            .. Points(inputs, grid).SelectMany(at).SelectMany(Value),
            .. Enumerable.Range(0, 3).SelectMany(_ => curves.SelectMany(x => Value(after(x)))),
        ];
        byte[] Value(double v) => TestProfiles.Value(wide, v);
    }

    /// <summary>A table in the newer form (<c>mAB</c>), any part of which may be left out.</summary>
    /// <param name="last">The three curves its colours go through last.</param>
    /// <param name="matrix">Nine numbers and three to add, before that.</param>
    /// <param name="middle">The three curves before the matrix.</param>
    /// <param name="points">The points of the table, as <see cref="Table"/> writes them.</param>
    /// <param name="first">The curves the picture's own numbers go through first.</param>
    /// <param name="inputs">How many numbers a colour comes in as.</param>
    public static byte[] NewTable(byte[][] last, double[]? matrix = null, byte[][]? middle = null, byte[]? points = null, byte[][]? first = null, int inputs = 3)
    {
        var parts = new[] { Together(last), matrix is null ? null : Fractions(matrix), Together(middle), points, Together(first) };
        var places = new List<byte>();
        var contents = new List<byte>();
        foreach (var part in parts)
        {
            places.AddRange(Long(part is null ? 0 : 32 + contents.Count));
            if (part is not null) contents.AddRange(Whole(part));
        }
        return [.. Name("mAB "), (byte)inputs, 3, 0, 0, .. places, .. contents];
    }

    /// <summary>The points of a table in the newer form.</summary>
    /// <param name="wide">Whether each value takes two bytes.</param>
    /// <param name="grid">How many points it has along each number a colour comes in as.</param>
    /// <param name="at">What it gives at a point, each number from 0 to 1.</param>
    public static byte[] Table(bool wide, int[] grid, Func<double[], double[]> at)
        => [.. grid.Select(n => (byte)n), .. new byte[16 - grid.Length], (byte)(wide ? 2 : 1), 0, 0, 0,
            .. Points(grid).SelectMany(at).SelectMany(v => Value(wide, v))];

    private static IEnumerable<double[]> Points(int inputs, int grid) => Points([.. Enumerable.Repeat(grid, inputs)]);

    // The last number goes round first, as profiles have it.
    private static IEnumerable<double[]> Points(int[] grid)
        => grid.Aggregate((IEnumerable<double[]>)[[]], (points, n) => points.SelectMany(p => Enumerable.Range(0, n).Select(i => (double[])[.. p, i / Math.Max(n - 1.0, 1)])));

    private static byte[]? Together(byte[][]? curves) => curves is null ? null : [.. curves.SelectMany(Whole)];

    // Every part starts at a multiple of four.
    private static byte[] Whole(byte[] part) => [.. part, .. new byte[(4 - part.Length % 4) % 4]];

    private static byte[] Name(string name) => [.. Encoding.ASCII.GetBytes(name), 0, 0, 0, 0];

    private static byte[] Fractions(params double[] values) => [.. values.SelectMany(v => Long((int)Math.Round(v * 65536)))];

    // A number from 0 to 1, in one byte or two.
    private static byte[] Value(bool wide, double v) => wide ? Short(v * 65535) : [(byte)Math.Round(Math.Clamp(v, 0, 1) * 255)];

    private static byte[] Short(double value)
    {
        var bytes = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)Math.Round(Math.Clamp(value, 0, 65535)));
        return bytes;
    }

    private static byte[] Long(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }
}
