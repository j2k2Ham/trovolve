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
        conversion.Convert(Enumerable.Repeat(luma, 16).ToArray(), Enumerable.Repeat(cb, 8).ToArray(), Enumerable.Repeat(cr, 8).ToArray(), red, green, blue, paired: true, fast);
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
        var random = new Random(176);
        foreach (var paired in new[] { true, false })
        {
            await Assert.That(Unlike(8, paired, _ => (byte)random.Next(256))).IsEmpty();
            await Assert.That(Unlike(10, paired, _ => (ushort)random.Next(1024))).IsEmpty();
        }

        // The widths and colours that came out unlike.
        List<(int Width, int Colour)> Unlike<T>(int bits, bool paired, Func<int, T> any) where T : unmanaged, System.Numerics.IBinaryInteger<T>
        {
            var conversion = YcbcrConversion.For(matrix, full, bits)!;
            List<(int, int)> unlike = [];
            // Every length around the sixteen taken at once, an odd one's last colour among them, and one long enough for every level.
            foreach (var width in Enumerable.Range(1, 50).Append(100_001))
            {
                var colours = Enumerable.Range(0, paired ? (width + 1) / 2 : width);
                T[] luma = [.. Enumerable.Range(0, width).Select(any)], cb = [.. colours.Select(any)], cr = [.. colours.Select(any)];
                var plain = new[] { new byte[width], new byte[width], new byte[width] };
                var fast = new[] { new byte[width], new byte[width], new byte[width] };
                conversion.Convert<T>(luma, cb, cr, plain[0], plain[1], plain[2], paired, fast: false);
                conversion.Convert<T>(luma, cb, cr, fast[0], fast[1], fast[2], paired, fast: true);
                for (var c = 0; c < 3; c++)
                    if (!plain[c].AsSpan().SequenceEqual(fast[c])) unlike.Add((width, c));
            }
            return unlike;
        }
    }

    [Test]
    // The numbers of a colour in ten bits are four times those in eight in video's narrower range, and 1023 for 255 in the full one.
    [Arguments(6, true, 305, 341, 1023, 254, 0, 0)]
    [Arguments(6, true, 1023, 512, 512, 255, 255, 255)]
    [Arguments(6, true, 0, 512, 512, 0, 0, 0)]
    [Arguments(6, false, 940, 512, 512, 255, 255, 255)]
    [Arguments(6, false, 64, 512, 512, 0, 0, 0)]
    [Arguments(1, false, 252, 408, 960, 255, 1, 0)]
    [Arguments(9, false, 296, 388, 960, 255, 0, 1)]
    public async Task Ten_Bits_Come_To_The_Same_Colours_As_Eight(int matrix, bool full, int luma, int cb, int cr, int red, int green, int blue)
    {
        byte[] r = new byte[1], g = new byte[1], b = new byte[1];
        YcbcrConversion.For(matrix, full, 10)!.Convert<ushort>([(ushort)luma], [(ushort)cb], [(ushort)cr], r, g, b);
        await Assert.That(Math.Max(Math.Abs(r[0] - red), Math.Max(Math.Abs(g[0] - green), Math.Abs(b[0] - blue)))).IsLessThanOrEqualTo(2).Because($"{r[0]}, {g[0]}, {b[0]}");
    }

    [Test]
    public async Task Ten_Bits_Go_To_The_Nearest_Level_Too()
    {
        // A grey of ten bits is so many 1023ths of white: 402 is 100.2 of 255, and 404 is 100.7.
        byte[] red = new byte[2], green = new byte[2], blue = new byte[2];
        YcbcrConversion.For(6, isFullRange: true, 10)!.Convert<ushort>([402, 404], [512], [512], red, green, blue);
        await Assert.That((red[0], red[1], green[0], blue[1])).IsEqualTo(((byte)100, (byte)101, (byte)100, (byte)101));
    }

    [Test]
    public async Task Each_Pixel_Can_Have_A_Colour_Of_Its_Own()
    {
        byte[] red = new byte[3], green = new byte[3], blue = new byte[3];
        YcbcrConversion.For(6, isFullRange: true)!.Convert<byte>([100, 100, 100], [128, 128, 128], [128, 228, 28], red, green, blue, paired: false);
        await Assert.That(red.Select(r => (int)r)).IsEquivalentTo([100, 240, 0], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Each_Two_Pixels_Side_By_Side_Share_One_Colour()
    {
        byte[] red = new byte[5], green = new byte[5], blue = new byte[5];
        YcbcrConversion.For(6, isFullRange: true)!.Convert<byte>([100, 100, 100, 100, 100], [128, 128, 128], [128, 228, 28], red, green, blue);
        await Assert.That(red.Select(r => (int)r)).IsEquivalentTo([100, 100, 240, 240, 0], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
