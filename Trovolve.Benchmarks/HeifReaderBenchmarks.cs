using BenchmarkDotNet.Attributes;
using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Tests;

namespace Trovolve.Benchmarks;

/// <summary>How long Trovolve's own part of reading a 24-megapixel HEIC takes: all but the HEVC, which a stand-in hands back at once.</summary>
/// <remarks>Public, as BenchmarkDotNet runs only public benchmarks.</remarks>
public class HeifReaderBenchmarks
{
    private byte[] _file = null!;
    private HeifReader _reader = null!;

    /// <summary>How the photo is turned: as the camera held it, or a quarter, as most of an iPhone's are.</summary>
    [Params(0, 3)] public int Quarters;

    /// <summary>What its colours are: standard ones, Display P3, an iPhone's own, which have to be converted, or an HDR photo's, whose light has to be brought down too.</summary>
    [Params("standard", "Display P3", "PQ", "HLG")] public string Colours = "";

    /// <summary>Writes the file and one tile once, before the runs.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var (primaries, transfer, matrix) = Colours switch { "PQ" => (9, 16, 9), "HLG" => (9, 18, 9), "Display P3" => (12, 13, 6), _ => (1, 13, 6) };
        var heif = new TestHeif { Size = (5712, 4284), Tile = (512, 512), Grid = (12, 9), Boxes = [TestHeif.Turned(Quarters), TestHeif.Nclx(primaries, transfer, matrix)] };
        _file = heif.Write();
        var random = new Random(1);
        byte[] luma = new byte[512 * 512], cb = new byte[256 * 256], cr = new byte[256 * 256];
        for (var i = 0; i < luma.Length; i++) luma[i] = (byte)(128 + 60 * Math.Sin(i % 512 / 80.0) + random.Next(-6, 7));
        for (var i = 0; i < cb.Length; i++) (cb[i], cr[i]) = ((byte)(120 + i % 256 / 16), (byte)(130 + i / 256 / 16));
        var tile = new HevcPicture(512, 512, luma, cb, cr, HevcSamples.Usual);
        _reader = new HeifReader(new StandInHevc((_, _) => tile));
    }

    /// <summary>Reads the file and draws the photo.</summary>
    [Benchmark]
    public DecodedPicture? Read() => _reader.Read(_file, CancellationToken.None);
}
