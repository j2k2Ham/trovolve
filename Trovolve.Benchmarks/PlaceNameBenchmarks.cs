using BenchmarkDotNet.Attributes;
using Trovolve.Infrastructure.Places;

namespace Trovolve.Benchmarks;

/// <summary>How long it takes to name the places of 10,000 pictures, in country with a town every few miles and in crowded country.</summary>
/// <remarks>Public, as BenchmarkDotNet runs only public benchmarks.</remarks>
public class PlaceNameBenchmarks
{
    private readonly GeoNamesPlaceResolver _resolver = new();
    private (double North, double East)[] _taken = null!;

    /// <summary>Where the pictures were taken.</summary>
    [Params("Montana", "Germany")] public string In = "";

    /// <summary>Chooses the places, and has the lists of towns and landmarks read, before the runs.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(1);
        var (north, east) = In == "Montana" ? (47.0, -110.0) : (51.0, 10.0);
        _taken = [.. Enumerable.Range(0, 10_000).Select(_ => (north + random.NextDouble() * 4 - 2, east + random.NextDouble() * 6 - 3))];
        _resolver.Locate(north, east);
    }

    /// <summary>Names every place, and says how many have a name.</summary>
    [Benchmark]
    public int Locate() => _taken.Count(p => _resolver.Locate(p.North, p.East) is not null);
}
