using BenchmarkDotNet.Attributes;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Benchmarks;

/// <summary>How long a 24-megapixel picture ImageIO has drawn takes to turn the right way up, on every core.</summary>
/// <remarks>Public, as BenchmarkDotNet runs only public benchmarks.</remarks>
public class UprightBenchmarks
{
    private const int Width = 5712, Height = 4284;

    private readonly byte[] _drawn = new byte[Width * Height * 4];

    /// <summary>How the picture is stored: as it is seen, upside down, or on its side as a phone held upright stores it.</summary>
    [Params(1, 3, 6)]
    public int Orientation { get; set; }

    /// <summary>Turns it.</summary>
    [Benchmark]
    public byte[] Turn() => Pixels.Upright(Width, Height, Orientation, (from, to, bytes) => Buffer.BlockCopy(_drawn, from * Width * 4, to, 0, bytes), out _);
}
