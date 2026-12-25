using System.Runtime.Intrinsics;

namespace Trovolve.Domain.Imaging;

/// <summary>
/// The colours of a profile that tells them by tables (its <c>A2B0</c>): curves, a grid of colours between whose points
/// the rest lie, more curves, a matrix, and curves again, any of which a profile may leave out.
/// </summary>
internal sealed class ColourTable
{
    // How finely the curves after the grid are kept, so that a pixel looks its values up instead of working them out.
    private const int Steps = 65536;

    // The largest amount of light a table can hold: its 1.
    private const float MostLight = 1 + 32767f / 32768;

    private readonly ToneCurve[] _first;
    private readonly Vector128<float>[]? _points;
    private readonly int[] _grid = [1, 1, 1];
    private readonly int[] _strides = [0, 0, 0];
    private readonly float[][]? _middle;
    private readonly Vector128<float>[]? _matrix;
    private readonly float[][] _last;
    private readonly bool _isLab;

    // What a table's 0 to 1 is of lightness and the two hues.
    private readonly Vector128<float> _span;

    /// <summary>Reads the table.</summary>
    /// <exception cref="InvalidDataException">It is damaged, or of a kind not read.</exception>
    public ColourTable(ColourProfile profile)
    {
        var at = profile.Find("A2B0");
        var form = profile.Text(at);
        var inputs = profile.IsGrey ? 1 : 3;
        if (profile.Byte(at + 8) != inputs || profile.Byte(at + 9) != 3) throw new InvalidDataException("The profile's table is not of its own colours.");
        _isLab = profile.IsLab;
        // The older two-byte tables hold hues so that 65280, not 65535, is the most.
        _span = Vector128.Create(100f, 255, 255, 0) * (form == "mft2" ? 65535f / 65280 : 1);

        if (form is "mft1" or "mft2")
        {
            var wide = form == "mft2";
            for (var i = 0; i < 9; i++)
                if (profile.Fraction(at + 12 + i * 4) != (i % 4 == 0 ? 1 : 0)) throw new InvalidDataException("The profile's table has a matrix, which only colours in light have.");
            var before = wide ? profile.Short(at + 48) : 256;
            var after = wide ? profile.Short(at + 50) : 256;
            var size = wide ? 2 : 1;
            var grid = profile.Byte(at + 10);
            at += wide ? 52 : 48;
            _first = [.. Enumerable.Range(0, inputs).Select(c => ToneCurve.Through(profile.Values(at + (long)c * before * size, before, wide)))];
            at += (long)inputs * before * size;
            _points = Points(profile, at, [.. Enumerable.Repeat(grid, inputs)], wide);
            at += (long)_points.Length * 3 * size;
            _last = [.. Enumerable.Range(0, 3).Select(c => ToneCurve.Through(profile.Values(at + (long)c * after * size, after, wide)).Sampled(Steps))];
        }
        else if (form == "mAB ")
        {
            _last = Curves(profile, at, 12, 3)?.Select(c => c.Sampled(Steps)).ToArray() ?? throw new InvalidDataException("The profile's table has no last curves.");
            _middle = Curves(profile, at, 20, 3)?.Select(c => c.Sampled(Steps)).ToArray();
            if (profile.Number(at + 16) is > 0 and var matrix)
                _matrix = [.. Enumerable.Range(0, 4).Select(column => Vector128.Create(Number(0, column), Number(1, column), Number(2, column), 0))];
            if (profile.Number(at + 24) is > 0 and var table)
                _points = Points(profile, at + table + 20, [.. Enumerable.Range(0, inputs).Select(c => profile.Byte(at + table + c))], profile.Byte(at + table + 16) switch
                {
                    1 => false,
                    2 => true,
                    _ => throw new InvalidDataException("The profile's table has values of an unknown size."),
                });
            else if (inputs == 1) throw new InvalidDataException("The profile makes no colours of a grey picture's number.");
            _first = Curves(profile, at, 28, inputs) ?? [.. Enumerable.Repeat(ToneCurve.Straight, inputs)];

            // Nine numbers row by row, then the three to add.
            float Number(int row, int column) => (float)profile.Fraction(at + matrix + 4 * (column == 3 ? 9 + row : row * 3 + column));
        }
        else throw new InvalidDataException("The profile's table is of an unknown form.");
    }

