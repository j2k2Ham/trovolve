using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Trovolve.Domain.Services;

namespace Trovolve.Infrastructure.Places;

/// <summary>
/// Names the nearest town to a position, and the landmark or area a position is at, from lists bundled
/// with the application, so that where a picture was taken never has to be sent to an online service.
/// The lists are extracts of GeoNames data, licensed CC BY 4.0, https://www.geonames.org/: "cities1000"
/// (places of 1,000 people or more), a selection of sights, parks and districts, and the postal codes of the United States.
/// </summary>
public sealed partial class GeoNamesPlaceResolver : IPlaceNameResolver
{
    /// <summary>The list of towns built into the program.</summary>
    public const string Towns = "Trovolve.Infrastructure.Places.places.tsv.gz";
    /// <summary>The list of landmarks built into the program.</summary>
    public const string Landmarks = "Trovolve.Infrastructure.Places.landmarks.tsv.gz";
    /// <summary>The list of ZIP codes built into the program.</summary>
    public const string Zips = "Trovolve.Infrastructure.Places.zips.tsv.gz";
    /// <summary>Within this distance the picture is said to be in the place; beyond it, near the place.</summary>
    public const double InsideKm = 3;
    /// <summary>Beyond this distance no place is named.</summary>
    public const double NearKm = 80;
    private const double KmPerDegree = 111.2;

    private readonly Lazy<Index> _index;
    private readonly Lazy<LandmarkIndex> _landmarks;
    private readonly Lazy<Dictionary<string, PlaceMatch>> _zips;

    /// <summary>Names places from the lists built into the program.</summary>
    public GeoNamesPlaceResolver()
        : this(() => OpenBundledList(typeof(GeoNamesPlaceResolver).Assembly), () => OpenBundledList(typeof(GeoNamesPlaceResolver).Assembly, Landmarks),
            () => OpenBundledList(typeof(GeoNamesPlaceResolver).Assembly, Zips)) { }

    /// <summary>Names places from the lists given, read the first time a place is asked for.</summary>
    /// <param name="openList">Opens tab-separated lines of name, region, country code, latitude, longitude.</param>
    /// <param name="openLandmarks">Opens tab-separated lines of name, latitude, longitude, reach in metres; none are known without it.</param>
    /// <param name="openZips">Opens tab-separated lines of ZIP code, town, region, country code, latitude, longitude; none are known without it.</param>
    public GeoNamesPlaceResolver(Func<TextReader> openList, Func<TextReader>? openLandmarks = null, Func<TextReader>? openZips = null)
    {
        _index = new Lazy<Index>(() => Index.Load(openList));
        _landmarks = new Lazy<LandmarkIndex>(() => LandmarkIndex.Load(openLandmarks));
        _zips = new Lazy<Dictionary<string, PlaceMatch>>(() => LoadZips(openZips));
    }

    /// <inheritdoc />
    public string? Describe(double latitude, double longitude)
    {
        if (NearestTown(latitude, longitude) is not { } town) return null;
        var name = _index.Value.NameOf(town.Index);
        return town.Km <= InsideKm ? name : $"Near {name}";
    }

    /// <inheritdoc />
    public PlaceMatch? Locate(double latitude, double longitude)
    {
        // The two lists take about as long as each other to read, so the first place asked for has them read at once.
        if (!_landmarks.IsValueCreated) Parallel.Invoke(() => _ = _index.Value, () => _ = _landmarks.Value);
        if (NearestTown(latitude, longitude) is not { } town) return null;
        var towns = _index.Value;
        var landmark = _landmarks.Value.At(latitude, longitude);
        return new PlaceMatch(towns.Town[town.Index], towns.Region[town.Index], towns.Country[town.Index],
            towns.Latitude[town.Index], towns.Longitude[town.Index], landmark?.Name, landmark?.Latitude, landmark?.Longitude);
    }

