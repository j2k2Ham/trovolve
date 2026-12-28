using System.Runtime.InteropServices;
using Trovolve.Domain.Services;

namespace Trovolve.Tests.Domain;

/// <summary>A picture taken from the bytes a system's HEVC decoder hands back, in each of the ways systems keep one, whose rows may be longer than it is wide.</summary>
public class HevcPictureTests
{
    private static readonly HevcSamples Usual = HevcSamples.Usual;
    private static readonly HevcSamples Ten = new(ChromaSampling.TwoByTwo, 10);

    // Numbers of two bytes, the lower first, as they lie in memory.
    private static byte[] Wide(params ushort[] numbers) => MemoryMarshal.AsBytes(numbers.AsSpan()).ToArray();

    // Ten bits kept at the top of sixteen, with what a decoder may leave below them.
    private static byte[] Top(params ushort[] numbers) => Wide([.. numbers.Select(n => (ushort)(n << 6 | 0x2A))]);

    private static async Task HoldsAsync(HevcPicture picture, byte[] luma, byte[] cb, byte[] cr)
    {
        await Assert.That(picture.Luma).IsEquivalentTo(luma, CollectionOrdering.Matching);
        await Assert.That(picture.Cb).IsEquivalentTo(cb, CollectionOrdering.Matching);
        await Assert.That(picture.Cr).IsEquivalentTo(cr, CollectionOrdering.Matching);
    }

