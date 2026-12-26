using BenchmarkDotNet.Attributes;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Benchmarks;

/// <summary>How long a picture takes to be written as a JPEG, at a preview's size and at the size a browser shows it whole.</summary>
/// <remarks>Public, as BenchmarkDotNet runs only public benchmarks.</remarks>
public class JpegWriterBenchmarks
{
    private byte[] _picture = null!;

    /// <summary>How wide the picture is; its height is three quarters of that.</summary>
    [Params(320, 2560)] public int Width;

    /// <summary>Whether it is written several numbers at a time (SIMD), or one by one.</summary>
    [Params(true, false)] public bool Fast;

    /// <summary>Makes the picture once, before the runs.</summary>
    [GlobalSetup]
    public void Setup()
    {
        // Slow waves with a little noise, as a photo has.
        var random = new Random(1);
        _picture = new byte[Width * (Width * 3 / 4) * 3];
        for (var i = 0; i < _picture.Length; i++) _picture[i] = (byte)(128 + 60 * Math.Sin(i / 3 % Width / 90.0 + i % 3) + 55 * Math.Cos(i / 3 / Width / 70.0) + random.Next(-6, 7));
    }

    /// <summary>Writes the picture.</summary>
    [Benchmark]
    public byte[] Write() => JpegWriter.Write(_picture, Width, Width * 3 / 4, 88, Fast);
}