    /// <inheritdoc />
    public IReadOnlyList<PlaceMatch> Search(string text)
    {
        var comma = text.IndexOf(',');
        var name = (comma < 0 ? text : text[..comma]).Trim();
        var within = comma < 0 ? string.Empty : text[(comma + 1)..].Trim();
        if (name.Length == 0) return [];
        // Any other name with a number in it ("100 Mile House") is looked for as a town.
        if (ZipCode().Match(name) is { Success: true } zip) return _zips.Value.TryGetValue(zip.Groups[1].Value, out var coded) ? [coded] : [];
        var towns = _index.Value;
        return [.. Enumerable.Range(0, towns.Town.Count)
            .Where(i => Begins(towns.Town[i], name) && (Begins(towns.Region[i], within) || Begins(towns.Country[i], within)))
            .OrderBy(i => towns.Town[i].Length).ThenBy(i => towns.Town[i], StringComparer.Ordinal).ThenBy(i => towns.Region[i], StringComparer.Ordinal)
            .Select(i => new PlaceMatch(towns.Town[i], towns.Region[i], towns.Country[i], towns.Latitude[i], towns.Longitude[i]))];
    }

    // "59701", or with the four digits that say the street, "59701-1234": the town is the same.
    [GeneratedRegex(@"^(\d{5})(-\d{4})?$", RegexOptions.CultureInvariant)]
    private static partial Regex ZipCode();

