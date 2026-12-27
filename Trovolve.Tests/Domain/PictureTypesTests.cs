using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.Domain;

/// <summary>What an iPhone's name for a kind of picture is to everything else.</summary>
public class PictureTypesTests
{
    [Test]
    [Arguments("public.heic", ".HEIC", "image/heic")]
    // As a camera's .HIF is called once it is in Photos.
    [Arguments("public.heif", ".HEIF", "image/heif")]
    [Arguments("public.png", ".PNG", "image/png")]
    [Arguments("public.tiff", ".TIF", "image/tiff")]
    [Arguments("com.compuserve.gif", ".GIF", "image/gif")]
    [Arguments("public.jpeg", ".JPG", "image/jpeg")]
    [Arguments("public.something-new", ".JPG", "image/jpeg")]
    public async Task An_IPhones_Type_Has_An_Ending_And_A_Mime_Type(string type, string ending, string mime)
    {
        await Assert.That(PictureTypes.ExtensionOf(type)).IsEqualTo(ending);
        await Assert.That(PictureTypes.MimeOf(type)).IsEqualTo(mime);
    }
}