    [Test]
    // Rows as long as the picture is wide, and longer.
    [Arguments(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 50, 60, 51, 61 }, 4)]
    [Arguments(new byte[] { 1, 2, 3, 4, 0, 0, 5, 6, 7, 8, 0, 0, 50, 60, 51, 61, 0, 0 }, 4)]
    // An odd width, whose last colour is one pixel's alone.
    [Arguments(new byte[] { 1, 2, 3, 0, 5, 6, 7, 0, 50, 60, 51, 61 }, 3)]
    public async Task Brightness_And_Colours_Are_Taken_Apart(byte[] samples, int width)
    {
        var picture = HevcPicture.FromPlanes(width, 2, Usual, samples);
        await Assert.That((picture.Width, picture.Height, picture.Samples)).IsEqualTo((width, 2, Usual));
        await HoldsAsync(picture, width == 4 ? [1, 2, 3, 4, 5, 6, 7, 8] : [1, 2, 3, 5, 6, 7], [50, 51], [60, 61]);
    }

    [Test]
    public async Task An_Odd_Height_Has_A_Last_Row_Of_Colours_Of_Its_Own()
        => await HoldsAsync(HevcPicture.FromPlanes(2, 3, Usual, [1, 2, 3, 4, 5, 6, 50, 60, 51, 61]), [1, 2, 3, 4, 5, 6], [50, 51], [60, 61]);

    [Test]
    public async Task Ten_Bits_Are_Taken_From_The_Top_Of_Sixteen()
    {
        var picture = HevcPicture.FromPlanes(2, 2, Ten, Top(1, 1023, 300, 4, 512, 700));
        await Assert.That(picture.Samples).IsEqualTo(Ten);
        await HoldsAsync(picture, Wide(1, 1023, 300, 4), Wide(512), Wide(700));
    }

    [Test]
    public async Task Rows_Below_The_Picture_Are_Passed_Over_Where_The_Decoder_Says_How_Long_A_Row_Is()
    {
        // Two rows shown of the four a decoder works in, and one of colours of its two.
        byte[] samples = [1, 2, 3, 4, 9, 9, 9, 9, 50, 60, 9, 9];
        await HoldsAsync(HevcPicture.FromPlanes(2, 2, Usual, samples, row: 2), [1, 2, 3, 4], [50], [60]);
        // A length that cannot be one, as some decoders say it in pixels and not bytes, is not believed.
        foreach (var row in new[] { 1, 0, -4, 5 })
            await HoldsAsync(HevcPicture.FromPlanes(2, 2, Usual, [1, 2, 0, 3, 4, 0, 50, 60, 0], row), [1, 2, 3, 4], [50], [60]);
    }

    [Test]
    public async Task Colours_Of_Every_Row_And_Of_Every_Pixel_Are_Taken_Apart_Too()
    {
        await HoldsAsync(HevcPicture.FromPlanes(3, 2, new(ChromaSampling.TwoAcross, 8), [1, 2, 3, 0, 4, 5, 6, 0, 50, 60, 51, 61, 52, 62, 53, 63]),
            [1, 2, 3, 4, 5, 6], [50, 51, 52, 53], [60, 61, 62, 63]);
        await HoldsAsync(HevcPicture.FromPlanes(1, 2, new(ChromaSampling.EachPixel, 10), Top(1, 0, 2, 0, 50, 60, 51, 61)), Wide(1, 2), Wide(50, 51), Wide(60, 61));
    }

    [Test]
    public async Task Two_Pixels_Kept_With_The_Colour_They_Share_Are_Taken_Apart()
    {
        // YUY2, an odd width with a last pixel that is not the picture's; then Y210, its rows longer than the picture.
        await HoldsAsync(HevcPicture.FromPacked(3, 2, new(ChromaSampling.TwoAcross, 8), [1, 50, 2, 60, 3, 51, 99, 61, 4, 52, 5, 62, 6, 53, 99, 63]),
            [1, 2, 3, 4, 5, 6], [50, 51, 52, 53], [60, 61, 62, 63]);
        await HoldsAsync(HevcPicture.FromPacked(2, 2, new(ChromaSampling.TwoAcross, 10), Top(1, 500, 1000, 600, 0, 3, 501, 4, 601, 0)),
            Wide(1, 1000, 3, 4), Wide(500, 501), Wide(600, 601));
        // A row as long as the decoder says, with more below the picture; and one it cannot be, which is not believed.
        foreach (var row in new[] { 4, 3, 8 })
            await HoldsAsync(HevcPicture.FromPacked(2, 2, new(ChromaSampling.TwoAcross, 8), row == 4 ? [1, 50, 2, 60, 3, 51, 4, 61, 9, 9, 9, 9] : [1, 50, 2, 60, 3, 51, 4, 61], row),
                [1, 2, 3, 4], [50, 51], [60, 61]);
    }

    [Test]
    public async Task Pixels_Kept_Each_With_Its_Own_Colour_Are_Taken_Apart()
    {
        // AYUV: how red, how blue, how bright, and a number that says nothing.
        await HoldsAsync(HevcPicture.FromPacked(2, 1, new(ChromaSampling.EachPixel, 8), [60, 50, 1, 255, 61, 51, 2, 255]), [1, 2], [50, 51], [60, 61]);
        // Y410: thirty-two bits, how blue lowest, then how bright, then how red, and two that say nothing.
        uint[] pixels = [500 | 1023 << 10 | 600 << 20 | 3u << 30, 501 | 1 << 10 | 1023 << 20];
        await HoldsAsync(HevcPicture.FromPacked(1, 2, new(ChromaSampling.EachPixel, 10), MemoryMarshal.AsBytes(pixels.AsSpan())), Wide(1023, 1), Wide(500, 501), Wide(600, 1023));
    }

    [Test]
    [Arguments(4, 2, 11)]
    [Arguments(4, 2, 0)]
    [Arguments(3, 2, 9)]
    [Arguments(0, 2, 12)]
    [Arguments(4, 0, 12)]
    public async Task Less_Than_A_Picture_Is_Refused(int width, int height, int length)
    {
        await Assert.That(() => HevcPicture.FromPlanes(width, height, Usual, new byte[length])).ThrowsExactly<FailedDecoderException>();
        await Assert.That(() => HevcPicture.FromPlanes(width, height, Ten, new byte[length])).ThrowsExactly<FailedDecoderException>();
        await Assert.That(() => HevcPicture.FromPacked(width, height, new(ChromaSampling.TwoAcross, 8), new byte[length])).ThrowsExactly<FailedDecoderException>();
        await Assert.That(() => HevcPicture.FromPacked(width, height, new(ChromaSampling.EachPixel, 10), new byte[length])).ThrowsExactly<FailedDecoderException>();
    }

    [Test]
    public async Task Three_Planes_Are_Taken_However_Far_Apart_Their_Rows_And_Numbers_Lie()
    {
        // Rows as long as the picture is wide, then longer, the last ending with its last number.
        await HoldsAsync(HevcPicture.FromParts(4, 2, Usual, new([1, 2, 3, 4, 5, 6, 7, 8], 4, 1), new([50, 51], 2, 1), new([60, 61], 2, 1)), [1, 2, 3, 4, 5, 6, 7, 8], [50, 51], [60, 61]);
        await HoldsAsync(HevcPicture.FromParts(3, 3, Usual, new([1, 2, 3, 0, 4, 5, 6, 0, 7, 8, 9], 4, 1), new([50, 51, 0, 52, 53], 3, 1), new([60, 61, 0, 62, 63], 3, 1)),
            [1, 2, 3, 4, 5, 6, 7, 8, 9], [50, 51, 52, 53], [60, 61, 62, 63]);
        // Both colours in one, as hardware keeps them: the second plane starts one number into the first, and ends with it.
        byte[] both = [50, 60, 51, 61, 0, 0, 52, 62, 53, 63];
        await HoldsAsync(HevcPicture.FromParts(4, 4, Usual, new(new byte[16], 4, 1), new(both.AsSpan(..^1), 6, 2), new(both.AsSpan(1), 6, 2)), new byte[16], [50, 51, 52, 53], [60, 61, 62, 63]);
        await HoldsAsync(HevcPicture.FromParts(2, 1, Ten, new(Top(1, 1023), 4, 2), new(Top(512, 700), 4, 4), new(Top(700), 2, 2)), Wide(1, 1023), Wide(512), Wide(700));
    }

    [Test]
    public async Task What_Is_Shown_Of_Three_Planes_Is_Taken_From_Where_It_Starts()
    {
        // Two pixels in and two down, so one of each colour; a start past the end leaves nothing.
        byte[] luma = [.. Enumerable.Range(0, 24).Select(n => (byte)n)], cb = [.. Enumerable.Range(50, 6).Select(n => (byte)n)], cr = [.. Enumerable.Range(60, 6).Select(n => (byte)n)];
        await HoldsAsync(HevcPicture.FromParts(2, 2, Usual, new(luma, 6, 1), new(cb, 3, 1), new(cr, 3, 1), left: 2, top: 2), [14, 15, 20, 21], [54], [64]);
        await Assert.That(() => HevcPicture.FromParts(2, 2, Usual, new(luma, 6, 1), new(cb, 3, 1), new(cr, 3, 1), left: 0, top: 9)).ThrowsExactly<FailedDecoderException>();
    }

    [Test]
    // Nothing to see; a number missing; rows that would overlap; numbers that would.
    [Arguments(0, 2, 8, 4, 1)]
    [Arguments(4, 0, 8, 4, 1)]
    [Arguments(4, 2, 7, 4, 1)]
    [Arguments(4, 2, 8, 3, 1)]
    [Arguments(4, 2, 8, 4, 0)]
    public async Task Planes_That_Hold_Less_Than_The_Picture_Are_Refused(int width, int height, int length, int row, int step)
    {
        await Assert.That(() => HevcPicture.FromParts(width, height, Usual, new(new byte[length], row, step), new(new byte[8], 2, 1), new(new byte[8], 2, 1))).ThrowsExactly<FailedDecoderException>();
        // Each plane is looked at, and one of two bytes a number whose steps are of odd bytes too.
        await Assert.That(() => HevcPicture.FromParts(4, 2, Usual, new(new byte[8], 4, 1), new(new byte[1], 2, 1), new(new byte[8], 2, 1))).ThrowsExactly<FailedDecoderException>();
        await Assert.That(() => HevcPicture.FromParts(4, 2, Usual, new(new byte[8], 4, 1), new(new byte[8], 2, 1), new(new byte[1], 2, 1))).ThrowsExactly<FailedDecoderException>();
        await Assert.That(() => HevcPicture.FromParts(2, 1, Ten, new(new byte[9], 9, 3), new(new byte[8], 2, 2), new(new byte[8], 2, 2))).ThrowsExactly<FailedDecoderException>();
    }
}
