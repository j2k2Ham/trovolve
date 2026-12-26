using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.Domain;

/// <summary>What each phone calls a kind of picture, in Trovolve's own words.</summary>
public class PictureTypesTests
{
    [Test]
    [Arguments("public.jpeg", "JPEG")]
    [Arguments("public.heic", "HEIC")]
    [Arguments("com.compuserve.gif", "GIF")]
    [Arguments("com.adobe.raw-image", "RAW-IMAGE")]
    [Arguments("image/webp", "WEBP")]
    [Arguments("image/heif", "HEIF")]
    [Arguments(null, "UNKNOWN")]
    public async Task A_Pictures_Format_Is_Named_From_Either_Phones_Type(string? type, string format) =>
        await Assert.That(PictureTypes.FormatOf(type)).IsEqualTo(format);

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