    /// <summary>Where every level of one of a colour's numbers lies in the table, so that a pixel need not work it out.</summary>
    /// <param name="channel">Which number: 0 to 2, or 0 for grey.</param>
    public Place[] Places(int channel)
    {
        // A grey picture has no second or third number.
        if (channel >= _first.Length) return new Place[256];
        var places = new Place[256];
        for (var level = 0; level < places.Length; level++)
        {
            var value = _first[channel].At(level / 255.0) * Math.Max(_grid[channel] - 1, 1);
            var before = Math.Min((int)value, Math.Max(_grid[channel] - 2, 0));
            places[level] = new Place(before * _strides[channel], (float)(value - before));
        }
        return places;
    }

    /// <summary>The colour at a place, in light.</summary>
    public Vector128<float> At(Place red, Place green, Place blue)
    {
        var colour = _points is null ? Vector128.Create(red.Past, green.Past, blue.Past, 0) : Between(_points, red, green, blue);
        if (_middle is not null) colour = Through(_middle, colour);
        if (_matrix is not null) colour = _matrix[0] * colour.GetElement(0) + _matrix[1] * colour.GetElement(1) + _matrix[2] * colour.GetElement(2) + _matrix[3];
        colour = Through(_last, colour);
        return _isLab ? Light(colour * _span - Vector128.Create(0f, 128, 128, 0)) : colour * MostLight;
    }

    // Within the four of a cell's corners nearest the colour (tetrahedral), as Little CMS does: from the first corner,
    // along the number furthest on, then the next, then the last.
    private Vector128<float> Between(Vector128<float>[] points, Place red, Place green, Place blue)
    {
        var at = red.Point + green.Point + blue.Point;
        (float Past, int Stride) most = (red.Past, _strides[0]), some = (green.Past, _strides[1]), least = (blue.Past, _strides[2]);
        if (most.Past < some.Past) (most, some) = (some, most);
        if (some.Past < least.Past) (some, least) = (least, some);
        if (most.Past < some.Past) (most, some) = (some, most);
        var colour = points[at] * (1 - most.Past);
        colour += points[at += most.Stride] * (most.Past - some.Past);
        colour += points[at += some.Stride] * (some.Past - least.Past);
        return colour + points[at + least.Stride] * least.Past;
    }

    private static Vector128<float> Through(float[][] curves, Vector128<float> colour)
    {
        var step = Vector128.ConvertToInt32(Vector128.Min(Vector128.Max(colour, Vector128<float>.Zero), Vector128<float>.One) * (Steps - 1) + Vector128.Create(0.5f));
        return Vector128.Create(curves[0][step.GetElement(0)], curves[1][step.GetElement(1)], curves[2][step.GetElement(2)], 0);
    }

    // Lightness and two hues, as light under D50.
    private static Vector128<float> Light(Vector128<float> hues)
    {
        var y = (hues.GetElement(0) + 16) / 116;
        return Vector128.Create(0.9642f * Of(y + hues.GetElement(1) / 500), Of(y), 0.8249f * Of(y - hues.GetElement(2) / 200), 0);
        static float Of(float f) => f > 6 / 29f ? f * f * f : (f - 16 / 116f) * (108 / 841f);
    }

    private Vector128<float>[] Points(ColourProfile profile, long at, int[] grid, bool wide)
    {
        if (grid.Any(n => n < 2)) throw new InvalidDataException("The profile's table has no points to lie between.");
        var values = profile.Values(at, grid.Aggregate(3L, (all, n) => all * n), wide);
        var stride = 1;
        for (var c = grid.Length - 1; c >= 0; stride *= grid[c--]) (_grid[c], _strides[c]) = (grid[c], stride);
        var points = new Vector128<float>[values.Length / 3];
        for (var i = 0; i < points.Length; i++) points[i] = Vector128.Create(values[i * 3], values[i * 3 + 1], values[i * 3 + 2], 0);
        return points;
    }

    // Curves one after another, each at a multiple of four; none where the table says it has none.
    private static ToneCurve[]? Curves(ColourProfile profile, long table, int place, int count)
    {
        if (profile.Number(table + place) is not (> 0 and var from)) return null;
        var at = table + from;
        var curves = new ToneCurve[count];
        for (var c = 0; c < count; c++)
        {
            curves[c] = profile.Curve(at, out var next);
            at = (next + 3) / 4 * 4;
        }
        return curves;
    }

    /// <summary>Where a level of one number lies: the grid's point before it, and how far past it, from 0 to 1.</summary>
    /// <param name="Point">The point, counted along this number alone.</param>
    /// <param name="Past">How far past it.</param>
    public readonly record struct Place(int Point, float Past);
}
