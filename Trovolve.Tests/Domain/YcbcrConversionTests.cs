using Trovolve.Domain.Imaging;

namespace Trovolve.Tests.Domain;

/// <summary>Brightness and two numbers of colour made into red, green and blue, as a HEIC's file says they were made.</summary>
public class YcbcrConversionTests
{
    // One pixel's red, green and blue.
    private static (int, int, int) Rgb(YcbcrConversion conversion, byte luma, byte cb, byte cr, bool fast = false)
    {
        // Sixteen alike, the fewest the fast way takes at once.
        byte[] red = new byte[16], green = new byte[16], blue = new byte[16];
        conversion.Convert(Enumerable.Repeat(luma, 16).ToArray(), Enumerable.Repeat(cb, 8).ToArray(), Enumerable.Repeat(cr, 8).ToArray(), red, green, blue, fast);
        return (red[0], green[0], blue[0]);
    }

    [Test]
    // Pure colours, as each standard writes them in whole numbers: BT.601 as JPEG has it, then BT.601, BT.709 and BT.2020
    // in the narrower range of video, and BT.709 in the full one.
    [Arguments(6, true, 76, 85, 255, 254, 0, 0)]
    [Arguments(6, true, 150, 44, 21, 0, 255, 1)]
    [Arguments(6, true, 29, 255, 107, 0, 0, 254)]
    [Arguments(5, false, 81, 90, 240, 254, 0, 0)]
    [Arguments(6, false, 235, 128, 128, 255, 255, 255)]
    [Arguments(6, false, 16, 128, 128, 0, 0, 0)]
    [Arguments(1, false, 63, 102, 240, 255, 1, 0)]
    [Arguments(1, true, 54, 99, 255, 254, 0, 0)]
    [Arguments(9, false, 74, 97, 240, 255, 0, 1)]
    public async Task A_Colour_Comes_Back_As_The_Standard_The_File_Names_Wrote_It(int matrix, bool full, int luma, int cb, int cr, int red, int green, int blue)
    {
        foreach (var fast in new[] { false, true })
        {
            var (r, g, b) = Rgb(YcbcrConversion.For(matrix, full)!, (byte)luma, (byte)cb, (byte)cr, fast);
            // The standards' own whole numbers are rounded, so they come back within a level or two.
            await Assert.That(Math.Max(Math.Abs(r - red), Math.Max(Math.Abs(g - green), Math.Abs(b - blue)))).IsLessThanOrEqualTo(2).Because($"{r}, {g}, {b}");
        }
    }

    [Test]
    public async Task What_Falls_Between_Two_Levels_Goes_To_The_Nearest()
    {
        // BT.601 in full: red is 100 + 1.402 × 3 = 104.2, green 100 - 0.344136 × 4 - 0.714136 × 3 = 96.48, blue 100 + 1.772 × 4 = 107.09.
        var conversion = YcbcrConversion.For(6, isFullRange: true)!;
        await Assert.That(Rgb(conversion, 100, 132, 131)).IsEqualTo((104, 96, 107));
        // Red is 101.4, green 100 + 0.344136 - 0.714136 = 99.63, which is rounded up, and blue 98.23.
        await Assert.That(Rgb(conversion, 100, 127, 129)).IsEqualTo((101, 100, 98));
        // Green is 100 - 0.714136 × 5 = 96.43.
        await Assert.That(Rgb(conversion, 100, 128, 133)).IsEqualTo((107, 96, 100));
    }

    [Test]
    public async Task A_File_Naming_No_Matrix_Is_Read_As_BT_601_And_One_Naming_An_Unknown_One_Is_Not_Read()
    {
        await Assert.That(Rgb(YcbcrConversion.For(2, isFullRange: true)!, 76, 85, 255)).IsEqualTo(Rgb(YcbcrConversion.For(6, isFullRange: true)!, 76, 85, 255));
        foreach (var unknown in new[] { 0, 3, 8, 14, 255 }) await Assert.That(YcbcrConversion.For(unknown, isFullRange: true)).IsNull();
    }

    [Test]
    [Arguments(6, true)]
    [Arguments(1, false)]
    [Arguments(9, true)]
    public async Task Several_Pixels_At_A_Time_Give_The_Very_Same_Bytes_As_One_By_One(int matrix, bool full)
    {
        var conversion = YcbcrConversion.For(matrix, full)!;
        var random = new Random(176);
        // Every length around the sixteen taken at once, an odd one's last colour among them, and one long enough for every level.
        foreach (var width in Enumerable.Range(1, 50).Append(100_001))
        {
            byte[] luma = new byte[width], cb = new byte[(width + 1) / 2], cr = new byte[cb.Length];
            random.NextBytes(luma);
            random.NextBytes(cb);
            random.NextBytes(cr);
            var plain = new[] { new byte[width], new byte[width], new byte[width] };
            var fast = new[] { new byte[width], new byte[width], new byte[width] };
            conversion.Convert(luma, cb, cr, plain[0], plain[1], plain[2], fast: false);
            conversion.Convert(luma, cb, cr, fast[0], fast[1], fast[2], fast: true);
            for (var c = 0; c < 3; c++) await Assert.That(plain[c].AsSpan().SequenceEqual(fast[c])).IsTrue().Because($"{width} pixels, colour {c}");
        }
    }

    [Test]
    public async Task Each_Two_Pixels_Side_By_Side_Share_One_Colour()
    {
        byte[] red = new byte[5], green = new byte[5], blue = new byte[5];
        YcbcrConversion.For(6, isFullRange: true)!.Convert([100, 100, 100, 100, 100], [128, 128, 128], [128, 228, 28], red, green, blue);
        await Assert.That(red.Select(r => (int)r)).IsEquivalentTo([100, 100, 240, 240, 0], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
