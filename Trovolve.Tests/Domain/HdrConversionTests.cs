using Trovolve.Domain.Imaging;

namespace Trovolve.Tests.Domain;

/// <summary>
/// An HDR photo's light brought to what an ordinary screen shows. What is expected was worked out apart from Trovolve, from
/// the standards' own formulas in full precision (BT.2100, BT.2446-1 Method A), as issue 92's prototype has them.
/// </summary>
public class HdrConversionTests
{
    private const int Pq = 16, Hlg = 18, Bt709 = 1, Bt2020 = 9, DisplayP3 = 12;

    private static HeifColour Colour(int transfer, int primaries) => new(primaries, transfer, 9, IsFullRange: true, Profile: null);

    private static async Task Becomes(byte[] numbers, double[] expected, int transfer, int primaries)
    {
        var rgb = numbers.ToArray();
        HdrConversion.For(Colour(transfer, primaries))!.Convert(rgb);
        for (var i = 0; i < rgb.Length; i++)
            await Assert.That(Math.Abs(rgb[i] - expected[i])).IsLessThan(0.6).Because($"{string.Join(", ", numbers)} became {string.Join(", ", rgb)}, not {string.Join(", ", expected)}");
    }

    [Test]
    [Arguments(Pq, 0, 0)]
    [Arguments(Pq, 64, 35.87)]
    [Arguments(Pq, 128, 127.87)]
    [Arguments(Pq, 148, 170.59)]
    // A thousand nits, the brightest it tells apart, and everything past it.
    [Arguments(Pq, 192, 255)]
    [Arguments(Pq, 255, 255)]
    [Arguments(Hlg, 0, 0)]
    [Arguments(Hlg, 64, 48.79)]
    [Arguments(Hlg, 128, 100.58)]
    [Arguments(Hlg, 192, 171.86)]
    [Arguments(Hlg, 255, 255)]
    public async Task A_Grey_Stays_Grey_As_Bright_As_The_Standard_Has_It(int transfer, int level, double expected)
    {
        foreach (var primaries in new[] { Bt2020, Bt709, DisplayP3 })
            await Becomes([(byte)level, (byte)level, (byte)level], [expected, expected, expected], transfer, primaries);
    }

    [Test]
    [Arguments(Pq, Bt2020, 150, 100, 60, 221.03, 38.49, 0)]
    [Arguments(Pq, Bt2020, 60, 120, 150, 0, 119.38, 194.63)]
    [Arguments(Pq, Bt2020, 190, 180, 90, 255, 231.76, 0)]
    [Arguments(Pq, Bt2020, 10, 12, 8, 0.39, 0.77, 0.29)]
    [Arguments(Pq, DisplayP3, 150, 100, 60, 196.95, 66.07, 0)]
    [Arguments(Pq, DisplayP3, 30, 40, 170, 37.68, 22.14, 255)]
    // Its red is a little outside what BT.2020 can say.
    [Arguments(Pq, DisplayP3, 160, 40, 40, 234.17, 0, 0)]
    [Arguments(Pq, Bt709, 40, 150, 60, 46.11, 178.73, 43.5)]
    [Arguments(Hlg, Bt2020, 150, 100, 60, 133.74, 72.31, 42.15)]
    [Arguments(Hlg, Bt2020, 190, 180, 90, 178.52, 152.81, 60.66)]
    [Arguments(Hlg, DisplayP3, 60, 120, 150, 34.28, 95.23, 119.02)]
    [Arguments(Hlg, Bt709, 160, 40, 40, 121.37, 30.42, 29.75)]
    public async Task A_Colour_Is_As_The_Standard_Has_It(int transfer, int primaries, int red, int green, int blue, double toRed, double toGreen, double toBlue)
        => await Becomes([(byte)red, (byte)green, (byte)blue], [toRed, toGreen, toBlue], transfer, primaries);

    [Test]
    [Arguments(Pq)]
    [Arguments(Hlg)]
    public async Task A_Picture_Shared_Out_Over_The_Cores_Comes_Out_As_On_One(int transfer, CancellationToken ct)
    {
        var conversion = HdrConversion.For(Colour(transfer, Bt2020))!;
        // Enough for several shares, and one that is not full.
        var picture = Enumerable.Range(0, 3 * 400_001).Select(i => (byte)(i * 31 % 251)).ToArray();
        var plain = picture.ToArray();
        conversion.Convert(plain);
        conversion.Convert(picture, ct);
        await Assert.That(picture.AsSpan().SequenceEqual(plain)).IsTrue();
        await Assert.That(() => conversion.Convert(picture, new CancellationToken(true))).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Colours_Not_Named_Are_Those_Hdr_Is_Defined_In_And_Unknown_Ones_Are_Not_Converted()
    {
        byte[] named = [150, 100, 60, 60, 120, 150], unsaid = [.. named];
        HdrConversion.For(Colour(Pq, Bt2020))!.Convert(named);
        HdrConversion.For(Colour(Pq, 2))!.Convert(unsaid);
        await Assert.That(unsaid.AsSpan().SequenceEqual(named)).IsTrue();
        await Assert.That(HdrConversion.For(Colour(Pq, 5))).IsNull();
        // Not an HDR photo at all.
        await Assert.That(HdrConversion.For(Colour(13, Bt2020))).IsNull();
    }
}
