using Trovolve.Domain.Services;

namespace Trovolve.Tests.Domain;

/// <summary>A picture taken from the bytes a system's HEVC decoder hands back (NV12), whose rows may be longer than it is wide.</summary>
public class HevcPictureTests
{
    [Test]
    // Rows as long as the picture is wide, and longer.
    [Arguments(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 50, 60, 51, 61 }, 4)]
    [Arguments(new byte[] { 1, 2, 3, 4, 0, 0, 5, 6, 7, 8, 0, 0, 50, 60, 51, 61, 0, 0 }, 4)]
    // An odd width, whose last colour is one pixel's alone.
    [Arguments(new byte[] { 1, 2, 3, 0, 5, 6, 7, 0, 50, 60, 51, 61 }, 3)]
    public async Task Brightness_And_Colours_Are_Taken_Apart(byte[] samples, int width)
    {
        var picture = HevcPicture.FromNv12(width, 2, samples);
        await Assert.That((picture.Width, picture.Height)).IsEqualTo((width, 2));
        byte[] luma = width == 4 ? [1, 2, 3, 4, 5, 6, 7, 8] : [1, 2, 3, 5, 6, 7];
        await Assert.That(picture.Luma).IsEquivalentTo(luma, CollectionOrdering.Matching);
        await Assert.That(picture.Cb).IsEquivalentTo(new byte[] { 50, 51 }, CollectionOrdering.Matching);
        await Assert.That(picture.Cr).IsEquivalentTo(new byte[] { 60, 61 }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_Odd_Height_Has_A_Last_Row_Of_Colours_Of_Its_Own()
    {
        var picture = HevcPicture.FromNv12(2, 3, [1, 2, 3, 4, 5, 6, 50, 60, 51, 61]);
        await Assert.That(picture.Luma).IsEquivalentTo(new byte[] { 1, 2, 3, 4, 5, 6 }, CollectionOrdering.Matching);
        await Assert.That(picture.Cb).IsEquivalentTo(new byte[] { 50, 51 }, CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(4, 2, 11)]
    [Arguments(4, 2, 0)]
    [Arguments(3, 2, 9)]
    [Arguments(0, 2, 12)]
    [Arguments(4, 0, 12)]
    public async Task Less_Than_A_Picture_Is_Refused(int width, int height, int length)
        => await Assert.That(() => HevcPicture.FromNv12(width, height, new byte[length])).ThrowsExactly<UnreadableImageException>();
}
