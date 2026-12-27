using BenchmarkDotNet.Attributes;
using Trovolve.Domain.Imaging;
using Trovolve.Tests;

namespace Trovolve.Benchmarks;

/// <summary>How long a 24-megapixel picture's colours take to turn to standard ones, by the kind of profile it carries.</summary>
/// <remarks>Public, as BenchmarkDotNet runs only public benchmarks.</remarks>
public class ColourConversionBenchmarks
{
    private const int Width = 5712, Height = 4284;

    private readonly byte[] _picture = new byte[Width * Height * 3];
    private readonly byte[] _converted = new byte[Width * Height * 3];
    private byte[] _profile = null!;

    /// <summary>What the profile tells its colours by: primaries, as an iPhone's does, or tables, as Apple's sharing profiles do.</summary>
    [Params("primaries", "tables")] public string By = "";

    /// <summary>Makes the picture and its profile once, before the runs.</summary>
    [GlobalSetup]
    public void Setup()
    {
        // Slow waves with a little noise, as a photo has: neighbours alike, but seldom the same.
        var random = new Random(1);
        for (var i = 0; i < _picture.Length; i++)
        {
            int x = i / 3 % Width, y = i / 3 / Width, c = i % 3;
            _picture[i] = (byte)(128 + 60 * Math.Sin(x / 400.0 + c) + 55 * Math.Cos(y / 300.0 - c) + random.Next(-6, 7));
        }
        byte[] curve = TestProfiles.Formula(3, 2.4, 1 / 1.055, 0.055 / 1.055, 1 / 12.92, 0.04045);
        byte[][] straight = [TestProfiles.Curve(), TestProfiles.Curve(), TestProfiles.Curve()];
        _profile = By == "tables"
            ? TestProfiles.Holding([("A2B0", TestProfiles.NewTable(straight, [0.26, 0.15, 0.08, 0.12, 0.35, 0.03, 0, 0.02, 0.39, 0, 0, 0], [curve, curve, curve],
                TestProfiles.Table(true, [17, 17, 17], colour => colour), straight))])
            : TestProfiles.Holding([("rTRC", curve), ("gTRC", curve), ("bTRC", curve), ("rXYZ", TestProfiles.Xyz(0.5151, 0.2412, -0.0011)),
                ("gXYZ", TestProfiles.Xyz(0.2920, 0.6922, 0.0419)), ("bXYZ", TestProfiles.Xyz(0.1571, 0.0666, 0.7841))]);
    }

    /// <summary>Reads the profile and converts the picture, as each picture brings a profile of its own.</summary>
    [Benchmark]
    public bool Convert() => ColourConversion.From(_profile)!.TryConvert(_picture, _converted);

    /// <summary>The same on every core, where the picture is, as a phone does it.</summary>
    [Benchmark]
    public bool ConvertOnEveryCore() => ColourConversion.From(_profile)!.TryConvert(_converted, CancellationToken.None);
}
