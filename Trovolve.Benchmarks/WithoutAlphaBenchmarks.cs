using BenchmarkDotNet.Attributes;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Benchmarks;

/// <summary>How long a 24-megapixel picture's pixels take to copy out of the four bytes each Android keeps them in, on one core.</summary>
/// <remarks>Public, as BenchmarkDotNet runs only public benchmarks.</remarks>
public class WithoutAlphaBenchmarks
{
    private const int PixelCount = 5712 * 4284;

    private readonly byte[] _rgba = new byte[PixelCount * 4];
    private readonly byte[] _rgb = new byte[PixelCount * 3];

    /// <summary>Copies three bytes of every four.</summary>
    [Benchmark]
    public void Copy() => Pixels.WithoutAlpha(_rgba, _rgb);
}