    // Read only once a ZIP code is asked for, which most people never do.
    private static Dictionary<string, PlaceMatch> LoadZips(Func<TextReader>? open)
    {
        var zips = new Dictionary<string, PlaceMatch>(StringComparer.Ordinal);
        if (open is null) return zips;
        using var reader = open();
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('\t');
            if (parts.Length < 6 || !TryPosition(parts[4], parts[5], out var latitude, out var longitude)) continue;
            zips[parts[0]] = new PlaceMatch(parts[1], parts[2], parts[3], latitude, longitude);
        }
        return zips;
    }

    private static bool Begins(string name, string start)
        => CultureInfo.InvariantCulture.CompareInfo.IsPrefix(name, start, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    private (int Index, double Km)? NearestTown(double latitude, double longitude)
    {
        if (double.IsNaN(latitude) || double.IsNaN(longitude) || Math.Abs(latitude) > 90 || Math.Abs(longitude) > 180) return null;
        var index = _index.Value;
        var eastWest = EastWest(latitude);

        // Places are filed by whole degree. The photo's own cell first: in a crowded country what is found there is nearer
        // than any place of most cells around it, which are then passed over. Then every cell that can hold one within reach.
        int row = Index.Row(latitude), column = Index.Column(longitude);
        int rows = (int)Math.Ceiling(NearKm / KmPerDegree), columns = Math.Min(180, (int)Math.Ceiling(NearKm / (KmPerDegree * eastWest)));
        var (best, bestSquare) = NearestIn(index, row, column, latitude, longitude, eastWest, (-1, double.MaxValue));
        for (int r = Math.Max(0, row - rows); r <= Math.Min(179, row + rows); r++)
            for (int c = column - columns; c <= column + columns; c++)
            {
                double north = Gap(latitude + 90, r) * KmPerDegree, east = Gap(longitude + 180, c) * KmPerDegree * eastWest;
                if (north * north + east * east <= bestSquare && (r, c) != (row, column))
                    (best, bestSquare) = NearestIn(index, r, ((c % 360) + 360) % 360, latitude, longitude, eastWest, (best, bestSquare));
            }
        var bestKm = Math.Sqrt(bestSquare);
        return best < 0 || bestKm > NearKm ? null : (best, bestKm);
    }

    // The nearest place in one cell, or the one already found where none is nearer.
    private static (int Index, double SquareKm) NearestIn(Index index, int row, int column, double latitude, double longitude, double eastWest, (int Index, double SquareKm) best)
    {
        ReadOnlySpan<float> norths = CollectionsMarshal.AsSpan(index.Latitude), easts = CollectionsMarshal.AsSpan(index.Longitude);
        foreach (var i in index.Cell(row, column))
        {
            var square = SquareKm(latitude, longitude, norths[i], easts[i], eastWest);
            if (square < best.SquareKm) best = (i, square);
        }
        return best;
    }

    // How many degrees a position is from the nearest edge of a cell one degree across; none when it is inside.
    private static double Gap(double at, int cell) => Math.Max(0, Math.Max(cell - at, at - (cell + 1)));

    // How much shorter a degree of longitude is than one of latitude, this far from the equator.
    private static double EastWest(double latitude) => Math.Max(0.01, Math.Cos(latitude * Math.PI / 180));

    // How far apart two places are, squared: enough to tell which is nearer, thousands of times for one photo in a crowded country.
    private static double SquareKm(double latitude, double longitude, double otherLatitude, double otherLongitude, double eastWest)
    {
        double north = (otherLatitude - latitude) * KmPerDegree;
        double east = Math.Abs(otherLongitude - longitude);
        east = Math.Min(east, 360 - east) * KmPerDegree * eastWest;
        return north * north + east * east;
    }

    /// <summary>Opens a list built into <paramref name="assembly"/>, saying so plainly when a build left it out.</summary>
    public static TextReader OpenBundledList(Assembly assembly, string resource = Towns)
    {
        var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The place list ({resource}) is missing from the build.");
        return new StreamReader(new GZipStream(stream, CompressionMode.Decompress));
    }

    private static bool TryPosition(ReadOnlySpan<char> latitude, ReadOnlySpan<char> longitude, out float lat, out float lon)
    {
        lon = 0;
        return float.TryParse(latitude, NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
            && float.TryParse(longitude, NumberStyles.Float, CultureInfo.InvariantCulture, out lon);
    }

    private sealed class Index
    {
        /// <summary>Each town's name, by its number.</summary>
        public readonly List<string> Town = [];
        /// <summary>Each town's state, province or county.</summary>
        public readonly List<string> Region = [];
        /// <summary>Each town's country code.</summary>
        public readonly List<string> Country = [];
        /// <summary>Where each town is: degrees north.</summary>
        public readonly List<float> Latitude = [];
        /// <summary>Where each town is: degrees east.</summary>
        public readonly List<float> Longitude = [];
        private readonly List<int>?[] _cells = new List<int>?[180 * 360];

        /// <summary>The band of one degree of latitude a position is in.</summary>
        public static int Row(double latitude) => Math.Clamp((int)Math.Floor(latitude) + 90, 0, 179);
        /// <summary>The band of one degree of longitude a position is in.</summary>
        public static int Column(double longitude) => Math.Clamp((int)Math.Floor(longitude) + 180, 0, 359);
        /// <summary>The towns in one square of a degree.</summary>
        public ReadOnlySpan<int> Cell(int row, int column) => CollectionsMarshal.AsSpan(_cells[row * 360 + column]);

        // "Buxton, North Carolina, US"; the region is left out where the list has none.
        /// <summary>A town in words, as the Clean up screens name it.</summary>
        public string NameOf(int i) => string.Join(", ", new[] { Town[i], Region[i], Country[i] }.Where(p => p.Length > 0));

        /// <summary>Reads the list of towns, each filed under the square of a degree it is in.</summary>
        public static Index Load(Func<TextReader> open)
        {
            var index = new Index();
            // A few thousand regions and countries stand beside 170,000 towns: each name is kept once.
            var names = new Dictionary<string, string>(StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();
            Span<Range> parts = stackalloc Range[6];
            using var reader = open();
            while (reader.ReadLine() is { } read)
            {
                var line = read.AsSpan();
                if (line.Split(parts, '\t') < 5 || !TryPosition(line[parts[3]], line[parts[4]], out var latitude, out var longitude)) continue;
                index.Town.Add(line[parts[0]].ToString());
                index.Region.Add(Once(names, line[parts[1]]));
                index.Country.Add(Once(names, line[parts[2]]));
                index.Latitude.Add(latitude);
                index.Longitude.Add(longitude);
                (index._cells[Row(latitude) * 360 + Column(longitude)] ??= []).Add(index.Town.Count - 1);
            }
            return index;
        }

        private static string Once(Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> names, ReadOnlySpan<char> name)
        {
            if (!names.TryGetValue(name, out var kept)) names[name] = kept = name.ToString();
            return kept;
        }
    }

    /// <summary>
    /// Sights, parks and districts, each a point with the distance its name reaches. The list gives a
    /// feature one point however large it is, so the reach is short: within it the picture was taken at
    /// the place rather than somewhere near it.
    /// </summary>
    private sealed class LandmarkIndex
    {
        // Cells a twentieth of a degree across: about 5.5 km north to south, several times the longest reach.
        private const int PerDegree = 20;
        private const int Columns = 360 * PerDegree;
        private readonly List<string> _name = [];
        private readonly List<float> _latitude = [];
        private readonly List<float> _longitude = [];
        private readonly List<float> _reachKm = [];
        // The first landmark in each cell, and after each landmark the next in its cell, or -1: a list of its own for each of
        // some 200,000 cells took longer to make than the landmarks to read.
        private readonly Dictionary<long, int> _firstIn = [];
        private int[] _nextIn = [];
        private double _longestReachKm;

        private static int Row(double latitude) => (int)Math.Floor((latitude + 90) * PerDegree);
        private static int Column(double longitude) => Math.Clamp((int)Math.Floor((longitude + 180) * PerDegree), 0, Columns - 1);
        private static long Cell(int row, int column) => (long)row * Columns + column;

        /// <summary>Reads the list of landmarks; none when there is no list.</summary>
        public static LandmarkIndex Load(Func<TextReader>? open)
        {
            var index = new LandmarkIndex();
            if (open is null) return index;
            Span<Range> parts = stackalloc Range[5];
            using var reader = open();
            while (reader.ReadLine() is { } read)
            {
                var line = read.AsSpan();
                if (line.Split(parts, '\t') < 4 || !TryPosition(line[parts[1]], line[parts[2]], out var latitude, out var longitude)
                    || !float.TryParse(line[parts[3]], NumberStyles.Float, CultureInfo.InvariantCulture, out var reachMetres)) continue;
                index._name.Add(line[parts[0]].ToString());
                index._latitude.Add(latitude);
                index._longitude.Add(longitude);
                index._reachKm.Add(reachMetres / 1000);
                index._longestReachKm = Math.Max(index._longestReachKm, reachMetres / 1000);
            }
            // From the last to the first, so that each cell's are gone through in the list's own order.
            index._nextIn = new int[index._name.Count];
            for (var i = index._name.Count - 1; i >= 0; i--)
            {
                var cell = Cell(Row(index._latitude[i]), Column(index._longitude[i]));
                index._nextIn[i] = index._firstIn.GetValueOrDefault(cell, -1);
                index._firstIn[cell] = i;
            }
            return index;
        }

        /// <summary>The nearest landmark whose reach takes in the position.</summary>
        public (string Name, double Latitude, double Longitude)? At(double latitude, double longitude)
        {
            var eastWest = EastWest(latitude);
            int row = Row(latitude), column = Column(longitude);
            var cellKm = KmPerDegree / PerDegree;
            int rows = (int)Math.Ceiling(_longestReachKm / cellKm), columns = Math.Min(Columns / 2, (int)Math.Ceiling(_longestReachKm / (cellKm * eastWest)));
            int best = -1;
            double bestSquare = double.MaxValue;
            for (int r = row - rows; r <= row + rows; r++)
                for (int c = column - columns; c <= column + columns; c++)
                {
                    for (var i = _firstIn.GetValueOrDefault(Cell(r, ((c % Columns) + Columns) % Columns), -1); i >= 0; i = _nextIn[i])
                    {
                        var square = SquareKm(latitude, longitude, _latitude[i], _longitude[i], eastWest);
                        if (square < bestSquare && Math.Sqrt(square) <= _reachKm[i]) (best, bestSquare) = (i, square);
                    }
                }
            return best < 0 ? null : (_name[best], _latitude[best], _longitude[best]);
        }
    }
}
