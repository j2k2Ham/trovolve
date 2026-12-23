using Trovolve.Infrastructure.Library;

namespace Trovolve.Tests.Infrastructure;

/// <summary>What is said when an iPhone's photo library did not make a change.</summary>
public class PhotosRefusalTests
{
    [Test]
    [Arguments(PhotosRefusal.SaidNo, "cancelled", "You said no.")]
    [Arguments(3300L, "The disk is full.", "It did not work: The disk is full.")]
    [Arguments(null, null, "It did not work.")]
    public async Task The_Persons_No_Is_Told_From_A_Failure(long? code, string? words, string said) =>
        await Assert.That(PhotosRefusal.Of(code, words, "You said no.", "It did not work").Message).IsEqualTo(said);
}
